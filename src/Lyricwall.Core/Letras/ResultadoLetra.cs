namespace Lyricwall.Core.Letras;

/// <summary>
/// Qué pasó al buscar la letra de una canción.
/// </summary>
public enum EstadoLetra
{
    /// <summary>Se encontró letra (sincronizada o solo texto).</summary>
    Encontrada,

    /// <summary>La canción está registrada como instrumental: no tiene letra.</summary>
    Instrumental,

    /// <summary>LRCLIB no tiene letra para esta canción.</summary>
    NoEncontrada,

    /// <summary>No se pudo consultar (sin internet, LRCLIB caído, etc.).</summary>
    Error,
}

/// <summary>
/// Resultado de buscar una letra.
/// </summary>
/// <param name="Estado">Qué pasó.</param>
/// <param name="Letra">La letra, solo cuando el estado es Encontrada.</param>
/// <param name="DesdeCache">true si la letra se leyó de la caché local y no de internet.</param>
/// <param name="MensajeError">Detalle del error, solo cuando el estado es Error.</param>
/// <param name="Registro">
/// Registro de LRCLIB del que salió la letra (título, artista, álbum y duración).
/// Sirve para saber qué versión se usó cuando la letra no calza con la música.
/// </param>
public sealed record ResultadoLetra(
    EstadoLetra Estado,
    Letra? Letra = null,
    bool DesdeCache = false,
    string? MensajeError = null,
    RegistroLrclib? Registro = null)
{
    public static ResultadoLetra NoEncontrada() => new(EstadoLetra.NoEncontrada);

    public static ResultadoLetra ConError(string mensaje) => new(EstadoLetra.Error, MensajeError: mensaje);
}
