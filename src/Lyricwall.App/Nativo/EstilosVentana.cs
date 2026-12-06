using System.Runtime.InteropServices;

namespace Lyricwall.App.Nativo;

/// <summary>
/// Cambia estilos nativos de una ventana usando la API Win32 (user32.dll).
/// WPF no ofrece estas opciones directamente.
/// </summary>
internal static class EstilosVentana
{
    // Índice de los "estilos extendidos" de una ventana
    private const int GWL_EXSTYLE = -20;

    // Los clics y el mouse atraviesan la ventana hacia lo que está detrás
    private const long WS_EX_TRANSPARENT = 0x00000020;

    // Ventana de herramienta: no aparece en Alt+Tab
    private const long WS_EX_TOOLWINDOW = 0x00000080;

    // Ventana "en capas", necesaria para la transparencia y para WS_EX_TRANSPARENT
    private const long WS_EX_LAYERED = 0x00080000;

    // La ventana nunca toma el foco: no interrumpe lo que estés escribiendo
    private const long WS_EX_NOACTIVATE = 0x08000000;

    /// <summary>
    /// Configura la ventana de letras: deja pasar los clics, no aparece en Alt+Tab
    /// y no roba el foco.
    /// </summary>
    public static void ConfigurarVentanaFlotante(IntPtr hwnd)
    {
        long estilos = ObtenerEstilosExtendidos(hwnd);
        estilos |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        EstablecerEstilosExtendidos(hwnd, estilos);
    }

    /// <summary>
    /// Activa o desactiva que los clics atraviesen la ventana.
    /// Se desactiva solo mientras el usuario la arrastra para moverla.
    /// </summary>
    public static void EstablecerClickThrough(IntPtr hwnd, bool activo)
    {
        long estilos = ObtenerEstilosExtendidos(hwnd);
        estilos = activo ? estilos | WS_EX_TRANSPARENT : estilos & ~WS_EX_TRANSPARENT;
        EstablecerEstilosExtendidos(hwnd, estilos);
    }

    // En Windows de 64 bits la función se llama GetWindowLongPtr; en 32 bits, GetWindowLong
    private static long ObtenerEstilosExtendidos(IntPtr hwnd) =>
        IntPtr.Size == 8
            ? GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64()
            : GetWindowLong32(hwnd, GWL_EXSTYLE);

    private static void EstablecerEstilosExtendidos(IntPtr hwnd, long estilos)
    {
        if (IntPtr.Size == 8)
        {
            SetWindowLongPtr64(hwnd, GWL_EXSTYLE, new IntPtr(estilos));
        }
        else
        {
            SetWindowLong32(hwnd, GWL_EXSTYLE, unchecked((int)estilos));
        }
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);
}
