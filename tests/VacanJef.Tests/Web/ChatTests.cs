using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using VacanJef.Core.Constantes;
using VacanJef.Core.Entities;
using VacanJef.Core.Enums;
using VacanJef.Infrastructure.Data;
using VacanJef.Web.Models.Chat;
using VacanJef.Web.Models.Notificaciones;
using VacanJef.Web.Navegacion;
using VacanJef.Web.Servicios;

namespace VacanJef.Tests.Web;

// HU-018: chat de consultas entre los dueños y el personal
public class ChatTests
{
    private const int DuenoId = 1;
    private const int OtroDuenoId = 2;
    private const int CuidadorId = 3;
    private const int AdministradorId = 4;
    private const int CuidadorInactivoId = 5;

    private sealed class EmisorChatFalso : IEmisorChat
    {
        public List<(IReadOnlyCollection<int> Usuarios, MensajeChatViewModel Mensaje)> Enviados { get; } = [];
        public bool Fallar { get; set; }

        public Task EnviarAsync(IReadOnlyCollection<int> usuarios, MensajeChatViewModel mensaje)
        {
            if (Fallar)
                throw new InvalidOperationException("Sin conexión");
            Enviados.Add((usuarios, mensaje));
            return Task.CompletedTask;
        }
    }

    private sealed class EmisorNotificacionesFalso : IEmisorNotificaciones
    {
        public Task EnviarAsync(int usuarioId, NotificacionItemViewModel? notificacion, int noLeidas) => Task.CompletedTask;
    }

    private static async Task<VacanJefDbContext> CrearContextoAsync()
    {
        var contexto = new VacanJefDbContext(new DbContextOptionsBuilder<VacanJefDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        contexto.Users.AddRange(
            new Usuario { Id = DuenoId, UserName = "ana@ejemplo.com", Nombre = "Ana Pérez" },
            new Usuario { Id = OtroDuenoId, UserName = "luis@ejemplo.com", Nombre = "Luis Gómez" },
            new Usuario { Id = CuidadorId, UserName = "sofia@ejemplo.com", Nombre = "Sofía" },
            new Usuario { Id = AdministradorId, UserName = "admin@ejemplo.com", Nombre = "Administrador" },
            new Usuario { Id = CuidadorInactivoId, UserName = "inactivo@ejemplo.com", Nombre = "Inactivo", Activo = false });

        contexto.Roles.AddRange(
            new IdentityRole<int> { Id = 50, Name = Roles.Administrador, NormalizedName = "ADMINISTRADOR" },
            new IdentityRole<int> { Id = 51, Name = Roles.Cuidador, NormalizedName = "CUIDADOR" },
            new IdentityRole<int> { Id = 52, Name = Roles.Dueno, NormalizedName = "DUENO" });
        contexto.UserRoles.AddRange(
            new IdentityUserRole<int> { UserId = AdministradorId, RoleId = 50 },
            new IdentityUserRole<int> { UserId = CuidadorId, RoleId = 51 },
            new IdentityUserRole<int> { UserId = CuidadorInactivoId, RoleId = 51 },
            new IdentityUserRole<int> { UserId = DuenoId, RoleId = 52 },
            new IdentityUserRole<int> { UserId = OtroDuenoId, RoleId = 52 });

        await contexto.SaveChangesAsync();
        return contexto;
    }

    private static ServicioChat Servicio(VacanJefDbContext contexto, EmisorChatFalso? emisor = null) =>
        new(contexto,
            emisor ?? new EmisorChatFalso(),
            new ServicioNotificaciones(contexto, new EmisorNotificacionesFalso(), NullLogger<ServicioNotificaciones>.Instance),
            NullLogger<ServicioChat>.Instance);

    private static async Task<int> CrearConsultaAsync(ServicioChat chat, int clienteId = DuenoId, string asunto = "Horario de entrega")
    {
        var (resultado, id) = await chat.CrearAsync(clienteId, asunto, "¿Hasta qué hora puedo recoger a Toby?");
        Assert.True(resultado.Exito, resultado.Mensaje);
        return id!.Value;
    }

    [Fact]
    public async Task CrearConsulta_GuardaElPrimerMensajeYAvisaAlPersonalActivo()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);

