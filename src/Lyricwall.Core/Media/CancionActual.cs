namespace Lyricwall.Core.Media;

/// <summary>
/// Datos de la canción que está sonando, tal como los publica la app de música.
/// </summary>
/// <param name="App">Identificador de la app que reproduce (por ejemplo "Spotify.exe").</param>
/// <param name="Titulo">Título de la canción. Vacío si la app no lo informa.</param>
/// <param name="Artista">Artista. Vacío si la app no lo informa.</param>
/// <param name="Album">Álbum. Vacío si la app no lo informa.</param>
/// <param name="Duracion">Duración total. Cero si la app no la informa.</param>
public sealed record CancionActual(
    string App,
    string Titulo,
    string Artista,
    string Album,
    TimeSpan Duracion)
{
    /// <summary>
    /// Identifica la canción para detectar cuándo cambia.
    /// No incluye la duración, porque algunas apps la informan
    /// unos instantes después de empezar la canción.
    /// </summary>
    public string Clave => $"{App}|{Artista}|{Titulo}";
}
