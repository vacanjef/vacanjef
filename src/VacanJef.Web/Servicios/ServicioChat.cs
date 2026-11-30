using Microsoft.EntityFrameworkCore;
using VacanJef.Core.Constantes;
using VacanJef.Core.Entities;
using VacanJef.Core.Enums;
using VacanJef.Infrastructure.Data;
using VacanJef.Infrastructure.Data.Configurations;
using VacanJef.Web.Models.Chat;
using VacanJef.Web.Models.Observaciones;

namespace VacanJef.Web.Servicios;

// HU-018: envía los mensajes en tiempo real (SignalR). En las pruebas se reemplaza.
public interface IEmisorChat
{
    Task EnviarAsync(IReadOnlyCollection<int> usuarios, MensajeChatViewModel mensaje);
}

// HU-018: chat de consultas entre los dueños y el personal (cuidadores y administradores).
// - El dueño solo ve sus consultas; cualquier otra se trata como inexistente.
// - Una consulta cerrada ya no recibe mensajes; el dueño puede abrir otra.
// - En los registros (logs) solo van identificadores, nunca el texto (Ley 1581).
// - Si falla el tiempo real o la notificación, el mensaje ya quedó guardado.
public class ServicioChat(
    VacanJefDbContext contexto,
    IEmisorChat emisor,
    ServicioNotificaciones notificaciones,
    ILogger<ServicioChat> logger)
{
    public const int MaximoConsultasAbiertas = 3;
    public const int MaximoLista = 200;
    public const string AccionCerrar = "CerrarConsulta";

    public Task<List<ConversacionResumen>> ListarDelClienteAsync(int clienteId) =>
        contexto.Set<Conversacion>()
            .AsNoTracking()
            .Where(c => c.ClienteId == clienteId)
            .OrderBy(c => c.Estado)
            .ThenByDescending(c => c.UltimoMensajeEn)
            .Take(MaximoLista)
            .Select(c => new ConversacionResumen(
                c.Id, c.Asunto, c.Cliente!.Nombre, c.Estado, c.UltimoMensajeEn,
                c.Mensajes.Count(m => m.DelPersonal && m.LeidoEn == null)))
            .ToListAsync();

    public Task<List<ConversacionResumen>> ListarParaPersonalAsync(EstadoConversacion estado) =>
        contexto.Set<Conversacion>()
            .AsNoTracking()
            .Where(c => c.Estado == estado)
            .OrderByDescending(c => c.UltimoMensajeEn)
            .Take(MaximoLista)
            .Select(c => new ConversacionResumen(
                c.Id, c.Asunto, c.Cliente!.Nombre, c.Estado, c.UltimoMensajeEn,
                c.Mensajes.Count(m => !m.DelPersonal && m.LeidoEn == null)))
            .ToListAsync();

    // Ícono de mensajes de la barra superior: mensajes de la otra parte que aún no se han visto.
    // Dueño: respuestas del personal en sus consultas. Personal: mensajes de los dueños en consultas abiertas.
    public Task<int> ContarNoLeidosAsync(int usuarioId, bool esPersonal) =>
        esPersonal
            ? contexto.Set<MensajeChat>().CountAsync(m =>
                m.LeidoEn == null && !m.DelPersonal && m.Conversacion!.Estado == EstadoConversacion.Abierta)
            : contexto.Set<MensajeChat>().CountAsync(m =>
                m.LeidoEn == null && m.DelPersonal && m.Conversacion!.ClienteId == usuarioId);

    // Marca como leídos los mensajes de la otra parte en una consulta que el usuario tiene a la vista
    // (llegaron en tiempo real). Devuelve cuántos le quedan sin leer en total.
    public async Task<int> MarcarLeidosAsync(int conversacionId, int usuarioId, bool esPersonal)
    {
        var porLeer = await contexto.Set<MensajeChat>()
            .Where(m => m.ConversacionId == conversacionId && m.LeidoEn == null && m.DelPersonal != esPersonal
                && (esPersonal || m.Conversacion!.ClienteId == usuarioId))
            .ToListAsync();

        if (porLeer.Count > 0)
        {
            var ahora = DateTime.UtcNow;
            foreach (var mensaje in porLeer)
                mensaje.LeidoEn = ahora;
            await contexto.SaveChangesAsync();
        }

        return await ContarNoLeidosAsync(usuarioId, esPersonal);
    }

    // Chat flotante: la consulta abierta más reciente del dueño (null si no tiene ninguna abierta)
    public Task<int?> UltimaAbiertaAsync(int clienteId) =>
        contexto.Set<Conversacion>()
            .AsNoTracking()
            .Where(c => c.ClienteId == clienteId && c.Estado == EstadoConversacion.Abierta)
            .OrderByDescending(c => c.UltimoMensajeEn)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync();

    // Devuelve la consulta y marca como leídos los mensajes de la otra parte
    public async Task<ConversacionDetalle?> ObtenerAsync(int conversacionId, int usuarioId, bool esPersonal)
    {
        var conversacion = await contexto.Set<Conversacion>()
            .Include(c => c.Cliente)
            .FirstOrDefaultAsync(c => c.Id == conversacionId && (esPersonal || c.ClienteId == usuarioId));

        if (conversacion is null)
            return null;

        var mensajes = await contexto.Set<MensajeChat>()
            .Include(m => m.Autor)
            .Where(m => m.ConversacionId == conversacionId)
            .OrderBy(m => m.EnviadoEn).ThenBy(m => m.Id)
            .ToListAsync();

        var ahora = DateTime.UtcNow;
        var porLeer = mensajes.Where(m => m.DelPersonal != esPersonal && m.LeidoEn is null).ToList();
        foreach (var mensaje in porLeer)
            mensaje.LeidoEn = ahora;
        if (porLeer.Count > 0)
            await contexto.SaveChangesAsync();

        return new ConversacionDetalle
        {
            Id = conversacion.Id,
            Asunto = conversacion.Asunto,
            Cliente = conversacion.Cliente?.Nombre ?? string.Empty,
            Estado = conversacion.Estado,
            CreadaEn = conversacion.CreadaEn,
            Mensajes = mensajes.Select(Item).ToList(),
        };
    }

    public async Task<(ResultadoGestion Resultado, int? ConversacionId)> CrearAsync(int clienteId, string asunto, string texto)
    {
        asunto = (asunto ?? string.Empty).Trim();
        texto = (texto ?? string.Empty).Trim();

        if (asunto.Length < 3 || asunto.Length > ConversacionConfiguration.MaximoAsunto)
            return (ResultadoGestion.Error("El asunto debe tener entre 3 y 120 caracteres."), null);
        if (ValidarTexto(texto) is string error)
            return (ResultadoGestion.Error(error), null);

        var abiertas = await contexto.Set<Conversacion>()
            .CountAsync(c => c.ClienteId == clienteId && c.Estado == EstadoConversacion.Abierta);
        if (abiertas >= MaximoConsultasAbiertas)
            return (ResultadoGestion.Error(
                $"Ya tiene {MaximoConsultasAbiertas} consultas abiertas. Continúe en una de ellas o espere a que se cierren."), null);

        var ahora = DateTime.UtcNow;
        var conversacion = new Conversacion
        {
            ClienteId = clienteId,
            Asunto = asunto,
            CreadaEn = ahora,
            UltimoMensajeEn = ahora,
        };
        conversacion.Mensajes.Add(new MensajeChat { AutorId = clienteId, Texto = texto, EnviadoEn = ahora });

        contexto.Set<Conversacion>().Add(conversacion);
        await contexto.SaveChangesAsync();
        logger.LogInformation("Consulta creada. ConversacionId={ConversacionId} ClienteId={ClienteId}", conversacion.Id, clienteId);

        // Aviso al personal (sin el texto de la consulta)
        var cliente = await contexto.Users.AsNoTracking()
            .Where(u => u.Id == clienteId).Select(u => u.Nombre).FirstOrDefaultAsync() ?? "Un cliente";
        foreach (var personalId in await PersonalActivoAsync())
        {
            try
            {
                await notificaciones.NotificarAsync(personalId, EventosNotificacion.ConsultaNueva, "Nueva consulta",
                    $"{cliente} escribió una consulta nueva.", $"/Consultas/Conversacion/{conversacion.Id}");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudo avisar de la consulta. ConversacionId={ConversacionId} UsuarioId={UsuarioId}",
                    conversacion.Id, personalId);
            }
        }

        return (ResultadoGestion.Ok("Su consulta fue enviada. Le responderemos por este mismo chat."), conversacion.Id);
    }

    public async Task<(ResultadoGestion Resultado, MensajeChatViewModel? Mensaje)> EnviarAsync(
        int conversacionId, int autorId, bool esPersonal, string texto)
    {
        texto = (texto ?? string.Empty).Trim();
        if (ValidarTexto(texto) is string error)
            return (ResultadoGestion.Error(error), null);

        var conversacion = await contexto.Set<Conversacion>()
            .FirstOrDefaultAsync(c => c.Id == conversacionId && (esPersonal || c.ClienteId == autorId));
        if (conversacion is null)
            return (ResultadoGestion.Error("La consulta no existe."), null);
        if (conversacion.Estado == EstadoConversacion.Cerrada)
            return (ResultadoGestion.Error("La consulta está cerrada y ya no recibe mensajes."), null);

        var ahora = DateTime.UtcNow;
        var mensaje = new MensajeChat
        {
            ConversacionId = conversacionId,
            AutorId = autorId,
            DelPersonal = esPersonal,
            Texto = texto,
            EnviadoEn = ahora,
        };
        contexto.Set<MensajeChat>().Add(mensaje);
        conversacion.UltimoMensajeEn = ahora;
        await contexto.SaveChangesAsync();
        logger.LogInformation("Mensaje de chat enviado. ConversacionId={ConversacionId} AutorId={AutorId} DelPersonal={DelPersonal}",
            conversacionId, autorId, esPersonal);

        mensaje.Autor = await contexto.Users.FindAsync(autorId);
        var item = Item(mensaje);

        // Tiempo real para el dueño y todo el personal activo
        var destinatarios = (await PersonalActivoAsync()).Append(conversacion.ClienteId).Distinct().ToList();
        try
        {
            await emisor.EnviarAsync(destinatarios, item);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo enviar el mensaje en tiempo real. ConversacionId={ConversacionId}", conversacionId);
        }

        // Si responde el personal, el dueño recibe una notificación (queda en la campana aunque no esté conectado)
        if (esPersonal)
        {
            try
            {
                await notificaciones.NotificarAsync(conversacion.ClienteId, EventosNotificacion.ConsultaRespondida,
                    "Respuesta a su consulta", "El equipo de VacanJef respondió su consulta.",
                    $"/Mensajes/Conversacion/{conversacionId}");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudo notificar la respuesta. ConversacionId={ConversacionId}", conversacionId);
            }
        }

        return (ResultadoGestion.Ok("Mensaje enviado."), item);
    }

    public async Task<ResultadoGestion> CerrarAsync(int conversacionId, int personalId)
    {
        var conversacion = await contexto.Set<Conversacion>().FirstOrDefaultAsync(c => c.Id == conversacionId);
        if (conversacion is null)
            return ResultadoGestion.Error("La consulta no existe.");
        if (conversacion.Estado == EstadoConversacion.Cerrada)
            return ResultadoGestion.Error("La consulta ya estaba cerrada.");

        conversacion.Estado = EstadoConversacion.Cerrada;
        conversacion.CerradaEn = DateTime.UtcNow;
        conversacion.CerradaPorId = personalId;

        contexto.Auditorias.Add(new Auditoria
        {
            UsuarioId = personalId,
            Accion = AccionCerrar,
            Recurso = $"Consulta #{conversacionId}",
            Resultado = "permitido",
        });
        await contexto.SaveChangesAsync();

        return ResultadoGestion.Ok("La consulta quedó cerrada.");
    }

    public static string? ValidarTexto(string texto) =>
        string.IsNullOrWhiteSpace(texto) ? "Escriba un mensaje."
        : texto.Length > MensajeChatConfiguration.MaximoTexto ? "El mensaje admite máximo 1000 caracteres."
        : null;

    private Task<List<int>> PersonalActivoAsync() =>
        (from usuarioRol in contexto.UserRoles
         join rol in contexto.Roles on usuarioRol.RoleId equals rol.Id
         join usuario in contexto.Users on usuarioRol.UserId equals usuario.Id
         where (rol.Name == Roles.Administrador || rol.Name == Roles.Cuidador) && usuario.Activo
         select usuario.Id)
        .Distinct()
        .ToListAsync();

    private static MensajeChatViewModel Item(MensajeChat m) =>
        new(m.Id, m.ConversacionId,
            m.DelPersonal ? $"{m.Autor?.Nombre ?? "Personal"} (VacanJef)" : m.Autor?.Nombre ?? "Cliente",
            m.DelPersonal, m.Texto, m.EnviadoEn, PresentacionObservaciones.FechaHora(m.EnviadoEn));
}
