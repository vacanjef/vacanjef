using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VacanJef.Core.Constantes;
using VacanJef.Web.Models.Chat;
using VacanJef.Web.Servicios;

namespace VacanJef.Web.Controllers;

// HU-018: el dueño escribe sus preguntas o inquietudes al personal de la guardería
[Authorize(Roles = Roles.Dueno)]
public class MensajesController(ServicioChat chat) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        return View(await chat.ListarDelClienteAsync(usuarioId));
    }

    [HttpGet]
    public IActionResult Nueva() => View(new NuevaConsultaViewModel());

    // Chat flotante (chat-flotante.js): la consulta abierta más reciente, o null para mostrar el formulario
    [HttpGet]
    public async Task<IActionResult> Widget()
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        var id = await chat.UltimaAbiertaAsync(usuarioId);
        var detalle = id is int conversacionId ? await chat.ObtenerAsync(conversacionId, usuarioId, esPersonal: false) : null;

        return Json(new
        {
            conversacion = detalle is null ? null : new { detalle.Id, detalle.Asunto, detalle.Mensajes },
        });
    }

    [HttpPost]
    public async Task<IActionResult> Nueva(NuevaConsultaViewModel modelo)
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        var esFetch = Request.Headers.XRequestedWith == "fetch";

        if (!ModelState.IsValid)
        {
            if (esFetch)
            {
                var error = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault();
                return BadRequest(new { error = error ?? "Revise los datos de la consulta." });
            }
            return View(modelo);
        }

        var (resultado, conversacionId) = await chat.CrearAsync(usuarioId, modelo.Asunto, modelo.Mensaje);
        if (!resultado.Exito || conversacionId is null)
        {
            if (esFetch)
                return BadRequest(new { error = resultado.Mensaje });
            ModelState.AddModelError(string.Empty, resultado.Mensaje);
            return View(modelo);
        }

        if (esFetch)
            return Json(new { id = conversacionId });

        TempData["Mensaje"] = resultado.Mensaje;
        return RedirectToAction(nameof(Conversacion), new { id = conversacionId });
    }

    [HttpGet]
    public async Task<IActionResult> Conversacion(int id)
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        var conversacion = await chat.ObtenerAsync(id, usuarioId, esPersonal: false);
        if (conversacion is null)
            return NotFound();

        return View("~/Views/Mensajes/Conversacion.cshtml", new HiloChatViewModel
        {
            Conversacion = conversacion,
            VistaPersonal = false,
            Controlador = "Mensajes",
            AccionEnviar = nameof(Enviar),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Enviar(int id, MensajeFormViewModel modelo)
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        if (!ModelState.IsValid)
        {
            var error = ServicioChat.ValidarTexto(modelo.Texto ?? string.Empty) ?? "Revise el mensaje.";
            return MensajesController.RespuestaEnvio(this, id, ResultadoGestion.Error(error), null);
        }

        var (resultado, mensaje) = await chat.EnviarAsync(id, usuarioId, esPersonal: false, modelo.Texto);

        return RespuestaEnvio(this, id, resultado, mensaje);
    }

    // Con fetch (chat.js) responde JSON; sin JavaScript, vuelve a la conversación
    internal static IActionResult RespuestaEnvio(Controller controlador, int id, ResultadoGestion resultado, MensajeChatViewModel? mensaje)
    {
        if (controlador.Request.Headers.XRequestedWith == "fetch")
        {
            return resultado.Exito && mensaje is not null
                ? controlador.Json(mensaje)
                : controlador.BadRequest(new { error = resultado.Mensaje });
        }

        if (!resultado.Exito)
            controlador.TempData["Error"] = resultado.Mensaje;

        return controlador.RedirectToAction(nameof(Conversacion), new { id });
    }

    // Número de mensajes sin leer en el botón del chat flotante (mensajes-contador.js)
    [HttpGet]
    public async Task<IActionResult> NoLeidos()
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        return Json(new { noLeidos = await chat.ContarNoLeidosAsync(usuarioId, esPersonal: false) });
    }

    [HttpPost]
    public async Task<IActionResult> Leer(int id)
    {
        if (ObtenerUsuarioId() is not int usuarioId)
            return Challenge();

        return Json(new { noLeidos = await chat.MarcarLeidosAsync(id, usuarioId, esPersonal: false) });
    }

    private int? ObtenerUsuarioId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
