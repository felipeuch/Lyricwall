using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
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

    // Ancho por defecto (máximo) y separación con la barra de tareas (posición por defecto)
    private const double AnchoPorDefecto = 1000;
    private const double MargenInferior = 24;

    // Con la canción en pausa, la opacidad se multiplica por este factor
    private const double FactorPausa = 0.45;

    // Tamaño y opacidad de las líneas anterior/siguiente, respecto de la línea actual
    private const double FactorLineasSecundarias = 0.62;
    private const double OpacidadSecundaria = 0.55;
    private const double FactorNota = 0.44;
    private const double TamanoNotaMinimo = 11;

    // Para calcular el alto fijo de la ventana: alto de un renglón respecto del tamaño
    // de letra, y cuántos renglones se reservan para cada línea (las frases largas
    // ocupan dos o tres). Si una letra no cabe, se recorta por arriba.
    private const double AltoRenglon = 1.4;
    private const int RenglonesActual = 3;
    private const int RenglonesSecundarias = 2;

    // Cuánto cambia el tamaño con cada paso de la rueda del mouse (Ctrl + rueda)
    private const double PasoTamano = 2;

    // Duración de las animaciones de cambio de línea
    private static readonly Duration DuracionAvance = new(TimeSpan.FromMilliseconds(420));
    private static readonly Duration DuracionAparicion = new(TimeSpan.FromMilliseconds(250));

    // Curva de la animación: empieza rápido y frena suave al final, como en Spotify
    private static readonly IEasingFunction Suavizado = Congelar(new CubicEase { EasingMode = EasingMode.EaseOut });

    // Tras salir el mouse de la letra, cuánto esperar antes de ocultar las asas
    private static readonly TimeSpan EsperaOcultarControles = TimeSpan.FromSeconds(1.2);

    private const string NotaMover = "Arrastra para mover · clic derecho para cancelar";

    // Fondo y bordes. Freeze() los vuelve inmutables, lo que en WPF es más eficiente.
    private static readonly Brush FondoMover = Congelar(new SolidColorBrush(Color.FromArgb(0x73, 0, 0, 0)));
    private static readonly Brush BordeMover = Congelar(new SolidColorBrush(Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF)));
    private static readonly Brush BordeHover = Congelar(new SolidColorBrush(Color.FromArgb(0x59, 0xFF, 0xFF, 0xFF)));

    private readonly ServicioLetras _servicioLetras = new();
    private readonly SincronizadorLetras _sincronizador;
    private readonly DispatcherTimer _temporizador;
    private readonly DispatcherTimer _temporizadorControles;

    private Configuracion _configuracion;
    private MonitorMedios? _monitor;
    private bool _actualizando;
    private bool _moviendo;
    private bool _arrastrando;
    private VistaLetra _ultimaVista = VistaLetra.Vacia;

    // Estado del estiramiento con las asas laterales
    private bool _redimensionando;
    private bool _asaDerecha;
    private double _xInicial;
    private double _anchoInicial;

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

        _temporizadorControles = new DispatcherTimer { Interval = EsperaOcultarControles };
        _temporizadorControles.Tick += (_, _) => OcultarControlesSiCorresponde();

        TextoAnterior.Opacity = OpacidadSecundaria;
        TextoSiguiente.Opacity = OpacidadSecundaria;

        // Las líneas anterior, siguiente y la que sale tienen el mismo tamaño de letra
        // que la actual y se achican con una transformación. Así se cortan en renglones
        // exactamente igual que cuando son la línea actual, y la animación no "salta"
        // con las frases largas que ocupan dos renglones.
        var escalaSecundaria = Congelar(new ScaleTransform(FactorLineasSecundarias, FactorLineasSecundarias));
        TextoAnterior.LayoutTransform = escalaSecundaria;
        TextoSiguiente.LayoutTransform = escalaSecundaria;
        TextoSaliente.LayoutTransform = escalaSecundaria;

        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
            {
                AjustarAnchoLineas();
            }

            Posicionar();
        };
        IsVisibleChanged += (_, _) => ActualizarTemporizador();
        MouseLeftButtonDown += AlPresionarMouse;
        MouseRightButtonUp += (_, _) => TerminarModoMover(guardar: false);
        MouseWheel += AlGirarRueda;
        MouseEnter += (_, _) => MostrarControles();
        MouseLeave += (_, _) => _temporizadorControles.Start();
        Closed += AlCerrar;

        AplicarConfiguracion(configuracion);
    }

    /// <summary>
    /// Se dispara cuando el usuario cambia algo directamente sobre la letra
    /// (posición, tamaño o ancho), para que la app lo guarde.
    /// </summary>
    public event Action? ConfiguracionCambiada;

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
    /// Aplica opacidad, tamaño, ancho y posición. Se llama al iniciar
    /// y cada vez que cambia algo en la ventana de configuración.
    /// </summary>
    public void AplicarConfiguracion(Configuracion configuracion)
    {
        _configuracion = configuracion;

        // Todas las líneas con el mismo tamaño: las secundarias se ven más chicas
        // por su LayoutTransform (ver el constructor)
        double tamano = configuracion.TamanoFuente;
        TextoActual.FontSize = tamano;
        TextoAnterior.FontSize = tamano;
        TextoSiguiente.FontSize = tamano;
        TextoSaliente.FontSize = tamano;
        TextoNota.FontSize = Math.Max(TamanoNotaMinimo, tamano * FactorNota);

        if (!_redimensionando)
        {
            Width = CalcularAncho();
        }

        Height = CalcularAlto();
        AjustarAnchoLineas();

        _sincronizador.AvisarVersionDudosa = configuracion.AvisoVersionDudosa;

        Mostrar(_ultimaVista);
        Posicionar();
    }

    public void ProbarOtraVersion() => _sincronizador.ProbarOtraVersion();

    /// <summary>
    /// Modo "mover" del menú: muestra un marco oscuro que se puede arrastrar aunque
    /// no haya letra visible. Termina al soltar el mouse (guarda) o con clic derecho (cancela).
    /// Con letra visible no hace falta: basta con arrastrar el texto.
    /// </summary>
    public void IniciarModoMover()
    {
        if (_moviendo)
        {
            return;
        }

        _moviendo = true;
        OcultarControles();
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

        var hwnd = new WindowInteropHelper(this).Handle;
        EstilosVentana.ConfigurarVentanaFlotante(hwnd);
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

            // Cada app tiene su propio desfase (Apple Music, por ejemplo, informa la posición más tarde)
            if (instantanea is not null)
            {
                var app = AppsMusica.Detectar(instantanea.Cancion.App);
                _sincronizador.Desfase = TimeSpan.FromMilliseconds(_configuracion.DesfasePara(app));
            }

            Mostrar(_sincronizador.Actualizar(instantanea));
        }
        finally
        {
            _actualizando = false;
        }
    }

    // --- Textos y animaciones ---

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

        // Lo que se mostraba antes, para decidir qué animación usar
        var anteriorAntes = TextoAnterior.Text;
        var actualAntes = TextoActual.Text;
        var siguienteAntes = TextoSiguiente.Text;
        var medidasAntes = MedirLineas();

        // Hidden (y no Collapsed) mantiene el tamaño, así nada salta
        Lineas.Visibility = vista.HayCancion ? Visibility.Visible : Visibility.Hidden;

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

        Lineas.Opacity = opacidad;

        if (!_configuracion.Animaciones || !vista.HayCancion || vista.Actual == actualAntes)
        {
            return;
        }

        // Si la letra avanzó exactamente una línea (la actual pasó arriba y la
        // siguiente pasó al centro), se desliza como en Spotify. Cualquier otro
        // cambio (otra canción, adelantar, retroceder) aparece con un fundido suave.
        bool avanzoUnaLinea = actualAntes.Length > 0
                              && vista.Anterior == actualAntes
                              && vista.Actual == siguienteAntes;

        if (avanzoUnaLinea)
        {
            AnimarAvance(medidasAntes, anteriorAntes);
        }
        else
        {
            AnimarAparicion();
        }
    }

    /// <summary>
    /// Alto que ocupa cada fila (con sus márgenes y ya achicada si corresponde)
    /// y el alto total de las líneas.
    /// </summary>
    private readonly record struct MedidasLineas(double Anterior, double Actual, double Siguiente, double Total);

    private MedidasLineas MedirLineas() => new(
        FilaAnterior.DesiredSize.Height,
        FilaActual.DesiredSize.Height,
        FilaSiguiente.DesiredSize.Height,
        Contenido.DesiredSize.Height);

    /// <summary>
    /// Animación de avance, estilo Spotify. Los textos ya cambiaron: arriba quedó la
    /// línea que se acaba de cantar, al centro la nueva y abajo la que viene.
    /// Cada fila empieza exactamente donde se veía antes del cambio y se desliza
    /// a su lugar final, mientras cambia de tamaño y brillo. La línea que estaba
    /// arriba de todo sale hacia arriba desvaneciéndose.
    /// </summary>
    /// <remarks>
    /// Las líneas se apoyan en el borde inferior de la ventana, que no se mueve.
    /// Si el total crece (por ejemplo, la nueva línea ocupa dos renglones), el borde
    /// superior sube esa diferencia; por eso se suma "crecimiento" a cada cálculo.
    /// </remarks>
    private void AnimarAvance(MedidasLineas antes, string textoSaliente)
    {
        // Medir cómo quedó todo con los textos nuevos
        TextoSaliente.Text = textoSaliente;
        Lineas.UpdateLayout();
        var despues = MedirLineas();

        double crecimiento = despues.Total - antes.Total;

        // Centro de cada línea medido desde el borde superior, antes y después.
        // La que ahora está arriba antes estaba al medio; la del medio antes estaba abajo.
        double desplazamientoAnterior =
            (antes.Anterior + antes.Actual / 2) - (despues.Anterior / 2) + crecimiento;

        double desplazamientoActual =
            (antes.Anterior + antes.Actual + antes.Siguiente / 2) - (despues.Anterior + despues.Actual / 2) + crecimiento;

        // La que viene aparece desde donde terminaban las líneas antes
        double desplazamientoSiguiente =
            (antes.Anterior + antes.Actual + antes.Siguiente) - (despues.Anterior + despues.Actual) + crecimiento;

        double escalaGrande = 1 / FactorLineasSecundarias;

        // La que se acaba de cantar sube al primer lugar, achicándose y atenuándose
        Animar(MoverAnterior, TranslateTransform.YProperty, desplazamientoAnterior, 0, DuracionAvance);
        Animar(EscalaAnterior, ScaleTransform.ScaleXProperty, escalaGrande, 1, DuracionAvance);
        Animar(EscalaAnterior, ScaleTransform.ScaleYProperty, escalaGrande, 1, DuracionAvance);
        Animar(TextoAnterior, OpacityProperty, 1, OpacidadSecundaria, DuracionAvance);

        // La nueva línea actual sube al centro, creciendo e iluminándose
        Animar(MoverActual, TranslateTransform.YProperty, desplazamientoActual, 0, DuracionAvance);
        Animar(EscalaActual, ScaleTransform.ScaleXProperty, FactorLineasSecundarias, 1, DuracionAvance);
        Animar(EscalaActual, ScaleTransform.ScaleYProperty, FactorLineasSecundarias, 1, DuracionAvance);
        Animar(TextoActual, OpacityProperty, OpacidadSecundaria, 1, DuracionAvance);

        // La que viene entra desde abajo
        Animar(MoverSiguiente, TranslateTransform.YProperty, desplazamientoSiguiente, 0, DuracionAvance);
        Animar(TextoSiguiente, OpacityProperty, 0, OpacidadSecundaria, DuracionAvance);

        // La que estaba arriba de todo sale hacia arriba. Su fila está al borde superior
        // de las líneas, que subió "crecimiento": se parte desde ahí para que empiece
        // justo donde estaba, y sube lo que medía su renglón.
        Animar(MoverSaliente, TranslateTransform.YProperty, crecimiento, crecimiento - antes.Anterior, DuracionAvance);
        Animar(TextoSaliente, OpacityProperty, string.IsNullOrEmpty(textoSaliente) ? 0 : OpacidadSecundaria, 0, DuracionAvance);
    }

    /// <summary>Fundido suave para cambios que no son "avanzar una línea".</summary>
    private void AnimarAparicion()
    {
        // Si había una animación de avance en curso, se detiene para que nada quede corrido
        DetenerAnimacion(MoverAnterior, TranslateTransform.YProperty);
        DetenerAnimacion(MoverActual, TranslateTransform.YProperty);
        DetenerAnimacion(MoverSiguiente, TranslateTransform.YProperty);
        DetenerAnimacion(EscalaAnterior, ScaleTransform.ScaleXProperty);
        DetenerAnimacion(EscalaAnterior, ScaleTransform.ScaleYProperty);
        DetenerAnimacion(EscalaActual, ScaleTransform.ScaleXProperty);
        DetenerAnimacion(EscalaActual, ScaleTransform.ScaleYProperty);
        DetenerAnimacion(TextoSaliente, OpacityProperty);

        Animar(TextoAnterior, OpacityProperty, 0, OpacidadSecundaria, DuracionAparicion);
        Animar(TextoActual, OpacityProperty, 0, 1, DuracionAparicion);
        Animar(TextoSiguiente, OpacityProperty, 0, OpacidadSecundaria, DuracionAparicion);
    }

    /// <summary>
    /// Anima una propiedad de "desde" a "hasta". FillBehavior.Stop hace que al terminar
    /// la propiedad vuelva a su valor normal, que coincide con "hasta" (o con el valor
    /// de reposo, como la opacidad 0 de la línea que sale): así no quedan animaciones
    /// "pegadas" que interfieran con la siguiente.
    /// </summary>
    private static void Animar(
        IAnimatable objetivo, DependencyProperty propiedad, double desde, double hasta, Duration duracion)
    {
        var animacion = new DoubleAnimation(desde, hasta, duracion)
        {
            EasingFunction = Suavizado,
            FillBehavior = FillBehavior.Stop,
        };
        objetivo.BeginAnimation(propiedad, animacion);
    }

    // Quitar la animación devuelve la propiedad a su valor normal
    private static void DetenerAnimacion(IAnimatable objetivo, DependencyProperty propiedad) =>
        objetivo.BeginAnimation(propiedad, null);

    // --- Tamaño con Ctrl + rueda ---

    /// <summary>
    /// Ctrl + rueda del mouse sobre la letra: agranda o achica el texto.
    /// </summary>
    private void AlGirarRueda(object sender, MouseWheelEventArgs e)
    {
        if (!Teclado.ControlPresionado())
        {
            return;
        }

        e.Handled = true;

        double paso = e.Delta > 0 ? PasoTamano : -PasoTamano;
        double nuevo = Math.Clamp(
            _configuracion.TamanoFuente + paso, Configuracion.TamanoMinimo, Configuracion.TamanoMaximo);

        if (nuevo != _configuracion.TamanoFuente)
        {
            _configuracion.TamanoFuente = nuevo;
            AplicarConfiguracion(_configuracion);
            ConfiguracionCambiada?.Invoke();
        }
    }

    // --- Asas laterales para cambiar el ancho ---

    private void MostrarControles()
    {
        _temporizadorControles.Stop();
        if (_moviendo)
        {
            return;
        }

        AsaIzquierda.Visibility = Visibility.Visible;
        AsaDerecha.Visibility = Visibility.Visible;
        Marco.BorderBrush = BordeHover;
    }

    private void OcultarControlesSiCorresponde()
    {
        _temporizadorControles.Stop();
        if (!IsMouseOver && !_redimensionando)
        {
            OcultarControles();
        }
    }

    private void OcultarControles()
    {
        AsaIzquierda.Visibility = Visibility.Collapsed;
        AsaDerecha.Visibility = Visibility.Collapsed;
        if (!_moviendo)
        {
            Marco.BorderBrush = null;
        }
    }

    private void AlPresionarAsa(object sender, MouseButtonEventArgs e)
    {
        // Evita que el clic llegue a la ventana y empiece a moverla
        e.Handled = true;

        _redimensionando = true;
        _asaDerecha = ReferenceEquals(sender, AsaDerecha);
        _xInicial = XEnPantalla(e);
        _anchoInicial = Width;

        // "Capturar" el mouse hace que el asa siga recibiendo el movimiento aunque
        // el cursor se salga de ella
        ((UIElement)sender).CaptureMouse();
    }

    private void AlMoverAsa(object sender, MouseEventArgs e)
    {
        if (!_redimensionando)
        {
            return;
        }

        // Como el texto está centrado, el ancho crece hacia ambos lados:
        // mover un asa 10 px agranda la ventana 20 px
        double dx = XEnPantalla(e) - _xInicial;
        double ancho = _anchoInicial + (_asaDerecha ? 2 * dx : -2 * dx);

        Width = Math.Clamp(ancho, Configuracion.AnchoMinimo, AnchoMaximoPantalla());
        Posicionar();
    }

    private void AlSoltarAsa(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        ((UIElement)sender).ReleaseMouseCapture();
    }

    // Se ejecuta al soltar el mouse o si Windows le quita la captura al asa
    private void AlPerderCapturaAsa(object sender, MouseEventArgs e)
    {
        if (!_redimensionando)
        {
            return;
        }

        _redimensionando = false;
        _configuracion.AnchoVentana = Math.Round(Width);
        ConfiguracionCambiada?.Invoke();
        _temporizadorControles.Start();
    }

    // Posición horizontal del mouse en la pantalla, en las mismas unidades que Width.
    // Se usa la pantalla (y no la ventana) porque la ventana se mueve mientras se estira.
    private double XEnPantalla(MouseEventArgs e)
    {
        var punto = PointToScreen(e.GetPosition(this));
        return punto.X / VisualTreeHelper.GetDpi(this).DpiScaleX;
    }

    // --- Tamaño de la ventana ---

    /// <summary>
    /// Fija el ancho de las líneas al ancho disponible de la ventana. Como las
    /// secundarias se achican con LayoutTransform, sin esto tendrían más espacio
    /// "virtual" y se cortarían en renglones distintos que la línea actual.
    /// </summary>
    private void AjustarAnchoLineas()
    {
        double ancho = Width
                       - Lineas.Margin.Left - Lineas.Margin.Right
                       - Marco.BorderThickness.Left - Marco.BorderThickness.Right;
        ancho = Math.Max(ancho, 50);

        foreach (var texto in new TextBlock[] { TextoAnterior, TextoActual, TextoSiguiente, TextoSaliente })
        {
            texto.Width = ancho;
        }
    }

    private double CalcularAncho()
    {
        double porDefecto = Math.Min(AnchoPorDefecto, SystemParameters.WorkArea.Width * 0.8);
        double ancho = _configuracion.AnchoVentana ?? porDefecto;
        return Math.Clamp(ancho, Configuracion.AnchoMinimo, AnchoMaximoPantalla());
    }

    private static double AnchoMaximoPantalla() =>
        Math.Max(Configuracion.AnchoMinimo, SystemParameters.VirtualScreenWidth);

    /// <summary>
    /// Alto fijo de la ventana: espacio para la línea actual en varios renglones,
    /// las secundarias en dos renglones cada una, el aviso y los márgenes.
    /// La parte que no se usa es transparente y deja pasar los clics.
    /// </summary>
    private double CalcularAlto()
    {
        double renglon = _configuracion.TamanoFuente * AltoRenglon;
        double renglonNota = TextoNota.FontSize * AltoRenglon;

        double alto =
            renglon * RenglonesActual
            + renglon * FactorLineasSecundarias * RenglonesSecundarias * 2
            + renglonNota
            + Lineas.Margin.Top + Lineas.Margin.Bottom
            + Marco.BorderThickness.Top + Marco.BorderThickness.Bottom
            + 4 * (TextoActual.Margin.Top + TextoActual.Margin.Bottom);

        return Math.Ceiling(alto);
    }

    // --- Posición ---

    /// <summary>
    /// Coloca la ventana según la configuración: su centro horizontal y su borde
    /// inferior. Si no hay posición guardada (o quedó fuera de la pantalla, por ejemplo
    /// al desconectar un monitor), usa abajo al centro, encima de la barra de tareas.
    /// </summary>
    private void Posicionar()
    {
        // Mientras se arrastra, la posición la controla el usuario
        if (_moviendo || _arrastrando)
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
        Top = baseY - Height;
    }

    // Revisa que el punto esté dentro del escritorio, considerando todos los monitores
    private static bool EstaEnPantalla(double x, double y) =>
        x >= SystemParameters.VirtualScreenLeft
        && x <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
        && y >= SystemParameters.VirtualScreenTop + 40
        && y <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;

    /// <summary>
    /// Clic izquierdo sobre el texto (o sobre el marco del modo mover): arrastra la ventana.
    /// Solo llega aquí un clic sobre píxeles visibles; el resto pasa a lo que está detrás.
    /// </summary>
    private void AlPresionarMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        double izquierdaAntes = Left;
        double arribaAntes = Top;

        // Mientras se arrastra, Posicionar() no debe devolver la ventana a su lugar
        _arrastrando = true;
        try
        {
            // DragMove mueve la ventana mientras el botón esté presionado y vuelve al soltarlo
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // Se soltó el botón antes de empezar a arrastrar
        }
        finally
        {
            _arrastrando = false;
        }

        // Un clic sin arrastrar no cambia nada
        bool seMovio = Math.Abs(Left - izquierdaAntes) > 0.5 || Math.Abs(Top - arribaAntes) > 0.5;

        if (_moviendo)
        {
            TerminarModoMover(guardar: seMovio);
        }
        else if (seMovio)
        {
            GuardarPosicion();
        }
    }

    private void TerminarModoMover(bool guardar)
    {
        if (!_moviendo)
        {
            return;
        }

        _moviendo = false;
        Marco.Background = null;
        Marco.BorderBrush = null;

        if (guardar)
        {
            GuardarPosicion();
        }

        Mostrar(_ultimaVista);
        Posicionar();
    }

    // Guarda dónde quedó la ventana: su centro horizontal y su borde inferior
    private void GuardarPosicion()
    {
        _configuracion.CentroX = Left + Width / 2;
        _configuracion.BaseY = Top + Height;
        ConfiguracionCambiada?.Invoke();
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

    private static T Congelar<T>(T objeto) where T : Freezable
    {
        objeto.Freeze();
        return objeto;
    }

    private void AlCerrar(object? sender, EventArgs e)
    {
        _temporizador.Stop();
        _temporizadorControles.Stop();
        _servicioLetras.Dispose();
    }
}
