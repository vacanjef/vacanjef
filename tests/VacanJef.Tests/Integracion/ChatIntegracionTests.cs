using System.Net;
using VacanJef.Core.Constantes;

namespace VacanJef.Tests.Integracion;

// HU-018: autorización real de las rutas del chat
public class ChatIntegracionTests(FabricaVacanJef fabrica) : IClassFixture<FabricaVacanJef>
{
    [Theory]
    [InlineData("/Mensajes")]
    [InlineData("/Consultas")]
    public async Task SinSesion_RedirigeAlInicioDeSesion(string ruta)
    {
        using var cliente = fabrica.CrearCliente();

        var respuesta = await cliente.GetAsync(ruta);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("/Cuenta/IniciarSesion", respuesta.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Dueno_VeSusMensajesPeroNoLasConsultasDelPersonal()
    {
        var correo = await fabrica.CrearUsuarioAsync(Roles.Dueno);
        using var cliente = fabrica.CrearCliente();
        await FabricaVacanJef.IniciarSesionAsync(cliente, correo);

        var mensajes = await cliente.GetAsync("/Mensajes");
        var consultas = await cliente.GetAsync("/Consultas");

        Assert.Equal(HttpStatusCode.OK, mensajes.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, consultas.StatusCode);
        Assert.Contains("/Cuenta/AccesoDenegado", consultas.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Cuidador_VeLaBandejaDeConsultas()
    {
        var correo = await fabrica.CrearUsuarioAsync(Roles.Cuidador);
        using var cliente = fabrica.CrearCliente();
        await FabricaVacanJef.IniciarSesionAsync(cliente, correo);

        var respuesta = await cliente.GetAsync("/Consultas");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task Dueno_ConsultaInexistente_Devuelve404()
    {
        var correo = await fabrica.CrearUsuarioAsync(Roles.Dueno);
        using var cliente = fabrica.CrearCliente();
        await FabricaVacanJef.IniciarSesionAsync(cliente, correo);

        var respuesta = await cliente.GetAsync("/Mensajes/Conversacion/999999");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task Dueno_VeElChatFlotanteYSuWidgetResponde()
    {
        var correo = await fabrica.CrearUsuarioAsync(Roles.Dueno);
        using var cliente = fabrica.CrearCliente();
        await FabricaVacanJef.IniciarSesionAsync(cliente, correo);

        var inicio = await cliente.GetStringAsync("/");
        var widget = await cliente.GetAsync("/Mensajes/Widget");

        Assert.Contains("vj-chat-flotante", inicio);
        Assert.Equal(HttpStatusCode.OK, widget.StatusCode);
        Assert.Contains("\"conversacion\":null", await widget.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cuidador_NoVeElChatFlotante()
    {
        var correo = await fabrica.CrearUsuarioAsync(Roles.Cuidador);
        using var cliente = fabrica.CrearCliente();
        await FabricaVacanJef.IniciarSesionAsync(cliente, correo);

        var inicio = await cliente.GetStringAsync("/");

        Assert.DoesNotContain("vj-chat-flotante", inicio);
    }

    [Fact]
    public async Task Dueno_ElBotonDelChatTraeElContadorDeNoLeidos()
    {
        var correo = await fabrica.CrearUsuarioAsync(Roles.Dueno);
        using var cliente = fabrica.CrearCliente();
        await FabricaVacanJef.IniciarSesionAsync(cliente, correo);

        var inicio = await cliente.GetStringAsync("/");
        var contador = await cliente.GetAsync("/Mensajes/NoLeidos");

        Assert.Contains("id=\"vj-cf-aviso\"", inicio);
        Assert.Contains("mensajes-contador.js", inicio);
        Assert.DoesNotContain("vj-icono-mensajes", inicio);
        Assert.Equal(HttpStatusCode.OK, contador.StatusCode);
        Assert.Contains("\"noLeidos\":0", await contador.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cuidador_NoTieneContadorDeMensajes()
    {
        var correo = await fabrica.CrearUsuarioAsync(Roles.Cuidador);
        using var cliente = fabrica.CrearCliente();
        await FabricaVacanJef.IniciarSesionAsync(cliente, correo);

        var inicio = await cliente.GetStringAsync("/");

        Assert.DoesNotContain("vj-icono-mensajes", inicio);
        Assert.DoesNotContain("mensajes-contador.js", inicio);
    }
}
