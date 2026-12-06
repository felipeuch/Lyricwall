using Windows.Media.Control;

// Alias para no escribir el nombre completo (y muy largo) del enum de SMTC
using EstadoSmtc = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Lyricwall.Core.Media;

/// <summary>
/// Lee la canción que está sonando en Windows mediante SMTC
/// (System Media Transport Controls): la misma API que usa Windows para el
/// panel de medios y las teclas multimedia. Funciona con cualquier app que
/// publique ahí su reproducción, como Spotify o Apple Music.
/// </summary>
public sealed class MonitorMedios
{
    // Inicio del identificador de Apple Music para Windows
    // (por ejemplo "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App")
    private const string PrefijoAppleMusic = "AppleInc.AppleMusicWin";

    // Separador que usa Apple Music entre artista y álbum: espacio, guion largo (—), espacio
    private const string SeparadorAppleMusic = " — ";

    private readonly GlobalSystemMediaTransportControlsSessionManager _administrador;

    // El constructor es privado: para crear el monitor se usa CrearAsync,
    // porque obtener el administrador de sesiones de Windows es asíncrono.
    private MonitorMedios(GlobalSystemMediaTransportControlsSessionManager administrador)
    {
        _administrador = administrador;
    }

    /// <summary>
    /// Crea el monitor pidiéndole a Windows el administrador de sesiones de medios.
    /// </summary>
    public static async Task<MonitorMedios> CrearAsync()
    {
        var administrador = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        return new MonitorMedios(administrador);
    }

    /// <summary>
    /// Devuelve qué está sonando ahora, o null si ninguna app está publicando
    /// una sesión de medios.
    /// </summary>
    public async Task<InstantaneaReproduccion?> ObtenerInstantaneaAsync()
    {
        // La sesión "actual" es la que Windows considera principal:
        // la que responde a las teclas multimedia del teclado.
        var sesion = _administrador.GetCurrentSession();
        if (sesion is null)
        {
            return null;
        }

        var propiedades = await sesion.TryGetMediaPropertiesAsync();
        var lineaTiempo = sesion.GetTimelineProperties();
        var infoReproduccion = sesion.GetPlaybackInfo();

        var app = sesion.SourceAppUserModelId;
        var (artista, album) = CorregirArtistaYAlbum(
            app,
            propiedades.Artist ?? string.Empty,
            propiedades.AlbumTitle ?? string.Empty);

        var cancion = new CancionActual(
            App: app,
            Titulo: propiedades.Title ?? string.Empty,
            Artista: artista,
            Album: album,
            Duracion: lineaTiempo.EndTime - lineaTiempo.StartTime);

        var estado = ConvertirEstado(infoReproduccion.PlaybackStatus);
        var posicion = EstimarPosicion(lineaTiempo, estado, cancion.Duracion);

        return new InstantaneaReproduccion(cancion, estado, posicion);
    }

    /// <summary>
    /// Apple Music para Windows publica el artista y el álbum juntos en el campo
    /// de artista ("Anuel AA — Real Hasta La Muerte II") y deja el álbum vacío.
    /// Aquí los separamos. Solo se aplica a Apple Music y solo si el álbum viene
    /// vacío, para no modificar los datos de otras apps que sí los envían bien.
    /// </summary>
    private static (string Artista, string Album) CorregirArtistaYAlbum(
        string app, string artista, string album)
    {
        bool esAppleMusic = app.StartsWith(PrefijoAppleMusic, StringComparison.OrdinalIgnoreCase);
        if (!esAppleMusic || !string.IsNullOrWhiteSpace(album))
        {
            return (artista, album);
        }

        int indice = artista.IndexOf(SeparadorAppleMusic, StringComparison.Ordinal);
        if (indice < 0)
        {
            return (artista, album);
        }

        return (
            artista[..indice].Trim(),
            artista[(indice + SeparadorAppleMusic.Length)..].Trim());
    }

    private static EstadoReproduccion ConvertirEstado(EstadoSmtc estadoSmtc) => estadoSmtc switch
    {
        EstadoSmtc.Playing => EstadoReproduccion.Reproduciendo,
        EstadoSmtc.Paused => EstadoReproduccion.Pausado,
        EstadoSmtc.Stopped or EstadoSmtc.Closed => EstadoReproduccion.Detenido,
        _ => EstadoReproduccion.Desconocido,
    };

    /// <summary>
    /// SMTC no entrega la posición "en vivo": entrega la posición que tenía la
    /// canción cuando la app la informó por última vez (LastUpdatedTime), y las
    /// apps no la actualizan a cada instante. Si la canción está sonando,
    /// sumamos el tiempo transcurrido desde esa última actualización.
    /// </summary>
    private static TimeSpan EstimarPosicion(
        GlobalSystemMediaTransportControlsSessionTimelineProperties lineaTiempo,
        EstadoReproduccion estado,
        TimeSpan duracion)
    {
        var posicion = lineaTiempo.Position;

        // Algunas apps dejan LastUpdatedTime vacío; en ese caso no estimamos
        if (estado == EstadoReproduccion.Reproduciendo && lineaTiempo.LastUpdatedTime != default)
        {
            var transcurrido = DateTimeOffset.Now - lineaTiempo.LastUpdatedTime;
            if (transcurrido > TimeSpan.Zero)
            {
                posicion += transcurrido;
            }
        }

        // Mantener la posición dentro de los límites de la canción
        if (duracion > TimeSpan.Zero && posicion > duracion)
        {
            posicion = duracion;
        }

        if (posicion < TimeSpan.Zero)
        {
            posicion = TimeSpan.Zero;
        }

        return posicion;
    }
}
