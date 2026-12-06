using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Input;
using System.Windows.Navigation;
using Lyricwall.App.Atajos;
using Lyricwall.App.Nativo;
using Lyricwall.Core.Ajustes;

namespace Lyricwall.App;

/// <summary>
/// Ventana de configuración. Modifica directamente la configuración de la app
/// y avisa en cada cambio, para que la letra se actualice en vivo.
/// </summary>
public partial class VentanaConfiguracion : Window
{
    private const string AyudaAtajo =
        "Haz clic en la caja y presiona la nueva combinación (por ejemplo Ctrl+Alt+L).";

    private readonly Configuracion _configuracion;
    private readonly Action _alCambiar;
    private readonly Func<string, bool> _cambiarAtajo;
    private readonly Action _moverVentana;
    private readonly Func<double> _anchoActual;

    // Mientras se cargan los valores, los controles disparan eventos de cambio:
    // esta marca evita tratarlos como cambios del usuario
    private bool _cargando = true;

    /// <param name="configuracion">La configuración que se edita.</param>
    /// <param name="alCambiar">Se llama después de cada cambio, para aplicarlo a la letra.</param>
    /// <param name="cambiarAtajo">Intenta activar un atajo nuevo; devuelve false si no se pudo.</param>
    /// <param name="moverVentana">Activa el modo para arrastrar la letra.</param>
    /// <param name="anchoActual">Ancho actual de la letra (sirve cuando se usa el ancho por defecto).</param>
    public VentanaConfiguracion(
        Configuracion configuracion,
        Action alCambiar,
        Func<string, bool> cambiarAtajo,
        Action moverVentana,
        Func<double> anchoActual)
    {
        _configuracion = configuracion;
        _alCambiar = alCambiar;
        _cambiarAtajo = cambiarAtajo;
        _moverVentana = moverVentana;
        _anchoActual = anchoActual;

        InitializeComponent();

        // El ancho máximo depende de la pantalla
        SliderAncho.Maximum = Math.Max(SliderAncho.Minimum, Math.Round(SystemParameters.VirtualScreenWidth));

        ActualizarValores();
        MensajeAtajo.Text = AyudaAtajo;

        // Pie con la versión y el autor
        TextoVersion.Text = $"Lyricwall {Autor.Version}";
        NombreAutor.Text = Autor.Nombre;
        EnlaceAutor.NavigateUri = new Uri(Autor.UrlLinkedIn);
        EnlaceAutor.ToolTip = "Ver perfil en LinkedIn";
    }

    // Un enlace en una ventana WPF no abre el navegador solo: hay que hacerlo aquí
    private void AlAbrirEnlaceAutor(object sender, RequestNavigateEventArgs e)
    {
        Autor.AbrirLinkedIn();
        e.Handled = true;
    }

    /// <summary>
    /// Vuelve a leer la configuración y la muestra en los controles. Se usa al abrir
    /// la ventana y cuando la letra se cambia directamente (Ctrl + rueda, bordes).
    /// </summary>
    public void ActualizarValores()
    {
        _cargando = true;

        SliderOpacidad.Value = _configuracion.Opacidad;
        SliderTamano.Value = _configuracion.TamanoFuente;
        SliderAncho.Value = _configuracion.AnchoVentana ?? _anchoActual();
        CasillaAnimaciones.IsChecked = _configuracion.Animaciones;
        CasillaAvisoVersion.IsChecked = _configuracion.AvisoVersionDudosa;
        SliderDesfaseSpotify.Value = _configuracion.DesfaseSpotifyMs;
        SliderDesfaseAppleMusic.Value = _configuracion.DesfaseAppleMusicMs;
        SliderDesfaseOtras.Value = _configuracion.DesfaseOtrasMs;
        CajaAtajo.Text = _configuracion.Atajo;

        // El inicio con Windows no está en la configuración: se lee del registro de Windows,
        // así refleja también si se desactivó desde el Administrador de tareas
        CasillaInicio.IsChecked = LeerInicioConWindows();

        _cargando = false;
        ActualizarEtiquetas();
    }

