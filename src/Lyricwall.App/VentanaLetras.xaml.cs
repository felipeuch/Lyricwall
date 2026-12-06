using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Lyricwall.App.Nativo;
using Lyricwall.Core.Letras;
using Lyricwall.Core.Media;

namespace Lyricwall.App;

/// <summary>
/// Ventana que muestra la letra sincronizada. Varias veces por segundo consulta
/// qué está sonando, le pide al sincronizador qué mostrar y copia los textos.
/// </summary>
public partial class VentanaLetras : Window
{
    // Cada cuánto se actualiza la ventana
    private static readonly TimeSpan Intervalo = TimeSpan.FromMilliseconds(150);

    // Ancho máximo de la ventana y separación con la barra de tareas
    private const double AnchoMaximo = 1000;
    private const double MargenInferior = 24;

    // Opacidad del texto cuando la canción está en pausa
    private const double OpacidadEnPausa = 0.45;

    private readonly ServicioLetras _servicioLetras = new();
    private readonly SincronizadorLetras _sincronizador;
    private readonly DispatcherTimer _temporizador;

    private MonitorMedios? _monitor;
    private bool _actualizando;

    public VentanaLetras()
    {
        InitializeComponent();

        _sincronizador = new SincronizadorLetras(_servicioLetras);
        _sincronizador.LetraObtenida += RegistrarLetraObtenida;

        // DispatcherTimer ejecuta su evento en el hilo de la ventana,
        // así se pueden modificar los textos directamente
        _temporizador = new DispatcherTimer { Interval = Intervalo };
        _temporizador.Tick += AlTemporizador;

        Loaded += AlCargar;
        SizeChanged += (_, _) => Posicionar();
        Closed += AlCerrar;
    }

    /// <summary>
    /// Se ejecuta cuando Windows ya creó la ventana (tiene su "handle", HWND).
    /// Es el primer momento en que se pueden cambiar sus estilos nativos.
    /// </summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var hwnd = new WindowInteropHelper(this).Handle;
        EstilosVentana.HacerTransparenteAlMouse(hwnd);
    }

    private async void AlCargar(object sender, RoutedEventArgs e)
    {
        Width = Math.Min(AnchoMaximo, SystemParameters.WorkArea.Width * 0.8);
        Mostrar(VistaLetra.Vacia);
        Posicionar();

        try
        {
            _monitor = await MonitorMedios.CrearAsync();
            _temporizador.Start();
            Console.WriteLine("Esperando música...");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"No se pudo acceder a los controles de medios de Windows: {ex.Message}");
        }
    }

    // "async void" solo se usa en manejadores de eventos como este.
    // _actualizando evita que dos actualizaciones se crucen si una se demora.
    private async void AlTemporizador(object? sender, EventArgs e)
    {
        if (_actualizando || _monitor is null)
        {
            return;
        }

        _actualizando = true;
        try
        {
            InstantaneaReproduccion? instantanea;
            try
            {
                instantanea = await _monitor.ObtenerInstantaneaAsync();
            }
            catch (Exception ex)
            {
                // Por ejemplo, una sesión que se cierra justo al consultarla
                Console.WriteLine($"Aviso: {ex.Message}");
                return;
            }

            Mostrar(_sincronizador.Actualizar(instantanea));
        }
        finally
        {
            _actualizando = false;
        }
    }

    private void Mostrar(VistaLetra vista)
    {
        // Hidden (y no Collapsed) mantiene el tamaño, así la ventana no salta
        Contenido.Visibility = vista.HayCancion ? Visibility.Visible : Visibility.Hidden;

        TextoAnterior.Text = vista.Anterior;
        TextoActual.Text = vista.Actual;
        TextoSiguiente.Text = vista.Siguiente;

        TextoNota.Text = vista.Nota;
        TextoNota.Visibility = string.IsNullOrEmpty(vista.Nota) ? Visibility.Collapsed : Visibility.Visible;

        Contenido.Opacity = vista.EnPausa ? OpacidadEnPausa : 1.0;
    }

    /// <summary>
    /// Coloca la ventana abajo al centro, justo encima de la barra de tareas.
    /// WorkArea es el área de la pantalla principal sin la barra de tareas.
    /// Se recalcula cada vez que cambia el alto (líneas largas que ocupan dos renglones).
    /// </summary>
    private void Posicionar()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Bottom - ActualHeight - MargenInferior;
    }

    private static void RegistrarLetraObtenida(CancionActual cancion, ResultadoLetra resultado)
    {
        Console.WriteLine($"{cancion.Titulo} — {cancion.Artista}");

        var origen = resultado.DesdeCache ? "caché" : "LRCLIB";
        var detalle = resultado.Estado switch
        {
            EstadoLetra.Encontrada when resultado.Letra!.EsSincronizada =>
                $"letra sincronizada, {resultado.Letra.Lineas.Count} líneas ({origen})",
            EstadoLetra.Encontrada => $"letra sin sincronizar ({origen})",
            EstadoLetra.Instrumental => "instrumental",
            EstadoLetra.NoEncontrada => "sin letra en LRCLIB",
            _ => $"error: {resultado.MensajeError}",
        };
        Console.WriteLine($"  {detalle}");

        if (resultado.Registro is { } registro)
        {
            var diferencia = registro.Duration - cancion.Duracion.TotalSeconds;
            Console.WriteLine(
                $"  Registro LRCLIB #{registro.Id}: {registro.AlbumName}, " +
                $"diferencia de duración {diferencia:+0;-0;0} s");
        }

        Console.WriteLine();
    }

    private void AlCerrar(object? sender, EventArgs e)
    {
        _temporizador.Stop();
        _servicioLetras.Dispose();
    }
}
