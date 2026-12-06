using System.Windows;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Lyricwall.App;

/// <summary>
/// Icono de Lyricwall en la bandeja del sistema (junto al reloj) con su menú.
/// Usa NotifyIcon de Windows Forms porque WPF no tiene un control equivalente.
/// </summary>
internal sealed class BandejaSistema : IDisposable
{
    private readonly Forms.NotifyIcon _icono;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _itemMostrar;
    private readonly Forms.ToolStripMenuItem _itemOtraVersion;
    private readonly Drawing.Icon _imagen;

    public BandejaSistema()
    {
        _imagen = CargarIcono();

        _itemMostrar = new Forms.ToolStripMenuItem("Mostrar letra", null, (_, _) => AlternarLetra?.Invoke());
        var itemMover = new Forms.ToolStripMenuItem("Mover ventana de letras", null, (_, _) => MoverVentana?.Invoke());
        _itemOtraVersion = new Forms.ToolStripMenuItem(
            "Probar otra versión de la letra", null, (_, _) => ProbarOtraVersion?.Invoke());
        var itemConfiguracion = new Forms.ToolStripMenuItem(
            "Configuración…", null, (_, _) => AbrirConfiguracion?.Invoke());
        var itemAcercaDe = new Forms.ToolStripMenuItem(
            $"Acerca de Lyricwall · {Autor.Nombre}", null, (_, _) => Autor.AbrirLinkedIn());
        itemAcercaDe.ToolTipText = "Abre el perfil de LinkedIn del autor";
        var itemSalir = new Forms.ToolStripMenuItem("Salir", null, (_, _) => Salir?.Invoke());

        // En negrita, como es costumbre en Windows, la acción del doble clic
        itemConfiguracion.Font = new Drawing.Font(itemConfiguracion.Font, Drawing.FontStyle.Bold);

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.AddRange(new Forms.ToolStripItem[]
        {
            _itemMostrar,
            itemMover,
            _itemOtraVersion,
            new Forms.ToolStripSeparator(),
            itemConfiguracion,
            itemAcercaDe,
            new Forms.ToolStripSeparator(),
            itemSalir,
        });

        // Justo antes de abrir el menú se revisa si tiene sentido "probar otra versión"
        _menu.Opening += (_, _) => _itemOtraVersion.Enabled = PuedeProbarOtraVersion?.Invoke() ?? false;

        _icono = new Forms.NotifyIcon
        {
            Icon = _imagen,
            Text = "Lyricwall",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _icono.DoubleClick += (_, _) => AbrirConfiguracion?.Invoke();
    }

    public event Action? AlternarLetra;
    public event Action? MoverVentana;
    public event Action? ProbarOtraVersion;
    public event Action? AbrirConfiguracion;
    public event Action? Salir;

    /// <summary>Se consulta al abrir el menú para activar o desactivar "probar otra versión".</summary>
    public Func<bool>? PuedeProbarOtraVersion { get; set; }

    /// <summary>Marca o desmarca "Mostrar letra" en el menú.</summary>
    public bool LetraVisible
    {
        set => _itemMostrar.Checked = value;
    }

    /// <summary>Muestra el atajo de teclado junto a "Mostrar letra" en el menú.</summary>
    public void MostrarAtajo(string atajo) => _itemMostrar.ShortcutKeyDisplayString = atajo;

    /// <summary>Muestra una notificación de Windows desde el icono.</summary>
    public void MostrarAviso(string texto) =>
        _icono.ShowBalloonTip(5000, "Lyricwall", texto, Forms.ToolTipIcon.Warning);

    /// <summary>
    /// Lee el icono incluido dentro del .exe (Recursos\Lyricwall.ico)
    /// en el tamaño que usa Windows para la bandeja.
    /// </summary>
    private static Drawing.Icon CargarIcono()
    {
        var recurso = Application.GetResourceStream(new Uri("pack://application:,,,/Recursos/Lyricwall.ico"))
            ?? throw new InvalidOperationException("No se encontró el icono de la aplicación.");

        using var flujo = recurso.Stream;
        return new Drawing.Icon(flujo, Forms.SystemInformation.SmallIconSize);
    }

    public void Dispose()
    {
        // Ocultarlo antes de liberarlo evita que quede un icono "fantasma" en la bandeja
        _icono.Visible = false;
        _icono.Dispose();
        _menu.Dispose();
        _imagen.Dispose();
    }
}
