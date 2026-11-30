using System.Net;
using VacanJef.Core.Constantes;

namespace VacanJef.Tests.Integracion;

// TT-014: portada, panel de inicio por rol, logo y páginas de estado en español
public class DisenoTests(FabricaVacanJef fabrica) : IClassFixture<FabricaVacanJef>
{
    [Fact]
    public async Task Portada_Visitante_MuestraComoFuncionaYFavicon()
    {
        using var cliente = fabrica.CrearCliente();

        var html = await cliente.GetStringAsync("/");

        Assert.Contains("mo funciona?", html);
        Assert.Contains("/img/favicon.svg", html);
        Assert.Contains("/img/marca/logo-club-canino.webp", html);
        Assert.Contains("carruselPortada", html);
        Assert.Contains("carruselDia", html);
        Assert.Contains("vj-modulo-home vj-visitante", html);
        Assert.Contains("Crear cuenta", html);
    }

    [Fact]
    public async Task Inicio_Dueno_MuestraSuPanel()
    {
        var html = await InicioComoAsync(Roles.Dueno);

        Assert.Contains("Hola, Persona de prueba", html);
        Assert.Contains("Nueva reserva", html);
        Assert.Contains("Avisos sin leer", html);
        Assert.DoesNotContain("mo funciona?", html);
    }

    [Fact]
    public async Task Inicio_Cuidador_MuestraPanelDeGuarderiaSinOcupacion()
    {
        var html = await InicioComoAsync(Roles.Cuidador);

        Assert.Contains("Llegadas por confirmar", html);
        Assert.Contains("Registrar observaci", html);
        Assert.DoesNotContain("titulo-ocupacion", html);
        Assert.DoesNotContain("/Auditoria\">Auditor", html);
    }

    [Fact]
    public async Task Inicio_Administrador_MuestraOcupacionYAccesos()
    {
        var html = await InicioComoAsync(Roles.Administrador);

        Assert.Contains("titulo-ocupacion", html);
        Assert.Contains("Llegadas por confirmar", html);
        Assert.Contains("/GestionReservas", html);
        Assert.Contains("vj-barra-", html);
    }

    [Fact]
    public async Task IniciarSesion_LlevaLaClaseDelModuloParaSuFoto()
    {
        using var cliente = fabrica.CrearCliente();

        var html = await cliente.GetStringAsync("/Cuenta/IniciarSesion");

        Assert.Contains("vj-modulo-cuenta vj-visitante", html);
    }

    [Fact]
    public async Task Inicio_ConSesion_LlevaLaClaseDeSesion()
    {
        var html = await InicioComoAsync(Roles.Dueno);

        Assert.Contains("vj-modulo-home vj-sesion", html);
    }

    [Fact]
    public async Task RutaInexistente_Devuelve404ConPaginaEnEspanol()
    {
        using var cliente = fabrica.CrearCliente();

        var respuesta = await cliente.GetAsync("/no-existe-esta-pagina");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Contains("No encontramos esta p", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Estado_VisitaDirecta_NoSeMuestra()
    {
        using var cliente = fabrica.CrearCliente();

        var respuesta = await cliente.GetAsync("/Home/Estado/500");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task Logo_SeSirveComoSvg()
    {
        using var cliente = fabrica.CrearCliente();

        var respuesta = await cliente.GetAsync("/img/logo-vacanjef.svg");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("image/svg+xml", respuesta.Content.Headers.ContentType?.MediaType);
    }

    private async Task<string> InicioComoAsync(string rol)
    {
        var correo = await fabrica.CrearUsuarioAsync(rol);
        using var cliente = fabrica.CrearCliente();
        await FabricaVacanJef.IniciarSesionAsync(cliente, correo);

        var respuesta = await cliente.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return await respuesta.Content.ReadAsStringAsync();
    }
}
