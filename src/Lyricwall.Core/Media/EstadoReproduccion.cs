namespace Lyricwall.Core.Media;

/// <summary>
/// Estado de reproducción simplificado. Traduce los estados de SMTC
/// a los pocos que le importan a Lyricwall.
/// </summary>
public enum EstadoReproduccion
{
    Desconocido,
    Reproduciendo,
    Pausado,
    Detenido,
}
