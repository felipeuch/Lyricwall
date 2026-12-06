namespace Lyricwall.Core.Letras;

/// <summary>
/// Una línea de una letra sincronizada.
/// </summary>
/// <param name="Tiempo">Momento de la canción en que empieza esta línea.</param>
/// <param name="Texto">Texto de la línea. Vacío en las pausas instrumentales.</param>
public sealed record LineaLetra(TimeSpan Tiempo, string Texto);
