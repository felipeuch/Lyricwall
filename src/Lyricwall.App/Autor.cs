using System.ComponentModel;
using System.Diagnostics;

namespace Lyricwall.App;

/// <summary>
/// Datos del autor de Lyricwall, en un solo lugar para usarlos en la Configuración
/// y en el menú de la bandeja.
/// </summary>
internal static class Autor
{
    public const string Nombre = "Felipe Silva";

    public const string UrlLinkedIn = "https://www.linkedin.com/in/felipeasilvaf/";

    /// <summary>Versión de la app, por ejemplo "1.0.0".</summary>
    public static string Version { get; } =
        typeof(Autor).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>Abre el perfil de LinkedIn del autor en el navegador predeterminado.</summary>
    public static void AbrirLinkedIn()
    {
        try
        {
            // UseShellExecute = true: Windows abre la dirección con el navegador predeterminado
            Process.Start(new ProcessStartInfo(UrlLinkedIn) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            Registro.Escribir($"No se pudo abrir el navegador: {ex.Message}");
        }
    }
}
