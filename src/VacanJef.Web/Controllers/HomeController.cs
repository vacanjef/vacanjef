using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VacanJef.Core.Constantes;
using VacanJef.Infrastructure.Data;
using VacanJef.Web.Models;
using VacanJef.Web.Models.Inicio;
using VacanJef.Web.Servicios;

namespace VacanJef.Web.Controllers;

public class HomeController(IWebHostEnvironment entorno) : Controller
{
    // Visitante: portada pública. Usuario con sesión: panel de inicio de su rol (TT-014, UI-004).
    public async Task<IActionResult> Index(
        [FromServices] VacanJefDbContext contexto,
        [FromServices] IConfiguration configuracion)
    {
        if (User.Identity?.IsAuthenticated != true
            || !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            return View();
        }

        var servicio = new ServicioInicio(contexto);
        var hoy = ServicioReservas.HoyEnColombia();
        var modelo = new InicioViewModel
        {
            Hoy = hoy,
            Nombre = await servicio.NombreAsync(usuarioId) ?? string.Empty,
        };

        // Si un usuario tiene varios roles se muestra el de mayor nivel (igual que el menú)
        if (User.IsInRole(Roles.Administrador))
            modelo.Administracion = await servicio.AdministracionAsync(hoy, OpcionesReservas.Desde(configuracion).CapacidadDiaria);
        else if (User.IsInRole(Roles.Cuidador))
            modelo.Guarderia = await servicio.GuarderiaAsync(hoy);
        else if (User.IsInRole(Roles.Dueno))
            modelo.Dueno = await servicio.DuenoAsync(usuarioId, hoy);
        else
            return View();

        return View("Inicio", modelo);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // TT-003: guía de estilos, solo disponible en desarrollo
    public IActionResult GuiaEstilos()
    {
        return entorno.IsDevelopment() ? View() : NotFound();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    // TT-014: páginas de estado en español (404 y otros códigos sin contenido).
    // Program.cs la invoca con UseStatusCodePagesWithReExecute; el código de respuesta original se conserva.
    // Solo muestra texto: no cambia datos, así que también atiende las peticiones POST que se reejecutan
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Estado(int id)
    {
        if (HttpContext.Features.Get<IStatusCodeReExecuteFeature>() is null)
            return NotFound();

        return View(id);
    }
}
