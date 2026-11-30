namespace VacanJef.Core.Entities;

// HU-018: mensaje dentro de una consulta. DelPersonal indica si lo escribió un cuidador o un administrador.
public class MensajeChat
{
    public int Id { get; set; }
    public int ConversacionId { get; set; }
    public int AutorId { get; set; }
    public bool DelPersonal { get; set; }
    public string Texto { get; set; } = string.Empty;
    public DateTime EnviadoEn { get; set; } = DateTime.UtcNow;
    public DateTime? LeidoEn { get; set; } // null = la otra parte todavía no lo ha visto

    public Conversacion? Conversacion { get; set; }
    public Usuario? Autor { get; set; }
}
