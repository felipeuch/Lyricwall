using System.Runtime.InteropServices;

namespace Lyricwall.App.Nativo;

/// <summary>
/// Estado del teclado leído directamente de Windows.
/// </summary>
/// <remarks>
/// WPF (Keyboard.Modifiers) solo está al día cuando la app tiene el foco, y la
/// ventana de letras nunca lo toma. GetAsyncKeyState consulta el estado real
/// de la tecla en ese instante, tenga o no el foco.
/// </remarks>
internal static class Teclado
{
    private const int VK_CONTROL = 0x11;

    /// <summary>true si alguna tecla Ctrl está presionada ahora mismo.</summary>
    public static bool ControlPresionado() => (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
