using System.Text.Json;

namespace VacanJef.Web.Servicios;

// TT-018: servidores STUN/TURN que el navegador usa para recibir el video cuando la cámara está en otra red
// (por ejemplo, la guardería detrás de su router y el dueño en su celular). Se configuran como texto JSON en
// Monitoreo__IceServers, con el mismo formato de RTCPeerConnection:
//   [{"urls":"stun:stun.relay.metered.ca:80"},{"urls":"turn:global.relay.metered.ca:80","username":"…","credential":"…"}]
// Solo se entregan en la página de video, después de autorizar el acceso a la estadía.
// Si la clave no existe o el JSON no es válido, se usa una lista vacía (funciona en la misma red local).
public static class ServidoresIce
{
    public const string Seccion = "Monitoreo:IceServers";
    public const string Ninguno = "[]";

    public static string Desde(IConfiguration configuracion) => Normalizar(configuracion[Seccion]);

    public static string Normalizar(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return Ninguno;

        try
        {
            using var documento = JsonDocument.Parse(valor);
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Array)
                return Ninguno;

            foreach (var servidor in raiz.EnumerateArray())
            {
                if (servidor.ValueKind != JsonValueKind.Object || !servidor.TryGetProperty("urls", out _))
                    return Ninguno;
            }

            return raiz.GetRawText();
        }
        catch (JsonException)
        {
            return Ninguno;
        }
    }
}
