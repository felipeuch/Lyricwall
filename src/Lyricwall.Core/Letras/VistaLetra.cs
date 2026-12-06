namespace Lyricwall.Core.Letras;

/// <summary>
/// Lo que la ventana debe mostrar en un momento dado. La ventana no decide nada:
/// solo copia estos textos a la pantalla.
/// </summary>
/// <param name="HayCancion">false si no hay nada sonando: la ventana se oculta.</param>
/// <param name="Anterior">Línea ya cantada (se muestra tenue).</param>
/// <param name="Actual">Línea que se está cantando (resaltada).</param>
/// <param name="Siguiente">Línea que viene (se muestra tenue).</param>
/// <param name="Nota">Aviso breve: "Buscando letra…", "Sin letra disponible", etc. Vacío si no hay aviso.</param>
/// <param name="EnPausa">true si la canción no está sonando: la ventana se atenúa.</param>
public sealed record VistaLetra(
    bool HayCancion,
    string Anterior,
    string Actual,
    string Siguiente,
    string Nota,
    bool EnPausa)
{
    /// <summary>Vista para cuando no hay ninguna canción.</summary>
    public static readonly VistaLetra Vacia = new(false, "", "", "", "", false);
}
