using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lyricwall.Core.Media;

namespace Lyricwall.Core.Letras;

/// <summary>
/// Consulta letras en LRCLIB (https://lrclib.net), una base de datos pública
/// y gratuita de letras. No necesita clave de API.
/// </summary>
/// <remarks>
/// Estrategia de búsqueda, de más precisa a más flexible:
/// 1. /api/get con artista, título, álbum y duración (coincidencia exacta, ±2 s).
/// 2. Lo mismo con el título "limpio", sin "(feat. ...)" ni "Remastered".
/// 3. /api/search por título y artista, eligiendo el resultado de duración más parecida.
/// </remarks>
public sealed class ClienteLrclib : IFuenteLetras
{
    private const string UrlBase = "https://lrclib.net";

    // LRCLIB pide identificar la app con nombre, versión y un enlace o correo,
    // por ejemplo "Lyricwall/1.0.0 (+https://github.com/felipeuch/Lyricwall)".
    // La versión se toma del proyecto (Directory.Build.props).
    private const string UrlProyecto = "https://github.com/felipeuch/Lyricwall";

    private static readonly string AgenteUsuario =
        $"Lyricwall/{typeof(ClienteLrclib).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"} (+{UrlProyecto})";

    // En la búsqueda flexible aceptamos algo más de diferencia que los ±2 s de /api/get,
    // porque cada app de música puede informar una duración algo distinta
    private static readonly TimeSpan ToleranciaDuracion = TimeSpan.FromSeconds(5);

    // Para "probar otra versión" se aceptan diferencias mayores: el objetivo es
    // ofrecer alternativas, pero sin llegar a registros claramente erróneos
    // (en LRCLIB hay registros de 30 s o sin duración)
    private static readonly TimeSpan ToleranciaCandidatos = TimeSpan.FromSeconds(20);

    // LRCLIB recomienda dejar entre 200 y 500 ms entre consultas seguidas
    private static readonly TimeSpan PausaEntreConsultas = TimeSpan.FromMilliseconds(300);

    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    // "(feat. Haze)", "[ft. X]", "(with X)"
    private static readonly Regex PatronFeat = new(
        @"\s*[\(\[](?:feat\.?|ft\.?|featuring|with)\s[^\)\]]*[\)\]]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // "(Remastered 2011)", "- Remastered 2009", "- 2011 Remaster"
    private static readonly Regex PatronRemaster = new(
        @"\s*(?:[\(\[][^\)\]]*remaster[^\)\]]*[\)\]]|-\s[^-]*remaster[^-]*$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly HttpClient _http;

    public ClienteLrclib()
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(UrlBase),
            Timeout = TimeSpan.FromSeconds(10),
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(AgenteUsuario);
    }

    /// <summary>
    /// Busca la letra de la canción. Devuelve null si LRCLIB no la tiene.
    /// Lanza HttpRequestException si hay un problema de red o de LRCLIB.
    /// </summary>
    public async Task<RegistroLrclib?> BuscarAsync(CancionActual cancion, CancellationToken cancelacion)
    {
        var titulos = TitulosAProbar(cancion.Titulo);
        bool primeraConsulta = true;

        // 1 y 2: coincidencia exacta con cada versión del título
        foreach (var titulo in titulos)
        {
            await EsperarEntreConsultasAsync(primeraConsulta, cancelacion);
            primeraConsulta = false;

            var registro = await ObtenerExactoAsync(cancion, titulo, cancelacion);
            if (registro is not null)
            {
                return registro;
            }
        }

        // 3: búsqueda flexible
        foreach (var titulo in titulos)
        {
            await EsperarEntreConsultasAsync(primeraConsulta, cancelacion);

            var registro = await BuscarPorTextoAsync(cancion, titulo, cancelacion);
            if (registro is not null)
            {
                return registro;
            }
        }

        return null;
    }

    /// <summary>
    /// Devuelve las distintas versiones de la letra que tiene LRCLIB para la canción,
    /// de la más probable a la menos probable. Si varios registros tienen exactamente
    /// la misma letra, se deja solo uno, para que "probar otra versión" siempre cambie algo.
    /// </summary>
    public async Task<List<RegistroLrclib>> BuscarCandidatosAsync(
        CancionActual cancion, CancellationToken cancelacion)
    {
        var todos = new List<RegistroLrclib>();
        bool primeraConsulta = true;

        foreach (var titulo in TitulosAProbar(cancion.Titulo))
        {
            await EsperarEntreConsultasAsync(primeraConsulta, cancelacion);
            primeraConsulta = false;

            todos.AddRange(await BuscarListaAsync(cancion, titulo, cancelacion));
        }

        return OrdenarCandidatos(todos, cancion.Duracion);
    }

    /// <summary>
    /// Ordena los candidatos de más a menos probable y quita los repetidos:
    /// mismo id, o misma letra exacta subida varias veces.
    /// </summary>
    internal static List<RegistroLrclib> OrdenarCandidatos(IEnumerable<RegistroLrclib> todos, TimeSpan duracion) =>
        Ordenar(todos, duracion, ToleranciaCandidatos)
            .DistinctBy(r => r.Id)
            .DistinctBy(r => r.Instrumental ? "(instrumental)" : r.SyncedLyrics ?? r.PlainLyrics)
            .ToList();

    /// <summary>
    /// Quita del título lo que suele impedir encontrar la letra:
    /// artistas invitados y menciones a remasterizaciones.
    /// </summary>
    public static string LimpiarTitulo(string titulo)
    {
        var limpio = PatronFeat.Replace(titulo, string.Empty);
        limpio = PatronRemaster.Replace(limpio, string.Empty);
        return limpio.Trim();
    }

    private static List<string> TitulosAProbar(string titulo)
    {
        var titulos = new List<string> { titulo };
        var limpio = LimpiarTitulo(titulo);
        if (limpio.Length > 0 && !limpio.Equals(titulo, StringComparison.OrdinalIgnoreCase))
        {
            titulos.Add(limpio);
        }

        return titulos;
    }

    private async Task<RegistroLrclib?> ObtenerExactoAsync(
        CancionActual cancion, string titulo, CancellationToken cancelacion)
    {
        var parametros = new Dictionary<string, string>
        {
            ["artist_name"] = cancion.Artista,
            ["track_name"] = titulo,
        };

        if (!string.IsNullOrWhiteSpace(cancion.Album))
        {
            parametros["album_name"] = cancion.Album;
        }

        // LRCLIB acepta duraciones entre 1 y 3600 segundos
        int segundos = (int)Math.Round(cancion.Duracion.TotalSeconds);
        if (segundos is >= 1 and <= 3600)
        {
            parametros["duration"] = segundos.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        using var respuesta = await _http.GetAsync(ArmarUrl("/api/get", parametros), cancelacion);

        // 404 = LRCLIB no tiene la canción: no es un error, simplemente no hay letra
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<RegistroLrclib>(OpcionesJson, cancelacion);
    }

    private async Task<RegistroLrclib?> BuscarPorTextoAsync(
        CancionActual cancion, string titulo, CancellationToken cancelacion)
    {
        var resultados = await BuscarListaAsync(cancion, titulo, cancelacion);
        return Ordenar(resultados, cancion.Duracion, ToleranciaDuracion).FirstOrDefault();
    }

    private async Task<List<RegistroLrclib>> BuscarListaAsync(
        CancionActual cancion, string titulo, CancellationToken cancelacion)
    {
        var parametros = new Dictionary<string, string>
        {
            ["track_name"] = titulo,
            ["artist_name"] = cancion.Artista,
        };

        using var respuesta = await _http.GetAsync(ArmarUrl("/api/search", parametros), cancelacion);
        respuesta.EnsureSuccessStatusCode();

        var resultados = await respuesta.Content.ReadFromJsonAsync<List<RegistroLrclib>>(OpcionesJson, cancelacion);
        return resultados ?? [];
    }

    /// <summary>
    /// Filtra y ordena resultados de búsqueda: descarta los que no tienen letra o
    /// cuya duración se aleja más de la tolerancia, y deja primero los que tienen
    /// letra sincronizada y, entre ellos, los de duración más parecida.
    /// </summary>
    private static IEnumerable<RegistroLrclib> Ordenar(
        IEnumerable<RegistroLrclib> resultados, TimeSpan duracion, TimeSpan tolerancia)
    {
        bool hayDuracion = duracion > TimeSpan.Zero;

        return resultados
            .Where(r => r.Instrumental
                        || !string.IsNullOrWhiteSpace(r.SyncedLyrics)
                        || !string.IsNullOrWhiteSpace(r.PlainLyrics))
            .Where(r => !hayDuracion || DiferenciaDuracion(r, duracion) <= tolerancia)
            .OrderByDescending(r => !string.IsNullOrWhiteSpace(r.SyncedLyrics))
            .ThenBy(r => hayDuracion ? DiferenciaDuracion(r, duracion) : TimeSpan.Zero);
    }

    private static TimeSpan DiferenciaDuracion(RegistroLrclib registro, TimeSpan duracion) =>
        (TimeSpan.FromSeconds(registro.Duration) - duracion).Duration();

    private static string ArmarUrl(string ruta, Dictionary<string, string> parametros)
    {
        // EscapeDataString convierte espacios, tildes y símbolos a un formato válido en una URL
        var consulta = string.Join("&", parametros.Select(p =>
            $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
        return $"{ruta}?{consulta}";
    }

    private static Task EsperarEntreConsultasAsync(bool primeraConsulta, CancellationToken cancelacion) =>
        primeraConsulta ? Task.CompletedTask : Task.Delay(PausaEntreConsultas, cancelacion);

    public void Dispose() => _http.Dispose();
}
