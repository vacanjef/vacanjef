using VacanJef.Core.Enums;

namespace VacanJef.Core.Entities;

// HU-018: consulta de un dueño al personal de la guardería (chat de la página).
// Solo la abre un usuario con sesión; la responden los cuidadores y los administradores.
public class Conversacion
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public string Asunto { get; set; } = string.Empty;
    public EstadoConversacion Estado { get; set; } = EstadoConversacion.Abierta;
    public DateTime CreadaEn { get; set; } = DateTime.UtcNow;
    public DateTime UltimoMensajeEn { get; set; } = DateTime.UtcNow;
    public DateTime? CerradaEn { get; set; }
    public int? CerradaPorId { get; set; }

    public Usuario? Cliente { get; set; }
    public ICollection<MensajeChat> Mensajes { get; set; } = new List<MensajeChat>();
}
