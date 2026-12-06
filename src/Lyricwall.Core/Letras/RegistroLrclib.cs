namespace Lyricwall.Core.Letras;

/// <summary>
/// Una canción tal como la devuelve la API de LRCLIB.
/// Los nombres coinciden con los campos del JSON (trackName, artistName, etc.).
/// También es lo que se guarda en la caché local.
/// </summary>
public sealed record RegistroLrclib(
    long Id,
    string? TrackName,
    string? ArtistName,
    string? AlbumName,
    double Duration,
    bool Instrumental,
    string? PlainLyrics,
    string? SyncedLyrics);
