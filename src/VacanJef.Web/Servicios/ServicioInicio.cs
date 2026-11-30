using Microsoft.EntityFrameworkCore;
using VacanJef.Core.Enums;
using VacanJef.Infrastructure.Data;

namespace VacanJef.Web.Servicios;

public record EstadiaDelDueno(int ReservaId, int MascotaId, string Mascota, DateOnly FechaSalida, bool TieneCamara);

public record ReservaProxima(int ReservaId, string Mascota, DateOnly FechaIngreso, DateOnly FechaSalida, TipoServicio Servicio);

public record AvisoReciente(int Id, string Titulo, string? Enlace, DateTime CreadaEn);

public record ResumenDueno(
    int Mascotas,
    IReadOnlyList<EstadiaDelDueno> EnCurso,
    ReservaProxima? Proxima,
    int AvisosSinLeer,
    IReadOnlyList<AvisoReciente> Avisos);

public record ResumenGuarderia(
    int LlegadasHoy,
    int SalidasHoy,
    int EnCurso,
    int CamarasLibres,
    int CamarasActivas,
    int ObservacionesHoy);

public record ResumenAdministracion(
    ResumenGuarderia Guarderia,
    int OcupadosHoy,
    int Capacidad,
    int ReservasProximas,
    int UsuariosActivos);

// TT-014: datos del panel de inicio de cada rol (UI-004).
// Solo lectura: no cambia el estado de ninguna entidad.
// El dueño solo ve sus propias mascotas, reservas y avisos.
public class ServicioInicio(VacanJefDbContext contexto)
{
    public const int DiasProximos = 7;
    public const int MaximoAvisos = 3;

    public async Task<string?> NombreAsync(int usuarioId) =>
        await contexto.Users.AsNoTracking()
            .Where(u => u.Id == usuarioId)
            .Select(u => u.Nombre)
            .FirstOrDefaultAsync();

    public async Task<ResumenDueno> DuenoAsync(int duenoId, DateOnly hoy)
    {
        var mascotas = await contexto.Mascotas.AsNoTracking()
            .CountAsync(m => m.DuenoId == duenoId && m.Activo);

        var enCurso = await contexto.Reservas.AsNoTracking()
            .Where(r => r.DuenoId == duenoId && r.Estado == EstadoReserva.Activa)
            .OrderBy(r => r.FechaSalida)
            .Select(r => new EstadiaDelDueno(r.Id, r.MascotaId, r.Mascota!.Nombre, r.FechaSalida, r.CamaraId != null))
            .ToListAsync();

        var proxima = await contexto.Reservas.AsNoTracking()
            .Where(r => r.DuenoId == duenoId && r.Estado == EstadoReserva.Confirmada && r.FechaSalida >= hoy)
            .OrderBy(r => r.FechaIngreso)
            .Select(r => new ReservaProxima(r.Id, r.Mascota!.Nombre, r.FechaIngreso, r.FechaSalida, r.Servicio))
            .FirstOrDefaultAsync();

        var sinLeer = await contexto.Notificaciones.AsNoTracking()
            .CountAsync(n => n.UsuarioId == duenoId && n.LeidaEn == null);

        var avisos = await contexto.Notificaciones.AsNoTracking()
            .Where(n => n.UsuarioId == duenoId)
            .OrderByDescending(n => n.CreadaEn)
            .Take(MaximoAvisos)
            .Select(n => new AvisoReciente(n.Id, n.Titulo, n.Enlace, n.CreadaEn))
            .ToListAsync();

        return new ResumenDueno(mascotas, enCurso, proxima, sinLeer, avisos);
    }

    // Panel del cuidador (y parte del panel del administrador)
    public async Task<ResumenGuarderia> GuarderiaAsync(DateOnly hoy)
    {
        var reservas = contexto.Reservas.AsNoTracking();

        // Mismo criterio que /Estadias (HU-014): llegadas = confirmadas que ya deberían haber ingresado
        var llegadas = await reservas.CountAsync(r =>
            r.Estado == EstadoReserva.Confirmada && r.FechaIngreso <= hoy && r.FechaSalida >= hoy);
        var salidas = await reservas.CountAsync(r => r.Estado == EstadoReserva.Activa && r.FechaSalida <= hoy);
        var enCurso = await reservas.CountAsync(r => r.Estado == EstadoReserva.Activa);

        var camarasActivas = await contexto.Camaras.AsNoTracking().CountAsync(c => c.Activa);
        var camarasOcupadas = await reservas
            .Where(r => r.Estado == EstadoReserva.Activa && r.CamaraId != null && r.Camara!.Activa)
            .Select(r => r.CamaraId)
            .Distinct()
            .CountAsync();

        // Las observaciones se guardan en UTC; el día empieza a las 00:00 de Colombia (05:00 UTC)
        var inicioDiaUtc = DateTime.SpecifyKind(hoy.ToDateTime(TimeOnly.MinValue).AddHours(5), DateTimeKind.Utc);
        var observacionesHoy = await contexto.Observaciones.AsNoTracking()
            .CountAsync(o => o.CreadoEn >= inicioDiaUtc && o.CreadoEn < inicioDiaUtc.AddDays(1));

        return new ResumenGuarderia(
            llegadas,
            salidas,
            enCurso,
            Math.Max(0, camarasActivas - camarasOcupadas),
            camarasActivas,
            observacionesHoy);
    }

    public async Task<ResumenAdministracion> AdministracionAsync(DateOnly hoy, int capacidad)
    {
        var guarderia = await GuarderiaAsync(hoy);

        // Misma regla de cupos que la gestión de reservas (HU-006)
        var ocupacion = await new ServicioGestionReservas(contexto).OcupacionAsync(hoy, capacidad, 1);
        var ocupadosHoy = ocupacion.Count > 0 ? ocupacion[0].Ocupados : 0;

        var limite = hoy.AddDays(DiasProximos);
        var proximas = await contexto.Reservas.AsNoTracking()
            .CountAsync(r => r.Estado == EstadoReserva.Confirmada && r.FechaIngreso > hoy && r.FechaIngreso <= limite);

        var usuarios = await contexto.Users.AsNoTracking().CountAsync(u => u.Activo);

        return new ResumenAdministracion(guarderia, ocupadosHoy, capacidad, proximas, usuarios);
    }
}
