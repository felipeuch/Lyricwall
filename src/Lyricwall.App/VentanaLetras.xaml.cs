using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Lyricwall.App.Nativo;
using Lyricwall.Core.Ajustes;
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

    // Ancho máximo de la ventana y separación con la barra de tareas (posición por defecto)
    private const double AnchoMaximo = 1000;
    private const double MargenInferior = 24;

    // Con la canción en pausa, la opacidad se multiplica por este factor
    private const double FactorPausa = 0.45;

    // Tamaño de las líneas anterior/siguiente y del aviso, respecto de la línea actual
    private const double FactorLineasSecundarias = 0.62;
    private const double FactorNota = 0.44;
    private const double TamanoNotaMinimo = 11;

    private const string NotaMover = "Arrastra para mover · clic derecho para cancelar";

    // Fondo y borde del modo "mover". Freeze() los vuelve inmutables, lo que en WPF es más eficiente.
    private static readonly Brush FondoMover = Congelar(new SolidColorBrush(Color.FromArgb(0x73, 0, 0, 0)));
    private static readonly Brush BordeMover = Congelar(new SolidColorBrush(Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF)));

    private readonly ServicioLetras _servicioLetras = new();
    private readonly SincronizadorLetras _sincronizador;
    private readonly DispatcherTimer _temporizador;

    private Configuracion _configuracion;
    private MonitorMedios? _monitor;
    private IntPtr _hwnd;
    private bool _actualizando;
    private bool _moviendo;
    private VistaLetra _ultimaVista = VistaLetra.Vacia;

    public VentanaLetras(Configuracion configuracion)
    {
        InitializeComponent();

        _configuracion = configuracion;
        _sincronizador = new SincronizadorLetras(_servicioLetras);
        _sincronizador.LetraObtenida += RegistrarLetraObtenida;

        // DispatcherTimer ejecuta su evento en el hilo de la ventana,
        // así se pueden modificar los textos directamente
        _temporizador = new DispatcherTimer { Interval = Intervalo };
        _temporizador.Tick += AlTemporizador;

        Width = Math.Min(AnchoMaximo, SystemParameters.WorkArea.Width * 0.8);

        SizeChanged += (_, _) => Posicionar();
        IsVisibleChanged += (_, _) => ActualizarTemporizador();
        MouseLeftButtonDown += AlPresionarMouse;
        MouseRightButtonUp += (_, _) => TerminarModoMover(guardar: false);
        Closed += AlCerrar;

        AplicarConfiguracion(configuracion);
    }

    /// <summary>Se dispara cuando el usuario termina de arrastrar la ventana a otra posición.</summary>
    public event Action? PosicionCambiada;

    /// <summary>Si en este momento tiene sentido "probar otra versión de la letra".</summary>
    public bool PuedeProbarOtraVersion => _sincronizador.PuedeProbarOtraVersion;

    /// <summary>
    /// Conecta con los controles de medios de Windows y empieza a actualizar la letra.
    /// </summary>
    public async Task IniciarAsync()
    {
        try
        {
            _monitor = await MonitorMedios.CrearAsync();
            ActualizarTemporizador();
        }
        catch (Exception ex)
        {
            Registro.Escribir($"No se pudo acceder a los controles de medios de Windows: {ex.Message}");
        }
    }

    /// <summary>
    /// Aplica opacidad, tamaño de letra, desfase y posición. Se llama al iniciar
    /// y cada vez que se mueve un control en la ventana de configuración.
    /// </summary>
    public void AplicarConfiguracion(Configuracion configuracion)
    {
        _configuracion = configuracion;

        double tamano = configuracion.TamanoFuente;
        TextoActual.FontSize = tamano;
        TextoAnterior.FontSize = tamano * FactorLineasSecundarias;
        TextoSiguiente.FontSize = tamano * FactorLineasSecundarias;
        TextoNota.FontSize = Math.Max(TamanoNotaMinimo, tamano * FactorNota);

        _sincronizador.Desfase = TimeSpan.FromMilliseconds(configuracion.DesfaseMs);

        Mostrar(_ultimaVista);
        Posicionar();
    }

    public void ProbarOtraVersion() => _sincronizador.ProbarOtraVersion();

    /// <summary>
    /// Modo "mover": la ventana deja de ser transparente al mouse y muestra un marco
    /// para arrastrarla. Termina al soltar el mouse (guarda) o con clic derecho (cancela).
    /// </summary>
    public void IniciarModoMover()
    {
        if (_moviendo || _hwnd == IntPtr.Zero)
        {
            return;
        }

        _moviendo = true;
        EstilosVentana.EstablecerClickThrough(_hwnd, activo: false);
        Marco.Background = FondoMover;
        Marco.BorderBrush = BordeMover;
        Mostrar(_ultimaVista);
    }

    /// <summary>
    /// Se ejecuta cuando Windows ya creó la ventana (tiene su "handle", HWND).
    /// Es el primer momento en que se pueden cambiar sus estilos nativos.
    /// </summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _hwnd = new WindowInteropHelper(this).Handle;
        EstilosVentana.ConfigurarVentanaFlotante(_hwnd);
    }

    // Con la ventana oculta no hace falta consultar a Windows: así no gasta CPU
    private void ActualizarTemporizador()
    {
        if (IsVisible && _monitor is not null)
        {
            _temporizador.Start();
        }
        else
        {
            _temporizador.Stop();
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
                Registro.Escribir($"Aviso: {ex.Message}");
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
        _ultimaVista = vista;

        // En el modo mover siempre se muestra algo, aunque no haya música, para poder arrastrarlo
        if (_moviendo)
        {
            vista = vista.HayCancion
                ? vista with { Nota = NotaMover }
                : new VistaLetra(true, "", "Lyricwall", "", NotaMover, false);
        }

        // Hidden (y no Collapsed) mantiene el tamaño, así la ventana no salta
        Contenido.Visibility = vista.HayCancion ? Visibility.Visible : Visibility.Hidden;

        TextoAnterior.Text = vista.Anterior;
        TextoActual.Text = vista.Actual;
        TextoSiguiente.Text = vista.Siguiente;

        TextoNota.Text = vista.Nota;
        TextoNota.Visibility = string.IsNullOrEmpty(vista.Nota) ? Visibility.Collapsed : Visibility.Visible;

        double opacidad = _configuracion.Opacidad;
        if (vista.EnPausa && !_moviendo)
        {
            opacidad *= FactorPausa;
        }

        Contenido.Opacity = opacidad;
    }

    /// <summary>
    /// Coloca la ventana según la configuración: su centro horizontal y su borde
    /// inferior. Si no hay posición guardada (o quedó fuera de la pantalla, por ejemplo
    /// al desconectar un monitor), usa abajo al centro, encima de la barra de tareas.
    /// Se recalcula cuando cambia el alto, así el texto crece hacia arriba.
    /// </summary>
    private void Posicionar()
    {
        // Mientras se arrastra, la posición la controla el usuario
        if (_moviendo)
        {
            return;
        }

        var area = SystemParameters.WorkArea;
        double centroX = area.Left + area.Width / 2;
        double baseY = area.Bottom - MargenInferior;

        if (_configuracion.CentroX is { } x && _configuracion.BaseY is { } y && EstaEnPantalla(x, y))
        {
            centroX = x;
            baseY = y;
        }

        Left = centroX - Width / 2;
        Top = baseY - ActualHeight;
    }

    // Revisa que el punto esté dentro del escritorio, considerando todos los monitores
    private static bool EstaEnPantalla(double x, double y) =>
        x >= SystemParameters.VirtualScreenLeft
        && x <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
        && y >= SystemParameters.VirtualScreenTop + 40
        && y <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;

    private void AlPresionarMouse(object sender, MouseButtonEventArgs e)
    {
        if (!_moviendo || e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        // DragMove mueve la ventana mientras el botón esté presionado y vuelve al soltarlo
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // Se soltó el botón antes de empezar a arrastrar
            return;
        }

        TerminarModoMover(guardar: true);
    }

    private void TerminarModoMover(bool guardar)
    {
        if (!_moviendo)
        {
            return;
        }

        _moviendo = false;
        EstilosVentana.EstablecerClickThrough(_hwnd, activo: true);
        Marco.Background = null;
        Marco.BorderBrush = null;

        if (guardar)
        {
            _configuracion.CentroX = Left + Width / 2;
            _configuracion.BaseY = Top + ActualHeight;
            PosicionCambiada?.Invoke();
        }

        Mostrar(_ultimaVista);
        Posicionar();
    }

    private static void RegistrarLetraObtenida(CancionActual cancion, ResultadoLetra resultado)
    {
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

        var registro = resultado.Registro is { } r
            ? $" | LRCLIB #{r.Id}, {r.AlbumName}, diferencia de duración {r.Duration - cancion.Duracion.TotalSeconds:+0;-0;0} s"
            : "";

        Registro.Escribir($"{cancion.Titulo} — {cancion.Artista}: {detalle}{registro}");
    }

    private static Brush Congelar(Brush pincel)
    {
        pincel.Freeze();
        return pincel;
    }

    private void AlCerrar(object? sender, EventArgs e)
    {
        _temporizador.Stop();
        _servicioLetras.Dispose();
    }
}
