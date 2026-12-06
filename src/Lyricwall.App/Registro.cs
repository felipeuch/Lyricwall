using System.Diagnostics;
using System.IO;

namespace Lyricwall.App;

/// <summary>
/// Registro de diagnóstico en un archivo de texto. Reemplaza a la consola de la fase 3:
/// si algo falla, este archivo cuenta qué pasó.
/// </summary>
/// <remarks>
/// Ubicación: %LOCALAPPDATA%\Lyricwall\lyricwall.log
/// Cuando pasa de 1 MB, se renombra a lyricwall.log.anterior y se empieza uno nuevo.
/// </remarks>
internal static class Registro
{
    private const long TamanoMaximoBytes = 1_000_000;

    private static readonly Lock Candado = new();

    public static string Ruta { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Lyricwall", "lyricwall.log");

    public static void Escribir(string mensaje)
    {
        var linea = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {mensaje}";

        // También aparece en la ventana de depuración de VS Code
        Debug.WriteLine(linea);

        try
        {
            lock (Candado)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Ruta)!);

                var archivo = new FileInfo(Ruta);
                if (archivo.Exists && archivo.Length > TamanoMaximoBytes)
                {
                    File.Move(Ruta, Ruta + ".anterior", overwrite: true);
                }

                File.AppendAllText(Ruta, linea + Environment.NewLine);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Si no se puede escribir el registro, la app sigue funcionando igual
        }
    }
}
