using System.Globalization;
using System.Text.RegularExpressions;

namespace Lyricwall.Core.Letras;

/// <summary>
/// Interpreta letras en formato LRC.
/// </summary>
/// <remarks>
/// Ejemplo de LRC:
/// <code>
/// [ar:Coldplay]
/// [00:12.34]Primera línea
/// [00:15.80]Segunda línea
/// [00:20.00][01:10.00]Línea que se repite (coro)
/// </code>
/// Cada línea empieza con una o más marcas [mm:ss.xx] que indican cuándo se canta.
/// Las etiquetas como [ar:...] son metadatos y se ignoran, salvo [offset:...],
/// que corrige todos los tiempos en milisegundos.
/// </remarks>
public static class ParserLrc
{
    // [mm:ss], [mm:ss.x], [mm:ss.xx] o [mm:ss.xxx]; algunos archivos usan ":" en vez de "."
    private static readonly Regex PatronTiempo = new(
        @"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]",
        RegexOptions.Compiled);

    private static readonly Regex PatronOffset = new(
        @"^\[offset:\s*([+-]?\d+)\s*\]$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Marcas por palabra del "LRC mejorado", como <00:12.34>: se quitan del texto
    private static readonly Regex PatronMarcaPalabra = new(
        @"<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>",
        RegexOptions.Compiled);

    /// <summary>
    /// Convierte un texto LRC en una lista de líneas ordenadas por tiempo.
    /// Si el texto no tiene ninguna marca de tiempo, devuelve una lista vacía.
    /// </summary>
    public static IReadOnlyList<LineaLetra> Interpretar(string lrc)
    {
        var lineas = new List<LineaLetra>();
        var offset = TimeSpan.Zero;

        foreach (var lineaCruda in lrc.Split('\n'))
        {
            var linea = lineaCruda.Trim();

            var coincidenciaOffset = PatronOffset.Match(linea);
            if (coincidenciaOffset.Success)
            {
                offset = TimeSpan.FromMilliseconds(
                    int.Parse(coincidenciaOffset.Groups[1].Value, CultureInfo.InvariantCulture));
                continue;
            }

            // Leer todas las marcas de tiempo seguidas al inicio de la línea
            var tiempos = new List<TimeSpan>();
            int posicion = 0;
            while (true)
            {
                var coincidencia = PatronTiempo.Match(linea, posicion);
                if (!coincidencia.Success || coincidencia.Index != posicion)
                {
                    break;
                }

                tiempos.Add(ConvertirTiempo(coincidencia));
                posicion += coincidencia.Length;
            }

            // Sin marcas de tiempo: es un metadato ([ar:...], [ti:...]) o una línea vacía
            if (tiempos.Count == 0)
            {
                continue;
            }

            var texto = PatronMarcaPalabra.Replace(linea[posicion..], string.Empty).Trim();

            foreach (var tiempo in tiempos)
            {
                lineas.Add(new LineaLetra(tiempo, texto));
            }
        }

        // En LRC, un offset positivo adelanta la letra: se resta a cada tiempo
        return lineas
            .Select(l => l with { Tiempo = Maximo(TimeSpan.Zero, l.Tiempo - offset) })
            .OrderBy(l => l.Tiempo)
            .ToList();
    }

    private static TimeSpan ConvertirTiempo(Match coincidencia)
    {
        int minutos = int.Parse(coincidencia.Groups[1].Value, CultureInfo.InvariantCulture);
        int segundos = int.Parse(coincidencia.Groups[2].Value, CultureInfo.InvariantCulture);

        // La fracción puede tener 1, 2 o 3 dígitos: "5" = 500 ms, "50" = 500 ms, "500" = 500 ms
        int milisegundos = 0;
        var fraccion = coincidencia.Groups[3].Value;
        if (fraccion.Length > 0)
        {
            milisegundos = int.Parse(fraccion.PadRight(3, '0'), CultureInfo.InvariantCulture);
        }

        return new TimeSpan(0, 0, minutos, segundos, milisegundos);
    }

    private static TimeSpan Maximo(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