    private static bool LeerInicioConWindows()
    {
        try
        {
            return InicioConWindows.EstaActivado;
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private void AlCambiarInicio(object sender, RoutedEventArgs e)
    {
        if (_cargando)
        {
            return;
        }

        try
        {
            if (CasillaInicio.IsChecked == true)
            {
                InicioConWindows.Activar();
                Registro.Escribir("Inicio con Windows activado");
            }
            else
            {
                InicioConWindows.Desactivar();
                Registro.Escribir("Inicio con Windows desactivado");
            }
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException
                                       or InvalidOperationException)
        {
            Registro.Escribir($"No se pudo cambiar el inicio con Windows: {ex.Message}");
            MessageBox.Show(this, $"No se pudo cambiar el inicio con Windows:\n{ex.Message}",
                "Lyricwall", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // Mostrar el estado real, por si no se pudo cambiar
        _cargando = true;
        CasillaInicio.IsChecked = LeerInicioConWindows();
        _cargando = false;
        ActualizarEtiquetas();
    }

    private void ActualizarEtiquetas()
    {
        ValorOpacidad.Text = $"{_configuracion.Opacidad:P0}";
        ValorTamano.Text = $"{_configuracion.TamanoFuente:0} px";
        ValorAncho.Text = $"{SliderAncho.Value:0} px";

        AyudaInicio.Text = InicioConWindows.EsVersionDeDesarrollo
            ? "Estás usando la versión de desarrollo (dotnet run). Activa esta opción desde el Lyricwall.exe " +
              "publicado, para que Windows abra esa copia al encender el PC."
            : "Lyricwall se abrirá en la bandeja del sistema al iniciar sesión.";

        ValorDesfaseSpotify.Text = TextoDesfase(_configuracion.DesfaseSpotifyMs);
        ValorDesfaseAppleMusic.Text = TextoDesfase(_configuracion.DesfaseAppleMusicMs);
        ValorDesfaseOtras.Text = TextoDesfase(_configuracion.DesfaseOtrasMs);
    }

    private void AlCambiarOpacidad(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        Cambiar(() => _configuracion.Opacidad = Math.Round(e.NewValue, 2));

    private void AlCambiarTamano(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        Cambiar(() => _configuracion.TamanoFuente = e.NewValue);

    private void AlCambiarAncho(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        Cambiar(() => _configuracion.AnchoVentana = e.NewValue);

    private void AlCambiarAnimaciones(object sender, RoutedEventArgs e) =>
        Cambiar(() => _configuracion.Animaciones = CasillaAnimaciones.IsChecked == true);

    private void AlCambiarAvisoVersion(object sender, RoutedEventArgs e) =>
        Cambiar(() => _configuracion.AvisoVersionDudosa = CasillaAvisoVersion.IsChecked == true);

    private void AlCambiarDesfaseSpotify(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        Cambiar(() => _configuracion.DesfaseSpotifyMs = (int)e.NewValue);

    private void AlCambiarDesfaseAppleMusic(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        Cambiar(() => _configuracion.DesfaseAppleMusicMs = (int)e.NewValue);

    private void AlCambiarDesfaseOtras(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        Cambiar(() => _configuracion.DesfaseOtrasMs = (int)e.NewValue);

    // "+300 ms", "−500 ms" o "0 ms"
    private static string TextoDesfase(int milisegundos) => $"{milisegundos:+0;−0;0} ms";

    private void Cambiar(Action aplicar)
    {
        if (_cargando)
        {
            return;
        }

        aplicar();
        ActualizarEtiquetas();
        _alCambiar();
    }

    private void AlMover(object sender, RoutedEventArgs e) => _moverVentana();

    private void AlRestablecerPosicion(object sender, RoutedEventArgs e)
    {
        _configuracion.CentroX = null;
        _configuracion.BaseY = null;
        _alCambiar();
    }

    private void AlRestablecerValores(object sender, RoutedEventArgs e)
    {
        _configuracion.RestablecerValores();

        // Primero se aplica (para que la letra vuelva a su ancho por defecto)
        // y luego se leen los valores, incluido ese ancho
        _alCambiar();
        ActualizarValores();
    }

    /// <summary>
    /// Captura la combinación de teclas presionada en la caja del atajo.
    /// </summary>
    private void AlPresionarTeclaAtajo(object sender, KeyEventArgs e)
    {
        // Con Alt, WPF informa la tecla en SystemKey en vez de Key
        var tecla = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key,
        };

        // Tab sin modificadores sigue sirviendo para pasar al siguiente control
        if (tecla == Key.Tab && Keyboard.Modifiers == ModifierKeys.None)
        {
            return;
        }

        e.Handled = true;

        var atajo = Atajo.DesdeTeclas(Keyboard.Modifiers, tecla);
        if (atajo is null)
        {
            MensajeAtajo.Text = "El atajo debe incluir Ctrl, Alt o Win, más otra tecla.";
            return;
        }

        var texto = atajo.Value.ToString();
        if (texto == _configuracion.Atajo)
        {
            MensajeAtajo.Text = AyudaAtajo;
            return;
        }

        if (_cambiarAtajo(texto))
        {
            CajaAtajo.Text = texto;
            MensajeAtajo.Text = $"Listo: {texto} muestra u oculta la letra.";
        }
        else
        {
            MensajeAtajo.Text = $"No se pudo usar {texto}: probablemente lo usa Windows u otra aplicación.";
        }
    }

    private void AlCerrar(object sender, RoutedEventArgs e) => Close();
}
