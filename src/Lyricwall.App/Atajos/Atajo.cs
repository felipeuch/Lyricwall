using System.Windows.Input;

namespace Lyricwall.App.Atajos;

/// <summary>
/// Una combinación de teclas, como Ctrl+Alt+L.
/// Se guarda en la configuración como texto y se convierte con <see cref="TryParse"/>.
/// </summary>
internal readonly record struct Atajo(ModifierKeys Modificadores, Key Tecla)
{
    /// <summary>
    /// Crea un atajo a partir de las teclas presionadas, o null si no sirve como atajo:
    /// si solo se presionaron modificadores, o si no incluye Ctrl, Alt ni Win
    /// (con solo Shift o ninguna, el atajo se activaría al escribir).
    /// </summary>
    public static Atajo? DesdeTeclas(ModifierKeys modificadores, Key tecla)
    {
        if (tecla == Key.None || EsModificador(tecla))
        {
            return null;
        }

        var principales = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows;
        if ((modificadores & principales) == ModifierKeys.None)
        {
            return null;
        }

        return new Atajo(modificadores, tecla);
    }

    /// <summary>
    /// Convierte un texto como "Ctrl+Alt+L" en un atajo.
    /// </summary>
    public static bool TryParse(string? texto, out Atajo atajo)
    {
        atajo = default;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        var partes = texto.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length < 2)
        {
            return false;
        }

        // Todas las partes menos la última son modificadores
        var modificadores = ModifierKeys.None;
        foreach (var parte in partes[..^1])
        {
            switch (parte.ToLowerInvariant())
            {
                case "ctrl" or "control":
                    modificadores |= ModifierKeys.Control;
                    break;
                case "alt":
                    modificadores |= ModifierKeys.Alt;
                    break;
                case "shift" or "mayús" or "mayus":
                    modificadores |= ModifierKeys.Shift;
                    break;
                case "win" or "windows":
                    modificadores |= ModifierKeys.Windows;
                    break;
                default:
                    return false;
            }
        }

        // La última parte es la tecla. Los números se llaman D0..D9 en WPF
        var nombre = partes[^1];
        if (nombre.Length == 1 && char.IsAsciiDigit(nombre[0]))
        {
            nombre = "D" + nombre;
        }

        if (!Enum.TryParse(nombre, ignoreCase: true, out Key tecla) || !Enum.IsDefined(tecla))
        {
            return false;
        }

        var resultado = DesdeTeclas(modificadores, tecla);
        if (resultado is null)
        {
            return false;
        }

        atajo = resultado.Value;
        return true;
    }

    /// <summary>Texto del atajo, por ejemplo "Ctrl+Alt+L".</summary>
    public override string ToString()
    {
        var partes = new List<string>();

        if (Modificadores.HasFlag(ModifierKeys.Control))
        {
            partes.Add("Ctrl");
        }

        if (Modificadores.HasFlag(ModifierKeys.Alt))
        {
            partes.Add("Alt");
        }

        if (Modificadores.HasFlag(ModifierKeys.Shift))
        {
            partes.Add("Shift");
        }

        if (Modificadores.HasFlag(ModifierKeys.Windows))
        {
            partes.Add("Win");
        }

        partes.Add(Tecla is >= Key.D0 and <= Key.D9
            ? ((int)(Tecla - Key.D0)).ToString()
            : Tecla.ToString());

        return string.Join("+", partes);
    }

    private static bool EsModificador(Key tecla) => tecla is
        Key.LeftCtrl or Key.RightCtrl or
        Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or
        Key.LWin or Key.RWin or
        Key.System;
}
