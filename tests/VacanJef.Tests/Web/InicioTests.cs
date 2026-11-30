using Microsoft.EntityFrameworkCore;
using VacanJef.Core.Entities;
using VacanJef.Core.Enums;
using VacanJef.Infrastructure.Data;
using VacanJef.Web.Models.Inicio;
using VacanJef.Web.Servicios;

namespace VacanJef.Tests.Web;

// TT-014 / UI-004: panel de inicio por rol
public class InicioTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 1);

    private const int Ana = 1;      // dueña
    private const int Beto = 2;     // otro dueño
    private const int Carla = 3;    // cuidadora
    private const int Toby = 1;     // de Ana
    private const int Luna = 2;     // de Ana
    private const int Rex = 3;      // de Beto
    private const int Patio = 1;
    private const int Jardin = 2;
    private const int Bodega = 3;   // desactivada

    // ---------- Dueño ----------

    [Fact]
    public async Task Dueno_SoloVeSusDatos()
    {
        using var contexto = await ContextoAsync();
        await ReservaAsync(contexto, Toby, Ana, Hoy.AddDays(-1), Hoy.AddDays(2), EstadoReserva.Activa, Patio);
        await ReservaAsync(contexto, Luna, Ana, Hoy.AddDays(5), Hoy.AddDays(7));
        await ReservaAsync(contexto, Rex, Beto, Hoy, Hoy.AddDays(3), EstadoReserva.Activa, Jardin);
        await AvisoAsync(contexto, Ana, "Reserva confirmada", leida: false);
        await AvisoAsync(contexto, Ana, "Nueva observación", leida: true);
        await AvisoAsync(contexto, Beto, "De otro dueño", leida: false);

        var resumen = await new ServicioInicio(contexto).DuenoAsync(Ana, Hoy);

        Assert.Equal(2, resumen.Mascotas);
        var enCurso = Assert.Single(resumen.EnCurso);
        Assert.Equal("Toby", enCurso.Mascota);
        Assert.True(enCurso.TieneCamara);
        Assert.Equal("Luna", resumen.Proxima?.Mascota);
        Assert.Equal(1, resumen.AvisosSinLeer);
        Assert.Equal(2, resumen.Avisos.Count);
        Assert.DoesNotContain(resumen.Avisos, a => a.Titulo == "De otro dueño");
    }

    [Fact]
    public async Task Dueno_SinReservas_DevuelveVacio()
    {
        using var contexto = await ContextoAsync();

        var resumen = await new ServicioInicio(contexto).DuenoAsync(Ana, Hoy);

        Assert.Empty(resumen.EnCurso);
        Assert.Null(resumen.Proxima);
        Assert.Equal(0, resumen.AvisosSinLeer);
        Assert.Empty(resumen.Avisos);
    }

    [Fact]
    public async Task Dueno_NoCuentaMascotasInactivasNiReservasPasadasOCanceladas()
    {
        using var contexto = await ContextoAsync();
        contexto.Mascotas.Add(new Mascota { Id = 10, DuenoId = Ana, Nombre = "Vieja", Raza = "Criollo", Activo = false });
        await contexto.SaveChangesAsync();
        await ReservaAsync(contexto, Toby, Ana, Hoy.AddDays(-5), Hoy.AddDays(-2));
        await ReservaAsync(contexto, Luna, Ana, Hoy.AddDays(3), Hoy.AddDays(4), EstadoReserva.Cancelada);

        var resumen = await new ServicioInicio(contexto).DuenoAsync(Ana, Hoy);

        Assert.Equal(2, resumen.Mascotas);
        Assert.Null(resumen.Proxima);
    }

    [Fact]
    public async Task Dueno_MuestraMaximoTresAvisosRecientes()
    {
        using var contexto = await ContextoAsync();
        for (var i = 0; i < 5; i++)
            await AvisoAsync(contexto, Ana, $"Aviso {i}", leida: false, minutos: i);

        var resumen = await new ServicioInicio(contexto).DuenoAsync(Ana, Hoy);

        Assert.Equal(ServicioInicio.MaximoAvisos, resumen.Avisos.Count);
        Assert.Equal("Aviso 4", resumen.Avisos[0].Titulo);
        Assert.Equal(5, resumen.AvisosSinLeer);
    }

    // ---------- Guardería (cuidador y administrador) ----------

    [Fact]
    public async Task Guarderia_CuentaLlegadasSalidasEnCursoYCamaras()
    {
        using var contexto = await ContextoAsync();
        await ReservaAsync(contexto, Toby, Ana, Hoy, Hoy.AddDays(2));                                     // llegada
        await ReservaAsync(contexto, Luna, Ana, Hoy.AddDays(-2), Hoy, EstadoReserva.Activa, Patio);      // sale hoy
        await ReservaAsync(contexto, Rex, Beto, Hoy.AddDays(-1), Hoy.AddDays(3), EstadoReserva.Activa); // en curso sin cámara
        await ReservaAsync(contexto, Rex, Beto, Hoy.AddDays(1), Hoy.AddDays(2));                         // futura: no cuenta

        var resumen = await new ServicioInicio(contexto).GuarderiaAsync(Hoy);

        Assert.Equal(1, resumen.LlegadasHoy);
        Assert.Equal(1, resumen.SalidasHoy);
        Assert.Equal(2, resumen.EnCurso);
        Assert.Equal(2, resumen.CamarasActivas);
        Assert.Equal(1, resumen.CamarasLibres);
    }

    [Fact]
    public async Task Guarderia_ObservacionesDeHoySegunHoraDeColombia()
    {
        using var contexto = await ContextoAsync();
        var reserva = await ReservaAsync(contexto, Toby, Ana, Hoy, Hoy.AddDays(2), EstadoReserva.Activa, Patio);
        // 1/12 00:00 en Colombia = 1/12 05:00 UTC
        await ObservacionAsync(contexto, reserva, new DateTime(2026, 12, 1, 4, 59, 0, DateTimeKind.Utc));  // 30/11 en Colombia
        await ObservacionAsync(contexto, reserva, new DateTime(2026, 12, 1, 5, 0, 0, DateTimeKind.Utc));
        await ObservacionAsync(contexto, reserva, new DateTime(2026, 12, 2, 4, 59, 0, DateTimeKind.Utc));

        var resumen = await new ServicioInicio(contexto).GuarderiaAsync(Hoy);

        Assert.Equal(2, resumen.ObservacionesHoy);
    }

    // ---------- Administrador ----------

    [Fact]
    public async Task Administracion_OcupacionProximasYUsuariosActivos()
    {
        using var contexto = await ContextoAsync();
        await ReservaAsync(contexto, Toby, Ana, Hoy.AddDays(-1), Hoy.AddDays(2), EstadoReserva.Activa, Patio);
        await ReservaAsync(contexto, Luna, Ana, Hoy, Hoy.AddDays(1));
        await ReservaAsync(contexto, Rex, Beto, Hoy, Hoy.AddDays(1), EstadoReserva.Cancelada);         // no ocupa cupo
        await ReservaAsync(contexto, Rex, Beto, Hoy.AddDays(3), Hoy.AddDays(4));                        // próxima
        await ReservaAsync(contexto, Rex, Beto, Hoy.AddDays(ServicioInicio.DiasProximos + 1), Hoy.AddDays(10)); // fuera del rango

        var resumen = await new ServicioInicio(contexto).AdministracionAsync(Hoy, capacidad: 10);

        Assert.Equal(2, resumen.OcupadosHoy);
        Assert.Equal(10, resumen.Capacidad);
        Assert.Equal(1, resumen.ReservasProximas);
        Assert.Equal(3, resumen.UsuariosActivos);
        Assert.Equal(1, resumen.Guarderia.EnCurso);
    }

    // ---------- Presentación ----------

    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(3, 10, 30)]
    [InlineData(7, 12, 60)]
    [InlineData(12, 10, 100)]
    [InlineData(5, 0, 0)]
    public void Paso_RedondeaADecenasEntre0Y100(int parte, int total, int esperado)
    {
        Assert.Equal(esperado, InicioViewModel.Paso(parte, total));
    }

    [Fact]
    public void Porcentaje_YFechaLarga_EnEspanol()
    {
        var modelo = new InicioViewModel { Hoy = Hoy };

        Assert.Equal("martes, 1 de diciembre de 2026", modelo.FechaLarga);
        Assert.Equal("25 %", InicioViewModel.Porcentaje(1, 4));
        Assert.Equal("0 %", InicioViewModel.Porcentaje(1, 0));
    }

    // ---------- Datos de prueba ----------

    private static async Task<VacanJefDbContext> ContextoAsync()
    {
        var contexto = new VacanJefDbContext(new DbContextOptionsBuilder<VacanJefDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        contexto.Users.AddRange(
            new Usuario { Id = Ana, UserName = "ana@ejemplo.com", Email = "ana@ejemplo.com", Nombre = "Ana" },
            new Usuario { Id = Beto, UserName = "beto@ejemplo.com", Email = "beto@ejemplo.com", Nombre = "Beto" },
            new Usuario { Id = Carla, UserName = "carla@ejemplo.com", Email = "carla@ejemplo.com", Nombre = "Carla" },
            new Usuario { Id = 4, UserName = "inactivo@ejemplo.com", Email = "inactivo@ejemplo.com", Nombre = "Inactivo", Activo = false });
        contexto.Mascotas.AddRange(
            new Mascota { Id = Toby, DuenoId = Ana, Nombre = "Toby", Raza = "Criollo", Edad = 3, PesoKg = 12.5m },
            new Mascota { Id = Luna, DuenoId = Ana, Nombre = "Luna", Raza = "Pug", Edad = 2, PesoKg = 8m },
            new Mascota { Id = Rex, DuenoId = Beto, Nombre = "Rex", Raza = "Labrador", Edad = 4, PesoKg = 30m });
        contexto.Camaras.AddRange(
            new Camara { Id = Patio, Nombre = "Patio", UrlStream = "rtsp://localhost:8554/camara1" },
            new Camara { Id = Jardin, Nombre = "Jardín", UrlStream = "rtsp://localhost:8554/camara2" },
            new Camara { Id = Bodega, Nombre = "Bodega", UrlStream = "rtsp://localhost:8554/camara3", Activa = false });
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        return contexto;
    }

    private static async Task<int> ReservaAsync(VacanJefDbContext contexto, int mascotaId, int duenoId,
        DateOnly ingreso, DateOnly salida, EstadoReserva estado = EstadoReserva.Confirmada, int? camaraId = null)
    {
        var reserva = new Reserva
        {
            MascotaId = mascotaId,
            DuenoId = duenoId,
            FechaIngreso = ingreso,
            FechaSalida = salida,
            Servicio = TipoServicio.Basico,
            CostoTotal = 50000m,
            Estado = estado,
            CamaraId = camaraId,
            IngresoReal = estado == EstadoReserva.Activa ? DateTime.UtcNow : null,
        };
        contexto.Reservas.Add(reserva);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        return reserva.Id;
    }

    private static async Task AvisoAsync(VacanJefDbContext contexto, int usuarioId, string titulo, bool leida, int minutos = 0)
    {
        var creada = new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc).AddMinutes(minutos);
        contexto.Notificaciones.Add(new Notificacion
        {
            UsuarioId = usuarioId,
            Evento = "EVT-PRUEBA",
            Titulo = titulo,
            Mensaje = "Mensaje de prueba",
            Enlace = "/Reservas",
            CreadaEn = creada,
            LeidaEn = leida ? creada.AddMinutes(1) : null,
        });
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
    }

    private static async Task ObservacionAsync(VacanJefDbContext contexto, int reservaId, DateTime creadoEnUtc)
    {
        contexto.Observaciones.Add(new Observacion
        {
            ReservaId = reservaId,
            AutorId = Carla,
            Tipo = TipoObservacion.Salud,
            Detalle = "Comió bien",
            CreadoEn = creadoEnUtc,
        });
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
    }
}
