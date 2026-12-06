// Lyricwall - Fase 1
// Muestra en la consola la canción que está sonando y su posición,
// usando MonitorMedios de Lyricwall.Core.

using System.Text;
using Lyricwall.Core.Media;

// Para que se vean bien tildes y eñes en la terminal
Console.OutputEncoding = Encoding.UTF8;

// Ctrl+C: en vez de cortar el programa de golpe, avisamos al ciclo
// para que termine de forma ordenada
using var cancelacion = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancelacion.Cancel();
};

// Cada cuánto consultamos a Windows
var intervalo = TimeSpan.FromMilliseconds(500);

var monitor = await MonitorMedios.CrearAsync();

Console.WriteLine("Lyricwall - prueba de detección (Ctrl+C para salir)");

// Última canción mostrada, para imprimir sus datos solo cuando cambia
const string SinSesion = "(sin sesión)";
string? claveAnterior = null;

while (!cancelacion.IsCancellationRequested)
{
    try
    {
        var actual = await monitor.ObtenerInstantaneaAsync();

        if (actual is null)
        {
            if (claveAnterior != SinSesion)
            {
                Console.WriteLine();
                Console.WriteLine("No hay ninguna app reproduciendo. Abre Spotify o Apple Music y pon música.");
                claveAnterior = SinSesion;
            }
        }
        else
        {
            var cancion = actual.Cancion;

            if (cancion.Clave != claveAnterior)
            {
                Console.WriteLine();
                Console.WriteLine();
                Console.WriteLine($"App:      {cancion.App}");
                Console.WriteLine($"Canción:  {TextoOPorDefecto(cancion.Titulo, "(sin título)")}");
                Console.WriteLine($"Artista:  {TextoOPorDefecto(cancion.Artista, "(sin artista)")}");
                Console.WriteLine($"Álbum:    {TextoOPorDefecto(cancion.Album, "(sin álbum)")}");
                claveAnterior = cancion.Clave;
            }

            // "\r" vuelve al inicio de la línea, así la posición se actualiza
            // en el mismo lugar en vez de llenar la pantalla
            Console.Write(
                $"\r  {TextoEstado(actual.Estado),-14} {Formatear(actual.Posicion)} / {Formatear(cancion.Duracion)}    ");
        }
    }
    catch (Exception ex)
    {
        // Errores puntuales, como una sesión que se cierra justo al consultarla,
        // no deben detener el programa
        Console.WriteLine();
        Console.WriteLine($"Aviso: {ex.Message}");
        claveAnterior = null;
    }

    try
    {
        await Task.Delay(intervalo, cancelacion.Token);
    }
    catch (OperationCanceledException)
    {
        // Se presionó Ctrl+C durante la espera: el ciclo terminará
    }
}

Console.WriteLine();
Console.WriteLine("Saliendo.");

// --- Funciones auxiliares ---

static string TextoOPorDefecto(string texto, string porDefecto) =>
    string.IsNullOrWhiteSpace(texto) ? porDefecto : texto;

static string TextoEstado(EstadoReproduccion estado) => estado switch
{
    EstadoReproduccion.Reproduciendo => "Reproduciendo",
    EstadoReproduccion.Pausado => "Pausado",
    EstadoReproduccion.Detenido => "Detenido",
    _ => "Desconocido",
};

// Formato m:ss, o h:mm:ss si dura una hora o más
static string Formatear(TimeSpan tiempo) =>
    tiempo.ToString(tiempo.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss");
