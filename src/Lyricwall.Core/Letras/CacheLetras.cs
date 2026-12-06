using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Lyricwall.Core.Media;

namespace Lyricwall.Core.Letras;

/// <summary>
/// Guarda en disco las letras ya descargadas, para no volver a pedirlas a LRCLIB
/// y para que funcionen sin internet. Cada canción es un archivo JSON.
/// </summary>
/// <remarks>
/// Ubicación por defecto: %LOCALAPPDATA%\Lyricwall\cache\letras
/// (por ejemplo C:\Users\Felipe\AppData\Local\Lyricwall\cache\letras).
/// Se puede borrar la carpeta sin problema: las letras se vuelven a descargar.
/// </remarks>
public sealed class CacheLetras
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,

        // Guarda tildes y símbolos como texto legible ("Ctrl+Alt+L", "canción")
        // en vez de códigos como \u002B. Es seguro porque el archivo no se usa en una página web.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public CacheLetras(string? carpeta = null)
    {
        Carpeta = carpeta ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Lyricwall", "cache", "letras");
    }

    /// <summary>Carpeta donde se guardan las letras.</summary>
    public string Carpeta { get; }

    /// <summary>
    /// Lee la letra guardada de la canción, o devuelve null si no está en la caché.
    /// </summary>
    public async Task<RegistroLrclib?> LeerAsync(CancionActual cancion, CancellationToken cancelacion)
    {
        var ruta = RutaPara(cancion);
        if (!File.Exists(ruta))
        {
            return null;
        }

        try
        {
            await using var archivo = File.OpenRead(ruta);
            return await JsonSerializer.DeserializeAsync<RegistroLrclib>(archivo, OpcionesJson, cancelacion);
        }
        catch (JsonException)
        {
            // Archivo dañado: lo ignoramos y la letra se descarga de nuevo
            return null;
        }
    }

    /// <summary>
    /// Guarda la letra de la canción.
    /// </summary>
    public async Task GuardarAsync(CancionActual cancion, RegistroLrclib registro, CancellationToken cancelacion)
    {
        Directory.CreateDirectory(Carpeta);

        var ruta = RutaPara(cancion);

        // Se escribe primero un archivo temporal y luego se renombra. Así, si el
        // programa se cierra a mitad de la escritura, nunca queda un archivo a medias.
        var temporal = ruta + ".tmp";
        await using (var archivo = File.Create(temporal))
        {
            await JsonSerializer.SerializeAsync(archivo, registro, OpcionesJson, cancelacion);
        }

        File.Move(temporal, ruta, overwrite: true);
    }

    /// <summary>
    /// Nombre de archivo a partir del artista y el título. Se usa un hash (SHA-256)
    /// porque los nombres de canciones pueden tener caracteres no válidos en Windows,
    /// como "?" o ":". El JSON guardado incluye el artista y el título reales.
    /// </summary>
    private string RutaPara(CancionActual cancion)
    {
        var clave = $"{cancion.Artista.Trim().ToLowerInvariant()}|{cancion.Titulo.Trim().ToLowerInvariant()}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clave)));
        return Path.Combine(Carpeta, hash[..32].ToLowerInvariant() + ".json");
    }
}
