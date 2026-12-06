namespace Lyricwall.Core.Media;

/// <summary>
/// "Foto" de la reproducción en un momento dado: qué suena, en qué estado
/// y en qué posición. Es lo que necesitará la ventana de letras para saber
/// qué línea resaltar.
/// </summary>
/// <param name="Cancion">La canción que está sonando.</param>
/// <param name="Estado">Reproduciendo, pausada, etc.</param>
/// <param name="Posicion">Posición estimada dentro de la canción en este momento.</param>
public sealed record InstantaneaReproduccion(
    CancionActual Cancion,
    EstadoReproduccion Estado,
    TimeSpan Posicion);
