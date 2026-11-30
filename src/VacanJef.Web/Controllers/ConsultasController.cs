using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VacanJef.Core.Constantes;
using VacanJef.Core.Enums;
using VacanJef.Web.Models.Chat;
using VacanJef.Web.Servicios;

namespace VacanJef.Web.Controllers;

// HU-018: los cuidadores y los administradores responden las consultas de los dueños
[Authorize(Roles = Roles.Cuidador + "," + Roles.Administrador)]
public class ConsultasController(ServicioChat chat) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? estado)
    {
        var filtro = string.Equals(estado, nameof(EstadoConversacion.Cerrada), StringComparison.OrdinalIgnoreCase)
            ? EstadoConversacion.Cerrada
            : EstadoConversacion.Abierta;

        ViewData["Estado"] = filtro;
        return View(await chat.ListarParaPersonalAsync(filtro));
    }

    [HttpGet]
    public async Task<IActionResult> Conversacion(int id)
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        var conversacion = await chat.ObtenerAsync(id, usuarioId, esPersonal: true);
        if (conversacion is null)
            return NotFound();

        return View("~/Views/Consultas/Conversacion.cshtml", new HiloChatViewModel
        {
            Conversacion = conversacion,
            VistaPersonal = true,
            Controlador = "Consultas",
            AccionEnviar = nameof(Responder),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Responder(int id, MensajeFormViewModel modelo)
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        if (!ModelState.IsValid)
        {
            var error = ServicioChat.ValidarTexto(modelo.Texto ?? string.Empty) ?? "Revise el mensaje.";
            return MensajesController.RespuestaEnvio(this, id, ResultadoGestion.Error(error), null);
        }

        var (resultado, mensaje) = await chat.EnviarAsync(id, usuarioId, esPersonal: true, modelo.Texto);

        return MensajesController.RespuestaEnvio(this, id, resultado, mensaje);
    }

    [HttpPost]
    public async Task<IActionResult> Cerrar(int id)
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        var resultado = await chat.CerrarAsync(id, usuarioId);
        TempData[resultado.Exito ? "Mensaje" : "Error"] = resultado.Mensaje;
        return RedirectToAction(nameof(Conversacion), new { id });
    }

    private int? ObtenerUsuarioId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
