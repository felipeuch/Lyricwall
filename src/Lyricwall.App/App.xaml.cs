using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace Lyricwall.App;

/// <summary>
/// La aplicación. Prepara la consola de diagnóstico y captura errores no previstos.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("Lyricwall - ventana de letras");
        Console.WriteLine("Para salir, cierra esta consola o presiona Ctrl+C aquí.");
        Console.WriteLine();

        // Un error no previsto en la ventana se informa en la consola
        // en vez de cerrar la app de golpe
        DispatcherUnhandledException += AlOcurrirErrorNoControlado;
    }

    private static void AlOcurrirErrorNoControlado(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Console.WriteLine($"Error no controlado: {e.Exception}");
        e.Handled = true;
    }
}
