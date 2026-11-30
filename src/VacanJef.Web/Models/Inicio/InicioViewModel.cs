using System.Globalization;
using VacanJef.Web.Servicios;

namespace VacanJef.Web.Models.Inicio;

// TT-014: panel de inicio por rol. Solo una de las tres secciones tiene datos.
public class InicioViewModel
{
    public string Nombre { get; set; } = string.Empty;
    public DateOnly Hoy { get; set; }
    public ResumenDueno? Dueno { get; set; }
    public ResumenGuarderia? Guarderia { get; set; }
    public ResumenAdministracion? Administracion { get; set; }

    private static readonly string[] Dias = ["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"];
    private static readonly string[] Meses =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    // "domingo, 29 de noviembre de 2026" sin depender de la cultura del servidor
    public string FechaLarga =>
        $"{Dias[(int)Hoy.DayOfWeek]}, {Hoy.Day} de {Meses[Hoy.Month - 1]} de {Hoy.Year}";

    public static string Porcentaje(int parte, int total) =>
        total <= 0 ? "0 %" : Math.Round(parte * 100m / total).ToString("0", CultureInfo.InvariantCulture) + " %";

    // Ancho de la barra de ocupación en pasos de 10 (clases vj-barra-0 … vj-barra-100; la CSP no permite style="")
    public static int Paso(int parte, int total) =>
        total <= 0 ? 0 : Math.Clamp((int)Math.Round(parte * 10m / total) * 10, 0, 100);
}
