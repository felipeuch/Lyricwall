using System.Text.Encodings.Web;
using System.Text.Json;

namespace Lyricwall.Core.Ajustes;

/// <summary>
/// Lee y guarda la configuración en un archivo JSON.
/// </summary>
/// <remarks>
/// Ubicación por defecto: %APPDATA%\Lyricwall\configuracion.json
/// (por ejemplo C:\Users\Felipe\AppData\Roaming\Lyricwall\configuracion.json).
/// Si el archivo se borra o se daña, la app vuelve a los valores por defecto.
/// </remarks>
public sealed class AlmacenConfiguracion
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,

        // Guarda tildes y símbolos como texto legible ("Ctrl+Alt+L", "canción")
        // en vez de códigos como \u002B. Es seguro porque el archivo no se usa en una página web.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public AlmacenConfiguracion(string? ruta = null)
    {
        Ruta = ruta ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Lyricwall", "configuracion.json");
    }

    /// <summary>Ruta del archivo de configuración.</summary>
    public string Ruta { get; }

    /// <summary>
    /// Carga la configuración guardada, o la configuración por defecto si no existe o está dañada.
    /// </summary>
    public Configuracion Cargar()
    {
        Configuracion? configuracion = null;

        try
        {
            if (File.Exists(Ruta))
            {
                var json = File.ReadAllText(Ruta);
                configuracion = JsonSerializer.Deserialize<Configuracion>(json, OpcionesJson);
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Archivo dañado o inaccesible: se usan los valores por defecto
        }

        configuracion ??= new Configuracion();
        configuracion.Normalizar();
        return configuracion;
    }

    /// <summary>
    /// Guarda la configuración. Escribe primero un archivo temporal y luego lo renombra,
    /// para no dejar el archivo a medias si la app se cierra durante la escritura.
    /// </summary>
    public void Guardar(Configuracion configuracion)
    {
        var carpeta = Path.GetDirectoryName(Ruta);
        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta);
        }

        var temporal = Ruta + ".tmp";
        File.WriteAllText(temporal, JsonSerializer.Serialize(configuracion, OpcionesJson));
        File.Move(temporal, Ruta, overwrite: true);
    }
}
