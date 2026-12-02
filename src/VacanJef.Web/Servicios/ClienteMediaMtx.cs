using System.Net.Http.Headers;
using System.Text;

namespace VacanJef.Web.Servicios;

// HU-007: VacanJef reenvía la oferta WebRTC del navegador al endpoint WHEP de MediaMTX
// (POST {base}/{ruta}/whep con Content-Type application/sdp) y devuelve la respuesta.
// El video viaja directo entre MediaMTX y el navegador; VacanJef solo hace la negociación.
// TT-018: en producción, MediaMTX se publica por un túnel HTTPS y exige usuario y clave de lectura,
// para que solo VacanJef pueda pedir el video. Las credenciales viven en la configuración del servidor
// (Monitoreo__MediaMtxUsuario y Monitoreo__MediaMtxClave) y nunca llegan al navegador.
public class ClienteMediaMtx
{
    public const string SeccionConfiguracion = "Monitoreo:MediaMtxWebRtc";
    public const string SeccionUsuario = "Monitoreo:MediaMtxUsuario";
    public const string SeccionClave = "Monitoreo:MediaMtxClave";
    public const string UrlPorDefecto = "http://localhost:8889";

    private static readonly HttpClient Compartido = new() { Timeout = TimeSpan.FromSeconds(10) };

    private readonly string urlBase;
    private readonly AuthenticationHeaderValue? autorizacion;
    private readonly HttpClient cliente;

    public ClienteMediaMtx(string urlBase, HttpClient? http = null)
        : this(urlBase, usuario: null, clave: null, http)
    {
    }

    public ClienteMediaMtx(string urlBase, string? usuario, string? clave, HttpClient? http = null)
    {
        this.urlBase = urlBase.TrimEnd('/');
        cliente = http ?? Compartido;

        if (!string.IsNullOrEmpty(usuario) && !string.IsNullOrEmpty(clave))
        {
            autorizacion = new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{usuario}:{clave}")));
        }
    }

    public static string UrlDesde(IConfiguration configuracion) =>
        (configuracion[SeccionConfiguracion] ?? UrlPorDefecto).TrimEnd('/');

    public static ClienteMediaMtx Desde(IConfiguration configuracion) =>
        new(UrlDesde(configuracion), configuracion[SeccionUsuario], configuracion[SeccionClave]);

    // Devuelve la respuesta SDP, o null si MediaMTX no está disponible o la cámara no transmite
    public async Task<string?> NegociarAsync(string ruta, string oferta, CancellationToken cancelacion = default)
    {
        try
        {
            using var contenido = new StringContent(oferta, Encoding.UTF8);
            contenido.Headers.ContentType = new MediaTypeHeaderValue("application/sdp");

            using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"{urlBase}/{ruta}/whep") { Content = contenido };
            if (autorizacion is not null)
                solicitud.Headers.Authorization = autorizacion;

            // Si el túnel es de ngrok (plan gratuito), evita su página de aviso para navegadores
            solicitud.Headers.TryAddWithoutValidation("ngrok-skip-browser-warning", "1");

            using var respuesta = await cliente.SendAsync(solicitud, cancelacion);
            if (!respuesta.IsSuccessStatusCode)
                return null;

            var sdp = await respuesta.Content.ReadAsStringAsync(cancelacion);
            return sdp.StartsWith("v=0", StringComparison.Ordinal) ? sdp : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException)
        {
            return null;
        }
    }
}