        var id = await CrearConsultaAsync(chat);

        var conversacion = await contexto.Conversaciones.Include(c => c.Mensajes).SingleAsync(c => c.Id == id);
        Assert.Equal(EstadoConversacion.Abierta, conversacion.Estado);
        var mensaje = Assert.Single(conversacion.Mensajes);
        Assert.False(mensaje.DelPersonal);

        var avisados = await contexto.Notificaciones
            .Where(n => n.Evento == EventosNotificacion.ConsultaNueva)
            .Select(n => n.UsuarioId).OrderBy(x => x).ToListAsync();
        Assert.Equal(new[] { CuidadorId, AdministradorId }, avisados);
        // El aviso no incluye el texto de la consulta
        Assert.DoesNotContain(contexto.Notificaciones, n => n.Mensaje.Contains("Toby"));
    }

    [Theory]
    [InlineData("", "Hola")]
    [InlineData("Ok", "Hola")]
    [InlineData("Horario", "")]
    [InlineData("Horario", "   ")]
    public async Task CrearConsulta_ConDatosInvalidos_SeRechaza(string asunto, string texto)
    {
        using var contexto = await CrearContextoAsync();

        var (resultado, id) = await Servicio(contexto).CrearAsync(DuenoId, asunto, texto);

        Assert.False(resultado.Exito);
        Assert.Null(id);
        Assert.Empty(contexto.Conversaciones);
    }

    [Fact]
    public async Task CrearConsulta_MensajeDeMasDe1000Caracteres_SeRechaza()
    {
        using var contexto = await CrearContextoAsync();

        var (resultado, _) = await Servicio(contexto).CrearAsync(DuenoId, "Pregunta larga", new string('a', 1001));

        Assert.False(resultado.Exito);
    }

    [Fact]
    public async Task MasDeTresConsultasAbiertas_SeRechaza()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        for (var i = 0; i < ServicioChat.MaximoConsultasAbiertas; i++)
            await CrearConsultaAsync(chat, asunto: $"Consulta {i}");

        var (resultado, _) = await chat.CrearAsync(DuenoId, "Otra consulta", "Hola");

        Assert.False(resultado.Exito);
    }

    [Fact]
    public async Task RespuestaDelPersonal_SeEmiteEnTiempoRealYNotificaAlDueno()
    {
        using var contexto = await CrearContextoAsync();
        var emisor = new EmisorChatFalso();
        var chat = Servicio(contexto, emisor);
        var id = await CrearConsultaAsync(chat);

        var (resultado, mensaje) = await chat.EnviarAsync(id, CuidadorId, esPersonal: true, "Hasta las 6 p. m.");

        Assert.True(resultado.Exito, resultado.Mensaje);
        Assert.NotNull(mensaje);
        Assert.True(mensaje.DelPersonal);
        var (usuarios, enviado) = Assert.Single(emisor.Enviados);
        Assert.Contains(DuenoId, usuarios);
        Assert.Contains(CuidadorId, usuarios);
        Assert.Contains(AdministradorId, usuarios);
        Assert.DoesNotContain(OtroDuenoId, usuarios);
        Assert.DoesNotContain(CuidadorInactivoId, usuarios);
        Assert.Equal(id, enviado.ConversacionId);

        var aviso = await contexto.Notificaciones.SingleAsync(n => n.Evento == EventosNotificacion.ConsultaRespondida);
        Assert.Equal(DuenoId, aviso.UsuarioId);
        Assert.Equal($"/Mensajes/Conversacion/{id}", aviso.Enlace);
        Assert.DoesNotContain("6 p. m.", aviso.Mensaje);
    }

    [Fact]
    public async Task OtroDueno_NoPuedeVerNiEscribirEnUnaConsultaAjena()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var id = await CrearConsultaAsync(chat);

        var detalle = await chat.ObtenerAsync(id, OtroDuenoId, esPersonal: false);
        var (resultado, _) = await chat.EnviarAsync(id, OtroDuenoId, esPersonal: false, "Hola");

        Assert.Null(detalle);
        Assert.False(resultado.Exito);
        Assert.Equal(1, await contexto.MensajesChat.CountAsync());
    }

    [Fact]
    public async Task ElPersonal_VeTodasLasConsultas()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var id = await CrearConsultaAsync(chat);

        var detalle = await chat.ObtenerAsync(id, CuidadorId, esPersonal: true);

        Assert.NotNull(detalle);
        Assert.Equal("Ana Pérez", detalle.Cliente);
        Assert.Single(detalle.Mensajes);
    }

    [Fact]
    public async Task AbrirLaConsulta_MarcaComoLeidosLosMensajesDeLaOtraParte()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var id = await CrearConsultaAsync(chat);
        await chat.EnviarAsync(id, CuidadorId, esPersonal: true, "Hasta las 6 p. m.");

        Assert.Equal(1, Assert.Single(await chat.ListarDelClienteAsync(DuenoId)).NoLeidos);
        Assert.Equal(1, Assert.Single(await chat.ListarParaPersonalAsync(EstadoConversacion.Abierta)).NoLeidos);

        await chat.ObtenerAsync(id, DuenoId, esPersonal: false);

        Assert.Equal(0, Assert.Single(await chat.ListarDelClienteAsync(DuenoId)).NoLeidos);
        // Lo que escribió el dueño sigue sin leer para el personal
        Assert.Equal(1, Assert.Single(await chat.ListarParaPersonalAsync(EstadoConversacion.Abierta)).NoLeidos);
    }

    [Fact]
    public async Task ConsultaCerrada_NoRecibeMensajesYQuedaEnAuditoria()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var id = await CrearConsultaAsync(chat);

        var cierre = await chat.CerrarAsync(id, AdministradorId);
        var (respuesta, _) = await chat.EnviarAsync(id, DuenoId, esPersonal: false, "Una pregunta más");

        Assert.True(cierre.Exito, cierre.Mensaje);
        Assert.False(respuesta.Exito);
        Assert.Empty(await chat.ListarParaPersonalAsync(EstadoConversacion.Abierta));
        Assert.Single(await chat.ListarParaPersonalAsync(EstadoConversacion.Cerrada));
        var registro = await contexto.Auditorias.SingleAsync();
        Assert.Equal(ServicioChat.AccionCerrar, registro.Accion);
        Assert.Equal($"Consulta #{id}", registro.Recurso);
        Assert.Equal(AdministradorId, registro.UsuarioId);
    }

    [Fact]
    public async Task ConsultaCerrada_LiberaCupoParaUnaNueva()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var ids = new List<int>();
        for (var i = 0; i < ServicioChat.MaximoConsultasAbiertas; i++)
            ids.Add(await CrearConsultaAsync(chat, asunto: $"Consulta {i}"));

        await chat.CerrarAsync(ids[0], CuidadorId);
        var (resultado, _) = await chat.CrearAsync(DuenoId, "Consulta nueva", "Hola");

        Assert.True(resultado.Exito, resultado.Mensaje);
    }

    [Fact]
    public async Task SiFallaElTiempoReal_ElMensajeQuedaGuardado()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto, new EmisorChatFalso { Fallar = true });
        var id = await CrearConsultaAsync(chat);

        var (resultado, _) = await chat.EnviarAsync(id, DuenoId, esPersonal: false, "¿Me confirman?");

        Assert.True(resultado.Exito, resultado.Mensaje);
        Assert.Equal(2, await contexto.MensajesChat.CountAsync(m => m.ConversacionId == id));
    }

    [Fact]
    public async Task ListaDelDueno_SoloMuestraSusConsultas()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        await CrearConsultaAsync(chat, DuenoId, "De Ana");
        await CrearConsultaAsync(chat, OtroDuenoId, "De Luis");

        var deAna = await chat.ListarDelClienteAsync(DuenoId);

        Assert.Equal("De Ana", Assert.Single(deAna).Asunto);
    }

    [Fact]
    public void Menu_DuenoTieneMensajesYPersonalTieneConsultas()
    {
        static IEnumerable<string> Rutas(string rol) => MenuNavegacion.Para(new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(new[]
            {
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "prueba@ejemplo.com"),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, rol),
            }, "Prueba"))).Select(e => e.Ruta);

        Assert.Contains("/Mensajes", Rutas(Roles.Dueno));
        Assert.DoesNotContain("/Consultas", Rutas(Roles.Dueno));
        Assert.Contains("/Consultas", Rutas(Roles.Cuidador));
        Assert.Contains("/Consultas", Rutas(Roles.Administrador));
    }

    [Fact]
    public async Task ChatFlotante_MuestraLaConsultaAbiertaMasReciente()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var primera = await CrearConsultaAsync(chat, asunto: "Primera");
        var segunda = await CrearConsultaAsync(chat, asunto: "Segunda");
        await Task.Delay(20); // que el último mensaje sea claramente posterior
        await chat.EnviarAsync(primera, DuenoId, esPersonal: false, "Escribo de nuevo en la primera");

        Assert.Equal(primera, await chat.UltimaAbiertaAsync(DuenoId));

        await chat.CerrarAsync(primera, CuidadorId);
        Assert.Equal(segunda, await chat.UltimaAbiertaAsync(DuenoId));
    }

    [Fact]
    public async Task ChatFlotante_SinConsultasAbiertas_NoDevuelveNinguna()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var id = await CrearConsultaAsync(chat);
        await chat.CerrarAsync(id, CuidadorId);

        Assert.Null(await chat.UltimaAbiertaAsync(DuenoId));
        Assert.Null(await chat.UltimaAbiertaAsync(OtroDuenoId));
    }

    [Fact]
    public async Task ContarNoLeidos_CadaParteVeSoloLoQueLeCorresponde()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var deAna = await CrearConsultaAsync(chat);
        var deLuis = await CrearConsultaAsync(chat, OtroDuenoId);
        await chat.EnviarAsync(deAna, CuidadorId, esPersonal: true, "Hasta las 6 p. m.");
        await chat.EnviarAsync(deAna, AdministradorId, esPersonal: true, "Los sábados hasta las 2 p. m.");
        await chat.EnviarAsync(deLuis, CuidadorId, esPersonal: true, "Con gusto");

        Assert.Equal(2, await chat.ContarNoLeidosAsync(DuenoId, esPersonal: false));
        Assert.Equal(1, await chat.ContarNoLeidosAsync(OtroDuenoId, esPersonal: false));
        // El personal tiene sin leer la primera pregunta de cada consulta
        Assert.Equal(2, await chat.ContarNoLeidosAsync(CuidadorId, esPersonal: true));

        // Al abrir la consulta, el dueño queda al día
        await chat.ObtenerAsync(deAna, DuenoId, esPersonal: false);
        Assert.Equal(0, await chat.ContarNoLeidosAsync(DuenoId, esPersonal: false));

        // Las consultas cerradas ya no cuentan para el personal
        await chat.CerrarAsync(deLuis, CuidadorId);
        Assert.Equal(1, await chat.ContarNoLeidosAsync(AdministradorId, esPersonal: true));
    }

    [Fact]
    public async Task MarcarLeidos_SoloEnSusConsultasYDevuelveLoQueQueda()
    {
        using var contexto = await CrearContextoAsync();
        var chat = Servicio(contexto);
        var deAna = await CrearConsultaAsync(chat);
        var deLuis = await CrearConsultaAsync(chat, OtroDuenoId);
        await chat.EnviarAsync(deAna, CuidadorId, esPersonal: true, "Respuesta para Ana");
        await chat.EnviarAsync(deLuis, CuidadorId, esPersonal: true, "Respuesta para Luis");

        // Ana no puede marcar como leída la consulta de Luis
        Assert.Equal(1, await chat.MarcarLeidosAsync(deLuis, DuenoId, esPersonal: false));
        Assert.Equal(1, await chat.ContarNoLeidosAsync(OtroDuenoId, esPersonal: false));

        Assert.Equal(0, await chat.MarcarLeidosAsync(deAna, DuenoId, esPersonal: false));

        // El personal marca una consulta y le queda la otra
        Assert.Equal(1, await chat.MarcarLeidosAsync(deAna, CuidadorId, esPersonal: true));
    }
}
