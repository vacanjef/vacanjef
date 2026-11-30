using System.ComponentModel.DataAnnotations;
using VacanJef.Core.Enums;

namespace VacanJef.Web.Models.Chat;

// HU-018: chat de consultas
public record ConversacionResumen(
    int Id, string Asunto, string Cliente, EstadoConversacion Estado, DateTime UltimoMensajeEn, int NoLeidos);

// También es lo que viaja por SignalR (evento "mensajeChat") y lo que devuelve el envío con fetch
public record MensajeChatViewModel(
    int Id, int ConversacionId, string Autor, bool DelPersonal, string Texto, DateTime EnviadoEn, string Hora);

public class ConversacionDetalle
{
    public int Id { get; init; }
    public string Asunto { get; init; } = string.Empty;
    public string Cliente { get; init; } = string.Empty;
    public EstadoConversacion Estado { get; init; }
    public DateTime CreadaEn { get; init; }
    public IReadOnlyList<MensajeChatViewModel> Mensajes { get; init; } = [];
}

public class HiloChatViewModel
{
    public ConversacionDetalle Conversacion { get; init; } = new();
    public bool VistaPersonal { get; init; }
    public string Controlador { get; init; } = string.Empty;
    public string AccionEnviar { get; init; } = string.Empty;
}

public class NuevaConsultaViewModel
{
    [Required(ErrorMessage = "Escriba el asunto.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "El asunto debe tener entre 3 y 120 caracteres.")]
    [Display(Name = "Asunto")]
    public string Asunto { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escriba su pregunta.")]
    [StringLength(1000, ErrorMessage = "El mensaje admite máximo 1000 caracteres.")]
    [Display(Name = "Su pregunta")]
    public string Mensaje { get; set; } = string.Empty;
}

public class MensajeFormViewModel
{
    [Required(ErrorMessage = "Escriba un mensaje.")]
    [StringLength(1000, ErrorMessage = "El mensaje admite máximo 1000 caracteres.")]
    [Display(Name = "Mensaje")]
    public string Texto { get; set; } = string.Empty;
}
