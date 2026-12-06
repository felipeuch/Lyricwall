using System.Collections.Concurrent;
using System.Text.Json;
using Lyricwall.Core.Media;

namespace Lyricwall.Core.Letras;

/// <summary>
/// Punto de entrada para obtener la letra de una canción.
/// Primero revisa la caché local; si no está, la busca en LRCLIB y la guarda.
/// </summary>
public sealed class ServicioLetras : IDisposable
{
    private readonly ClienteLrclib _cliente;
    private readonly CacheLetras _cache;

    // Canciones que LRCLIB no tiene, para no consultarlas de nuevo en esta sesión.
    // No se guardan en disco porque LRCLIB puede agregarlas más adelante.
    // Es "Concurrent" porque varias búsquedas pueden estar en curso a la vez
    // (por ejemplo, si se cambia de canción rápido).
    private readonly ConcurrentDictionary<string, bool> _noEncontradas = new();

    public ServicioLetras(ClienteLrclib? cliente = null, CacheLetras? cache = null)
    {
        _cliente = cliente ?? new ClienteLrclib();
        _cache = cache ?? new CacheLetras();
    }

    /// <summary>Carpeta de la caché de letras.</summary>
    public string CarpetaCache => _cache.Carpeta;

    /// <summary>
    /// Obtiene la letra de la canción. No lanza excepciones por problemas de red:
    /// en ese caso devuelve un resultado con estado Error.
    /// Sí lanza OperationCanceledException si se cancela la búsqueda.
    /// </summary>
    public async Task<ResultadoLetra> ObtenerAsync(CancionActual cancion, CancellationToken cancelacion)
    {
        if (string.IsNullOrWhiteSpace(cancion.Titulo) || string.IsNullOrWhiteSpace(cancion.Artista))
        {
            return ResultadoLetra.NoEncontrada();
        }

        if (_noEncontradas.ContainsKey(cancion.Clave))
        {
            return ResultadoLetra.NoEncontrada();
        }

        var registro = await _cache.LeerAsync(cancion, cancelacion);
        if (registro is not null)
        {
            return Convertir(registro, desdeCache: true);
        }

        try
        {
            registro = await _cliente.BuscarAsync(cancion, cancelacion);
        }
        catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
        {
            // Cancelación pedida por quien llamó (por ejemplo, cambió la canción): se propaga
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Sin internet, LRCLIB no responde (TaskCanceledException = tiempo de espera agotado)
            // o respuesta inválida. No se marca como "no encontrada" para reintentar más tarde.
            return ResultadoLetra.ConError(ex.Message);
        }

        if (registro is null)
        {
            _noEncontradas.TryAdd(cancion.Clave, true);
            return ResultadoLetra.NoEncontrada();
        }

        try
        {
            await _cache.GuardarAsync(cancion, registro, cancelacion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Si no se puede escribir la caché, la letra igual se muestra
        }

        return Convertir(registro, desdeCache: false);
    }

    private static ResultadoLetra Convertir(RegistroLrclib registro, bool desdeCache)
    {
        if (registro.Instrumental)
        {
            return new ResultadoLetra(EstadoLetra.Instrumental, DesdeCache: desdeCache, Registro: registro);
        }

        var lineas = string.IsNullOrWhiteSpace(registro.SyncedLyrics)
            ? []
            : ParserLrc.Interpretar(registro.SyncedLyrics);
        var textoPlano = registro.PlainLyrics ?? string.Empty;

        if (lineas.Count == 0 && string.IsNullOrWhiteSpace(textoPlano))
        {
            return ResultadoLetra.NoEncontrada();
        }

        return new ResultadoLetra(EstadoLetra.Encontrada, new Letra(lineas, textoPlano), desdeCache, Registro: registro);
    }

    public void Dispose() => _cliente.Dispose();
}
