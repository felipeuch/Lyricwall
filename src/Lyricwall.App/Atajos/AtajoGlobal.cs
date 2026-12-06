using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace Lyricwall.App.Atajos;

/// <summary>
/// Atajo de teclado que funciona en todo Windows, aunque Lyricwall no tenga el foco.
/// Usa RegisterHotKey de la API de Windows: cuando se presiona la combinación,
/// Windows envía el mensaje WM_HOTKEY a nuestra ventana.
/// </summary>
internal sealed class AtajoGlobal : IDisposable
{
    private const int WM_HOTKEY = 0x0312;

    // Identificador propio del atajo dentro de la ventana (cualquier número sirve)
    private const int IdAtajo = 0x4C57;

    // Evita que mantener presionada la combinación la active muchas veces seguidas
    private const uint MOD_NOREPEAT = 0x4000;

    private readonly IntPtr _hwnd;
    private readonly HwndSource _fuente;
    private bool _registrado;

    public AtajoGlobal(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _fuente = HwndSource.FromHwnd(hwnd)
            ?? throw new InvalidOperationException("La ventana no tiene un HwndSource.");

        // "Engancha" una función que recibe los mensajes de Windows para la ventana
        _fuente.AddHook(ProcesarMensaje);
    }

    /// <summary>Se dispara cuando se presiona el atajo.</summary>
    public event Action? Presionado;

    /// <summary>
    /// Activa el atajo, reemplazando el anterior. Devuelve false si Windows lo rechaza,
    /// normalmente porque otra aplicación ya usa esa combinación.
    /// </summary>
    public bool Registrar(Atajo atajo)
    {
        Quitar();

        // Los valores de ModifierKeys de WPF (Alt=1, Control=2, Shift=4, Windows=8)
        // coinciden con los que espera RegisterHotKey (MOD_ALT, MOD_CONTROL, MOD_SHIFT, MOD_WIN)
        uint modificadores = (uint)atajo.Modificadores | MOD_NOREPEAT;
        uint codigoTecla = (uint)KeyInterop.VirtualKeyFromKey(atajo.Tecla);

        _registrado = RegisterHotKey(_hwnd, IdAtajo, modificadores, codigoTecla);
        return _registrado;
    }

    /// <summary>Desactiva el atajo actual, si hay uno.</summary>
    public void Quitar()
    {
        if (_registrado)
        {
            UnregisterHotKey(_hwnd, IdAtajo);
            _registrado = false;
        }
    }

    private IntPtr ProcesarMensaje(IntPtr hwnd, int mensaje, IntPtr wParam, IntPtr lParam, ref bool manejado)
    {
        if (mensaje == WM_HOTKEY && wParam.ToInt32() == IdAtajo)
        {
            manejado = true;
            Presionado?.Invoke();
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Quitar();
        _fuente.RemoveHook(ProcesarMensaje);
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
