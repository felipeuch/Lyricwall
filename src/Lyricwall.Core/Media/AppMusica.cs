namespace Lyricwall.Core.Media;

/// <summary>
/// Apps de música que Lyricwall reconoce. Sirve para tratamientos específicos,
/// como el desfase propio de cada app o la corrección de datos de Apple Music.
/// </summary>
public enum AppMusica
{
    Spotify,
    AppleMusic,
    Otra,
}

/// <summary>
/// Reconoce la app de música a partir del identificador que entrega Windows (SMTC).
/// </summary>
public static class AppsMusica
{
    // Ejemplos de identificadores:
    //   Spotify (Microsoft Store): "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"
    //   Spotify (instalador web): "Spotify.exe"
    //   Apple Music:              "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App"
    private const string PrefijoAppleMusic = "AppleInc.AppleMusicWin";

    public static AppMusica Detectar(string identificadorApp)
    {
        if (identificadorApp.StartsWith(PrefijoAppleMusic, StringComparison.OrdinalIgnoreCase))
        {
            return AppMusica.AppleMusic;
        }

        if (identificadorApp.Contains("Spotify", StringComparison.OrdinalIgnoreCase))
        {
            return AppMusica.Spotify;
        }

        return AppMusica.Otra;
    }
}
