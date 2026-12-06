namespace Lyricwall.Core.Letras;

/// <summary>
/// Letra de una canción, ya interpretada. Puede venir sincronizada
/// (líneas con tiempo) o solo como texto plano.
/// </summary>
public sealed class Letra
{
    public Letra(IReadOnlyList<LineaLetra> lineas, string textoPlano)
    {
        Lineas = lineas;
        TextoPlano = textoPlano;
    }

    /// <summary>Líneas con su tiempo, ordenadas. Vacía si la letra no está sincronizada.</summary>
    public IReadOnlyList<LineaLetra> Lineas { get; }

    /// <summary>Letra completa sin tiempos. Puede estar vacía.</summary>
    public string TextoPlano { get; }

    public bool EsSincronizada => Lineas.Count > 0;

    /// <summary>
    /// Devuelve el índice de la línea que corresponde a la posición indicada:
    /// la última línea cuyo tiempo ya llegó. Devuelve -1 si la canción todavía
    /// no llega a la primera línea.
    /// </summary>
    /// <remarks>
    /// Usa búsqueda binaria: en vez de revisar las líneas una por una, parte la
    /// lista por la mitad en cada paso. Con 60 líneas son unas 6 comparaciones.
    /// </remarks>
    public int IndiceLineaEn(TimeSpan posicion)
    {
        int bajo = 0;
        int alto = Lineas.Count - 1;
        int resultado = -1;

        while (bajo <= alto)
        {
            int medio = bajo + (alto - bajo) / 2;

            if (Lineas[medio].Tiempo <= posicion)
            {
                // Esta línea ya empezó: es candidata, pero puede haber una posterior
                resultado = medio;
                bajo = medio + 1;
            }
            else
            {
                alto = medio - 1;
            }
        }

        return resultado;
    }
}
