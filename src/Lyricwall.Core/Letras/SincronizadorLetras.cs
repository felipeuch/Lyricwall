using Lyricwall.Core.Media;

namespace Lyricwall.Core.Letras;

/// <summary>
/// Une la detección de la canción con su letra: cuando cambia la canción
/// busca la letra, y en cada actualización calcula qué líneas mostrar.
/// </summary>
/// <remarks>
/// Está pensado para llamarse siempre desde el mismo hilo (en la app, el de la
/// ventana), varias veces por segundo. Las búsquedas de letras corren en segundo
/// plano y en cada llamada solo se revisa si ya terminaron, sin esperarlas.
/// </remarks>
public sealed class SincronizadorLetras
{
    private const string NotaMusical = "♪";

    // Si la duración de la letra difiere más que esto de la canción,
    // se avisa que podría ser otra versión (LRCLIB considera iguales ±2 s)
    private const double ToleranciaDudosaSegundos = 2.5;

    // Cuánto dura en pantalla un aviso temporal, como "No hay otras versiones"
    private static readonly TimeSpan DuracionNotaTemporal = TimeSpan.FromSeconds(4);

    private readonly ServicioLetras _servicio;

    private CancionActual? _cancion;
    private CancellationTokenSource? _cancelacion;
    private Task<ResultadoLetra>? _busqueda;
    private Task<ResultadoLetra?>? _busquedaOtraVersion;
    private ResultadoLetra? _resultado;

    private string _notaTemporal = "";
    private DateTimeOffset _notaTemporalHasta;

    public SincronizadorLetras(ServicioLetras servicio)
    {
        _servicio = servicio;
    }

    /// <summary>
    /// Se dispara cuando se obtiene la letra de una canción (al cambiar de canción
    /// o al elegir otra versión). Útil para registrar qué se encontró.
    /// </summary>
    public event Action<CancionActual, ResultadoLetra>? LetraObtenida;

    /// <summary>
    /// Corrección de sincronización. Positivo: la letra aparece antes.
    /// </summary>
    public TimeSpan Desfase { get; set; }

    /// <summary>
    /// Si se avisa "Puede ser otra versión de la canción" cuando la duración de la letra
    /// no coincide con la de la canción. Desactivado por defecto: las apps suelen informar
    /// duraciones algo distintas a las de LRCLIB aunque la letra calce bien.
    /// </summary>
    public bool AvisarVersionDudosa { get; set; }

    /// <summary>
    /// true si hay una canción con su búsqueda terminada, y por lo tanto
    /// se puede pedir otra versión de la letra.
    /// </summary>
    public bool PuedeProbarOtraVersion =>
        _cancion is not null && _resultado is not null && _busqueda is null && _busquedaOtraVersion is null;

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
        if (cancion.Clave != _cancion?.Clave)
        {
            Reiniciar();
            _cancion = cancion;
            _cancelacion = new CancellationTokenSource();
            _busqueda = _servicio.ObtenerAsync(cancion, _cancelacion.Token);
        }

        RevisarBusquedas(cancion);

        bool enPausa = instantanea.Estado != EstadoReproduccion.Reproduciendo;
        var vista = CrearVista(cancion, instantanea.Posicion + Desfase, enPausa);

        // Avisos que tienen prioridad sobre el de la vista
        if (_busquedaOtraVersion is not null)
        {
            vista = vista with { Nota = "Buscando otra versión…" };
        }
        else if (DateTimeOffset.UtcNow < _notaTemporalHasta)
        {
            vista = vista with { Nota = _notaTemporal };
        }

        return vista;
    }

    /// <summary>
    /// Pide la siguiente versión de la letra. El resultado aparece en las
    /// próximas llamadas a <see cref="Actualizar"/>.
    /// </summary>
    public void ProbarOtraVersion()
    {
        if (!PuedeProbarOtraVersion)
        {
            return;
        }

        _cancelacion ??= new CancellationTokenSource();
        _busquedaOtraVersion = _servicio.ObtenerOtraVersionAsync(
            _cancion!, _resultado!.Registro?.Id, _cancelacion.Token);
    }

    private void RevisarBusquedas(CancionActual cancion)
    {
        if (_busqueda is { IsCompleted: true } busqueda)
        {
            _resultado = LeerResultado(busqueda, () => busqueda.Result);
            _busqueda = null;

            if (_resultado is not null)
            {
                LetraObtenida?.Invoke(cancion, _resultado);
            }
        }

        if (_busquedaOtraVersion is { IsCompleted: true } busquedaOtra)
        {
            var nueva = LeerResultado(busquedaOtra, () => busquedaOtra.Result);
            _busquedaOtraVersion = null;

            switch (nueva?.Estado)
            {
                case EstadoLetra.Encontrada or EstadoLetra.Instrumental:
                    _resultado = nueva;
                    LetraObtenida?.Invoke(cancion, nueva);
                    MostrarNotaTemporal("Versión cambiada");
                    break;

                case EstadoLetra.Error:
                    // Se mantiene la letra que había
                    MostrarNotaTemporal("Sin conexión con LRCLIB");
                    break;

                default:
                    MostrarNotaTemporal("No hay otras versiones de esta letra");
                    break;
            }
        }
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
                var vista = CrearVistaSincronizada(letra, encabezado, posicion, enPausa);
                return AvisarVersionDudosa && EsDudosa(_resultado.Registro, cancion)
                    ? vista with { Nota = "Puede ser otra versión de la canción" }
                    : vista;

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

    /// <summary>
    /// La letra es "dudosa" si su duración en LRCLIB se aleja de la de la canción:
    /// probablemente corresponde a otra versión (remix, edición de radio, etc.).
    /// </summary>
    private static bool EsDudosa(RegistroLrclib? registro, CancionActual cancion)
    {
        if (registro is null || registro.Duration <= 0 || cancion.Duracion <= TimeSpan.Zero)
        {
            return false;
        }

        return Math.Abs(registro.Duration - cancion.Duracion.TotalSeconds) > ToleranciaDudosaSegundos;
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

    private void MostrarNotaTemporal(string nota)
    {
        _notaTemporal = nota;
        _notaTemporalHasta = DateTimeOffset.UtcNow + DuracionNotaTemporal;
    }

    /// <summary>
    /// Lee el resultado de una búsqueda terminada. Si se canceló devuelve null;
    /// si falló de forma inesperada lo convierte en un resultado de error.
    /// </summary>
    private static ResultadoLetra? LeerResultado(Task busqueda, Func<ResultadoLetra?> obtenerResultado)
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

        return obtenerResultado();
    }

    private void Reiniciar()
    {
        // Se cancelan las búsquedas en curso. No se libera (Dispose) el
        // CancellationTokenSource porque una búsqueda cancelada podría seguir
        // usándolo unos instantes; al no tener temporizadores, no hace falta liberarlo.
        _cancelacion?.Cancel();
        _cancelacion = null;
        _busqueda = null;
        _busquedaOtraVersion = null;
        _resultado = null;
        _cancion = null;
        _notaTemporalHasta = default;
    }
}
