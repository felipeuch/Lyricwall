using System.IO;
using Microsoft.Win32;

namespace Lyricwall.App.Nativo;

/// <summary>
/// Activa o desactiva que Lyricwall se abra al iniciar sesión en Windows.
/// </summary>
/// <remarks>
/// Usa la clave del registro del usuario actual
/// HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run,
/// que no necesita permisos de administrador. Es la misma lista que muestra
/// Windows en Configuración → Aplicaciones → Inicio y en el Administrador de tareas.
/// </remarks>
internal static class InicioConWindows
{
    private const string NombreValor = "Lyricwall";
    private const string ClaveRun = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Cuando el usuario desactiva una app de inicio desde Windows (Configuración o el
    // Administrador de tareas), Windows no borra la entrada de "Run": anota aquí que
    // está desactivada. El primer byte del valor es impar cuando está desactivada.
    private const string ClaveAprobados = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    /// <summary>Ruta del .exe que se está ejecutando.</summary>
    private static string? RutaEjecutable => Environment.ProcessPath;

    /// <summary>
    /// true si se está ejecutando la versión de desarrollo (dotnet run, carpeta bin),
    /// y no un .exe publicado.
    /// </summary>
    public static bool EsVersionDeDesarrollo
    {
        get
        {
            var ruta = RutaEjecutable ?? "";
            var separador = Path.DirectorySeparatorChar;
            return ruta.Contains($"{separador}bin{separador}Debug{separador}", StringComparison.OrdinalIgnoreCase)
                   || ruta.Contains($"{separador}bin{separador}Release{separador}", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// true si Lyricwall está en la lista de inicio y no fue desactivado desde Windows.
    /// </summary>
    public static bool EstaActivado
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(ClaveRun);
            if (run?.GetValue(NombreValor) is not string)
            {
                return false;
            }

            using var aprobados = Registry.CurrentUser.OpenSubKey(ClaveAprobados);
            bool desactivadoDesdeWindows =
                aprobados?.GetValue(NombreValor) is byte[] { Length: > 0 } estado && (estado[0] & 1) == 1;

            return !desactivadoDesdeWindows;
        }
    }

    /// <summary>Agrega Lyricwall al inicio de Windows con la ruta del .exe actual.</summary>
    public static void Activar()
    {
        var ruta = RutaEjecutable
            ?? throw new InvalidOperationException("No se pudo obtener la ruta de Lyricwall.exe.");

        using (var run = Registry.CurrentUser.CreateSubKey(ClaveRun))
        {
            run.SetValue(NombreValor, Comando(ruta));
        }

        // Si se había desactivado desde Windows, se quita esa marca para que vuelva a estar activo
        using var aprobados = Registry.CurrentUser.OpenSubKey(ClaveAprobados, writable: true);
        aprobados?.DeleteValue(NombreValor, throwOnMissingValue: false);
    }

    /// <summary>Quita Lyricwall del inicio de Windows.</summary>
    public static void Desactivar()
    {
        using var run = Registry.CurrentUser.OpenSubKey(ClaveRun, writable: true);
        run?.DeleteValue(NombreValor, throwOnMissingValue: false);
    }

    /// <summary>
    /// Si Lyricwall está en el inicio pero el .exe se movió de carpeta, actualiza la ruta.
    /// No hace nada con la versión de desarrollo, para no reemplazar la ruta del .exe publicado.
    /// </summary>
    public static void ActualizarRutaSiCambio()
    {
        if (EsVersionDeDesarrollo || RutaEjecutable is not { } ruta)
        {
            return;
        }

        using var run = Registry.CurrentUser.OpenSubKey(ClaveRun, writable: true);
        if (run?.GetValue(NombreValor) is string actual && actual != Comando(ruta))
        {
            run.SetValue(NombreValor, Comando(ruta));
            Registro.Escribir($"Ruta de inicio con Windows actualizada: {ruta}");
        }
    }

    // Entre comillas, por si la ruta tiene espacios (por ejemplo "C:\Mis programas\...")
    private static string Comando(string ruta) => $"\"{ruta}\"";
}
