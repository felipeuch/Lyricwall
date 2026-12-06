using Lyricwall.Core.Media;

namespace Lyricwall.Core.Letras;

/// <summary>
/// Une la detección de la canción con su letra: cuando cambia la canción
/// busca la letra, y en cada actualización calcula qué líneas mostrar.
/// </summary>
/// <remarks>
/// Está pensado para llamarse siempre desde el mismo hilo (en la app, el de la
/// ventana), varias veces por segundo. La búsqueda de la letra corre en segundo
/// plano y en cada llamada solo se revisa si ya terminó, sin esperarla.
/// </remarks>
public sealed class SincronizadorLetras
{
    private const string NotaMusical = "♪";

    private readonly ServicioLetras _servicio;

    private string? _claveCancion;
    private CancellationTokenSource? _cancelacionBusqueda;
    private Task<ResultadoLetra>? _busqueda;
    private ResultadoLetra? _resultado;

    public SincronizadorLetras(ServicioLetras servicio)
    {
        _servicio = servicio;
    }

    /// <summary>
    /// Se dispara cuando termina la búsqueda de la letra de una canción.
    /// Útil para registrar qué se encontró.
    /// </summary>
    public event Action<CancionActual, ResultadoLetra>? LetraObtenida;

    /// <summary>
    /// Recibe el estado actual de la reproducción y devuelve qué mostrar.
    /// </summary>
    public VistaLetra Actualizar(InstantaneaReproduccion? instantanea)
    {
        if (instantanea is null)
        {
            Reiniciar();
            return VistaLetra.Vacia;
        }

        var cancion = instantanea.Cancion;

        // Cambió la canción: se descarta la letra anterior y se busca la nueva
        if (cancion.Clave != _claveCancion)
        {
            Reiniciar();
            _claveCancion = cancion.Clave;
            _cancelacionBusqueda = new CancellationTokenSource();
            _busqueda = _servicio.ObtenerAsync(cancion, _cancelacionBusqueda.Token);
        }

        // ¿Terminó la búsqueda? Se revisa sin esperar
        if (_busqueda is { IsCompleted: true })
        {
            _resultado = LeerResultado(_busqueda);
            _busqueda = null;

            if (_resultado is not null)
            {
                LetraObtenida?.Invoke(cancion, _resultado);
            }
        }

        bool enPausa = instantanea.Estado != EstadoReproduccion.Reproduciendo;
        return CrearVista(cancion, instantanea.Posicion, enPausa);
    }

    private VistaLetra CrearVista(CancionActual cancion, TimeSpan posicion, bool enPausa)
    {
        var encabezado = Encabezado(cancion);

        if (_resultado is null)
        {
            return new VistaLetra(true, "", encabezado, "", "Buscando letra…", enPausa);
        }

        switch (_resultado.Estado)
        {
            case EstadoLetra.Encontrada when _resultado.Letra is { EsSincronizada: true } letra:
                return CrearVistaSincronizada(letra, encabezado, posicion, enPausa);

            case EstadoLetra.Encontrada:
                return new VistaLetra(true, "", encabezado, "", "Letra sin sincronizar", enPausa);

            case EstadoLetra.Instrumental:
                return new VistaLetra(true, "", encabezado, "", "Instrumental", enPausa);

            case EstadoLetra.Error:
                return new VistaLetra(true, "", encabezado, "", "Sin conexión con LRCLIB", enPausa);

            default:
                return new VistaLetra(true, "", encabezado, "", "Sin letra disponible", enPausa);
        }
    }

    private static VistaLetra CrearVistaSincronizada(
        Letra letra, string encabezado, TimeSpan posicion, bool enPausa)
    {
        var lineas = letra.Lineas;
        int indice = letra.IndiceLineaEn(posicion);

        // Texto de la línea k, o vacío si está fuera de la letra.
        // Las líneas vacías del LRC son pausas instrumentales: se muestra una nota musical.
        string Texto(int k)
        {
            if (k < 0 || k >= lineas.Count)
            {
                return "";
            }

            return lineas[k].Texto.Length > 0 ? lineas[k].Texto : NotaMusical;
        }

        // Antes de la primera línea (la intro): se muestra qué canción es
        // y, debajo, la primera línea que se va a cantar
        if (indice < 0)
        {
            return new VistaLetra(true, "", encabezado, Texto(0), "", enPausa);
        }

        return new VistaLetra(true, Texto(indice - 1), Texto(indice), Texto(indice + 1), "", enPausa);
    }

    private static string Encabezado(CancionActual cancion)
    {
        if (string.IsNullOrWhiteSpace(cancion.Artista))
        {
            return cancion.Titulo;
        }

        return string.IsNullOrWhiteSpace(cancion.Titulo)
            ? cancion.Artista
            : $"{cancion.Titulo} — {cancion.Artista}";
    }

    private static ResultadoLetra? LeerResultado(Task<ResultadoLetra> busqueda)
    {
        if (busqueda.IsCanceled)
        {
            return null;
        }

        if (busqueda.IsFaulted)
        {
            var mensaje = busqueda.Exception?.GetBaseException().Message ?? "Error desconocido";
            return ResultadoLetra.ConError(mensaje);
        }

        return busqueda.Result;
    }

    private void Reiniciar()
    {
        // Se cancela la búsqueda anterior si seguía en curso. No se libera (Dispose)
        // el CancellationTokenSource porque la búsqueda cancelada podría seguir
        // usándolo unos instantes; al no tener temporizadores, no hace falta liberarlo.
        _cancelacionBusqueda?.Cancel();
        _cancelacionBusqueda = null;
        _busqueda = null;
        _resultado = null;
        _claveCancion = null;
    }
}
