using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Lyricwall.App.Atajos;
using Lyricwall.Core.Ajustes;

namespace Lyricwall.App;

/// <summary>
/// La aplicación. Crea las piezas (ventana de letras, bandeja, atajo) y las conecta:
/// por ejemplo, "Mostrar letra" en la bandeja y el atajo de teclado hacen lo mismo.
/// </summary>
public partial class App : Application
{
    // Nombre del "mutex" que evita abrir Lyricwall dos veces
    private const string NombreInstanciaUnica = "Lyricwall.InstanciaUnica";

    private readonly AlmacenConfiguracion _almacen = new();
    private Configuracion _configuracion = new();

    // Ctrl + rueda o estirar la letra generan muchos cambios seguidos:
    // se guarda una sola vez, un momento después del último
    private readonly DispatcherTimer _temporizadorGuardar = new() { Interval = TimeSpan.FromMilliseconds(600) };

    private Mutex? _instanciaUnica;
    private VentanaLetras? _ventanaLetras;
    private VentanaConfiguracion? _ventanaConfiguracion;
    private BandejaSistema? _bandeja;
    private AtajoGlobal? _atajo;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Si Lyricwall ya está abierto, se avisa y se cierra esta segunda copia
        _instanciaUnica = new Mutex(initiallyOwned: true, NombreInstanciaUnica, out bool esLaPrimera);
        if (!esLaPrimera)
        {
            _instanciaUnica.Dispose();
            _instanciaUnica = null;
            MessageBox.Show(
                "Lyricwall ya está abierto. Búscalo en la bandeja del sistema, junto al reloj.",
                "Lyricwall", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Un error no previsto se anota en el registro en vez de cerrar la app de golpe
        DispatcherUnhandledException += AlOcurrirErrorNoControlado;
        var version = typeof(App).Assembly.GetName().Version?.ToString(3);
        Registro.Escribir($"Lyricwall {version} iniciado");

        // Si el .exe se movió de carpeta, que el inicio con Windows apunte a la nueva ubicación
        try
        {
            Nativo.InicioConWindows.ActualizarRutaSiCambio();
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            Registro.Escribir($"No se pudo revisar el inicio con Windows: {ex.Message}");
        }

        _configuracion = _almacen.Cargar();

        _temporizadorGuardar.Tick += (_, _) =>
        {
            _temporizadorGuardar.Stop();
            GuardarConfiguracion();
        };

        _bandeja = new BandejaSistema();
        _bandeja.AlternarLetra += AlternarLetra;
        _bandeja.MoverVentana += MoverVentana;
        _bandeja.ProbarOtraVersion += ProbarOtraVersion;
        _bandeja.AbrirConfiguracion += AbrirConfiguracion;
        _bandeja.Salir += Shutdown;

        _ventanaLetras = new VentanaLetras(_configuracion);
        _ventanaLetras.ConfiguracionCambiada += AlCambiarConfiguracionDesdeLaLetra;
        _bandeja.PuedeProbarOtraVersion = () => _ventanaLetras.PuedeProbarOtraVersion;

        // Crea la ventana en Windows (su "handle") aunque todavía no se muestre:
        // el atajo de teclado global necesita una ventana que reciba el aviso
        var hwnd = new WindowInteropHelper(_ventanaLetras).EnsureHandle();
        _atajo = new AtajoGlobal(hwnd);
        _atajo.Presionado += AlternarLetra;

        if (!RegistrarAtajo(_configuracion.Atajo))
        {
            _bandeja.MostrarAviso(
                $"No se pudo activar el atajo {_configuracion.Atajo}: probablemente lo usa otra aplicación. " +
                "Puedes cambiarlo en Configuración.");
        }

        AplicarVisibilidad();
        await _ventanaLetras.IniciarAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Solo la primera instancia tiene algo que guardar y liberar
        if (_instanciaUnica is not null)
        {
            _temporizadorGuardar.Stop();
            GuardarConfiguracion();
            _atajo?.Dispose();
            _bandeja?.Dispose();
            Registro.Escribir("Lyricwall cerrado");

            _instanciaUnica.ReleaseMutex();
            _instanciaUnica.Dispose();
        }

        base.OnExit(e);
    }

    // Cambios hechos directamente sobre la letra (moverla, Ctrl + rueda, estirarla)
    private void AlCambiarConfiguracionDesdeLaLetra()
    {
        // Si la ventana de configuración está abierta, que muestre los valores nuevos
        _ventanaConfiguracion?.ActualizarValores();

        _temporizadorGuardar.Stop();
        _temporizadorGuardar.Start();
    }

    private void AlternarLetra()
    {
        _configuracion.LetraVisible = !_configuracion.LetraVisible;
        AplicarVisibilidad();
        GuardarConfiguracion();
    }

    private void AplicarVisibilidad()
    {
        if (_ventanaLetras is null)
        {
            return;
        }

        if (_configuracion.LetraVisible)
        {
            _ventanaLetras.Show();
        }
        else
        {
            _ventanaLetras.Hide();
        }

        if (_bandeja is not null)
        {
            _bandeja.LetraVisible = _configuracion.LetraVisible;
        }
    }

    private void MostrarLetraSiEstaOculta()
    {
        if (!_configuracion.LetraVisible)
        {
            AlternarLetra();
        }
    }

    private void MoverVentana()
    {
        MostrarLetraSiEstaOculta();
        _ventanaLetras?.IniciarModoMover();
    }

    private void ProbarOtraVersion()
    {
        MostrarLetraSiEstaOculta();
        _ventanaLetras?.ProbarOtraVersion();
    }

    private void AbrirConfiguracion()
    {
        if (_ventanaConfiguracion is not null)
        {
            _ventanaConfiguracion.Activate();
            return;
        }

        _ventanaConfiguracion = new VentanaConfiguracion(
            _configuracion,
            alCambiar: () => _ventanaLetras?.AplicarConfiguracion(_configuracion),
            cambiarAtajo: CambiarAtajo,
            moverVentana: MoverVentana,
            anchoActual: () => _ventanaLetras?.Width ?? Configuracion.AnchoMinimo);

        _ventanaConfiguracion.Closed += (_, _) =>
        {
            _ventanaConfiguracion = null;
            GuardarConfiguracion();
        };

        _ventanaConfiguracion.Show();
        _ventanaConfiguracion.Activate();
    }

    /// <summary>
    /// Intenta usar un atajo nuevo. Si no se puede (lo usa otra app),
    /// vuelve a activar el anterior y devuelve false.
    /// </summary>
    private bool CambiarAtajo(string nuevo)
    {
        var anterior = _configuracion.Atajo;
        if (RegistrarAtajo(nuevo))
        {
            _configuracion.Atajo = nuevo;
            GuardarConfiguracion();
            return true;
        }

        RegistrarAtajo(anterior);
        return false;
    }

    private bool RegistrarAtajo(string texto)
    {
        bool registrado = Atajo.TryParse(texto, out var atajo) && _atajo!.Registrar(atajo);

        _bandeja?.MostrarAtajo(registrado ? atajo.ToString() : "");
        if (!registrado)
        {
            Registro.Escribir($"No se pudo registrar el atajo \"{texto}\"");
        }

        return registrado;
    }

    private void GuardarConfiguracion()
    {
        try
        {
            _almacen.Guardar(_configuracion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Escribir($"No se pudo guardar la configuración: {ex.Message}");
        }
    }

    private static void AlOcurrirErrorNoControlado(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Registro.Escribir($"Error no controlado: {e.Exception}");
        e.Handled = true;
    }
}
