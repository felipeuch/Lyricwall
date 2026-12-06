using System.Text.Json.Serialization;
using Lyricwall.Core.Media;

namespace Lyricwall.Core.Ajustes;

/// <summary>
/// Preferencias del usuario. Se guardan en un archivo JSON entre sesiones.
/// </summary>
public sealed class Configuracion
{
    public const double OpacidadMinima = 0.2;
    public const double OpacidadMaxima = 1.0;
    public const double OpacidadPorDefecto = 1.0;

    public const double TamanoMinimo = 16;
    public const double TamanoMaximo = 64;
    public const double TamanoPorDefecto = 32;

    public const int DesfaseMaximoMs = 3000;

    // Apple Music para Windows informa la posición con alrededor de 1,5 s de retraso
    // respecto de lo que se escucha (medido en Windows 11), así que viene corregido de fábrica
    public const int DesfaseAppleMusicPorDefectoMs = 1500;

    public const double AnchoMinimo = 300;
    public const double AnchoMaximo = 4000;

    public const string AtajoPorDefecto = "Ctrl+Alt+L";

    /// <summary>Opacidad del texto, de 0.2 (casi invisible) a 1 (opaco).</summary>
    public double Opacidad { get; set; } = OpacidadPorDefecto;

    /// <summary>Tamaño de la línea actual, en píxeles. Las demás líneas se escalan a partir de este.</summary>
    public double TamanoFuente { get; set; } = TamanoPorDefecto;

    // Corrección de sincronización en milisegundos, una por app, porque cada una informa
    // la posición con su propio retraso (por ejemplo, Apple Music va algo más tarde que Spotify).
    // Positivo: la letra aparece antes. Negativo: aparece después.

    /// <summary>Corrección de sincronización para Spotify, en milisegundos.</summary>
    public int DesfaseSpotifyMs { get; set; }

    /// <summary>Corrección de sincronización para Apple Music, en milisegundos.</summary>
    public int DesfaseAppleMusicMs { get; set; } = DesfaseAppleMusicPorDefectoMs;

    /// <summary>Corrección de sincronización para las demás apps, en milisegundos.</summary>
    public int DesfaseOtrasMs { get; set; }

    /// <summary>
    /// Desfase único de versiones anteriores ("desfaseMs" en el archivo). Solo se lee para
    /// migrarlo: al cargar se copia a las tres apps y ya no se vuelve a guardar.
    /// </summary>
    [JsonPropertyName("desfaseMs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DesfaseAnteriorMs { get; set; }

    /// <summary>
    /// Ancho de la ventana de letras, en píxeles. Las líneas más largas pasan al
    /// siguiente renglón. null = ancho por defecto según la pantalla.
    /// </summary>
    public double? AnchoVentana { get; set; }

    /// <summary>Si el cambio de línea se anima (deslizamiento estilo Spotify).</summary>
    public bool Animaciones { get; set; } = true;

    /// <summary>
    /// Si se avisa cuando la letra puede ser de otra versión de la canción
    /// (duración distinta en LRCLIB). Desactivado por defecto.
    /// </summary>
    public bool AvisoVersionDudosa { get; set; }

    /// <summary>Combinación de teclas para mostrar u ocultar la letra, por ejemplo "Ctrl+Alt+L".</summary>
    public string Atajo { get; set; } = AtajoPorDefecto;

    /// <summary>Si la ventana de letras está visible.</summary>
    public bool LetraVisible { get; set; } = true;

    /// <summary>
    /// Posición elegida por el usuario: centro horizontal y borde inferior de la ventana.
    /// Se guarda el borde inferior porque el alto cambia con las líneas largas, y así el texto
    /// crece hacia arriba sin moverse de donde lo dejaste. null = posición por defecto.
    /// </summary>
    public double? CentroX { get; set; }

    /// <inheritdoc cref="CentroX"/>
    public double? BaseY { get; set; }

    /// <summary>
    /// Corrige valores fuera de rango, por ejemplo si alguien editó el archivo a mano.
    /// </summary>
    public void Normalizar()
    {
        Opacidad = double.IsFinite(Opacidad)
            ? Math.Clamp(Opacidad, OpacidadMinima, OpacidadMaxima)
            : OpacidadPorDefecto;

        TamanoFuente = double.IsFinite(TamanoFuente)
            ? Math.Clamp(TamanoFuente, TamanoMinimo, TamanoMaximo)
            : TamanoPorDefecto;

        // Migrar el desfase único de versiones anteriores
        if (DesfaseAnteriorMs is { } anterior)
        {
            DesfaseSpotifyMs = anterior;
            DesfaseAppleMusicMs = anterior;
            DesfaseOtrasMs = anterior;
            DesfaseAnteriorMs = null;
        }

        DesfaseSpotifyMs = Math.Clamp(DesfaseSpotifyMs, -DesfaseMaximoMs, DesfaseMaximoMs);
        DesfaseAppleMusicMs = Math.Clamp(DesfaseAppleMusicMs, -DesfaseMaximoMs, DesfaseMaximoMs);
        DesfaseOtrasMs = Math.Clamp(DesfaseOtrasMs, -DesfaseMaximoMs, DesfaseMaximoMs);

        if (AnchoVentana is { } ancho)
        {
            AnchoVentana = double.IsFinite(ancho) ? Math.Clamp(ancho, AnchoMinimo, AnchoMaximo) : null;
        }

        if (string.IsNullOrWhiteSpace(Atajo))
        {
            Atajo = AtajoPorDefecto;
        }

        if (CentroX is { } x && !double.IsFinite(x))
        {
            CentroX = null;
        }

        if (BaseY is { } y && !double.IsFinite(y))
        {
            BaseY = null;
        }
    }

    /// <summary>
    /// Vuelve a los valores por defecto la apariencia y la sincronización.
    /// No toca la posición, el atajo ni la visibilidad.
    /// </summary>
    public void RestablecerValores()
    {
        Opacidad = OpacidadPorDefecto;
        TamanoFuente = TamanoPorDefecto;
        AnchoVentana = null;
        Animaciones = true;
        AvisoVersionDudosa = false;
        DesfaseSpotifyMs = 0;
        DesfaseAppleMusicMs = DesfaseAppleMusicPorDefectoMs;
        DesfaseOtrasMs = 0;
    }

    /// <summary>Desfase que corresponde a la app de música indicada.</summary>
    public int DesfasePara(AppMusica app) => app switch
    {
        AppMusica.Spotify => DesfaseSpotifyMs,
        AppMusica.AppleMusic => DesfaseAppleMusicMs,
        _ => DesfaseOtrasMs,
    };
}
