using Lyricwall.Core.Media;

namespace Lyricwall.Core.Letras;

/// <summary>
/// Origen de letras en internet. La implementación real es <see cref="ClienteLrclib"/>.
/// Tener una interfaz permite probar ServicioLetras con una fuente falsa,
/// sin conexión, y en el futuro agregar otras fuentes de letras.
/// </summary>
public interface IFuenteLetras : IDisposable
{
    /// <summary>
    /// Busca la letra más adecuada para la canción, o null si no hay ninguna.
    /// </summary>
    Task<RegistroLrclib?> BuscarAsync(CancionActual cancion, CancellationToken cancelacion);

    /// <summary>
    /// Devuelve todas las versiones distintas de la letra, de la más a la menos probable.
    /// </summary>
    Task<List<RegistroLrclib>> BuscarCandidatosAsync(CancionActual cancion, CancellationToken cancelacion);
}
