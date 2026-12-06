// Lyricwall - Fases 1 y 2
// Detecta la canción que está sonando, busca su letra en LRCLIB (o en la caché)
// y muestra en la consola cada línea en el momento en que se canta.

using System.Text;
using Lyricwall.Core.Letras;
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

// Cada cuánto consultamos a Windows. Más corto que en la fase 1
// para que cada línea aparezca a tiempo.
var intervalo = TimeSpan.FromMilliseconds(200);

var monitor = await MonitorMedios.CrearAsync();
using var servicioLetras = new ServicioLetras();

Console.WriteLine("Lyricwall - prueba de letras (Ctrl+C para salir)");
Console.WriteLine($"Caché de letras: {servicioLetras.CarpetaCache}");

// Última canción mostrada, para imprimir sus datos solo cuando cambia
const string SinSesion = "(sin sesión)";
string? claveAnterior = null;

// Búsqueda de letra en curso. Se ejecuta en segundo plano para que la
// consola siga actualizándose mientras se descarga.
CancellationTokenSource? cancelacionBusqueda = null;
Task<ResultadoLetra>? busquedaLetra = null;

// Letra de la canción actual y última línea mostrada
Letra? letra = null;
int indiceAnterior = -1;

while (!cancelacion.IsCancellationRequested)
{
    try
    {
        var actual = await monitor.ObtenerInstantaneaAsync();

        if (actual is null)
        {
            if (claveAnterior != SinSesion)
            {
                EscribirLinea("");
                EscribirLinea("No hay ninguna app reproduciendo. Abre Spotify o Apple Music y pon música.");
                claveAnterior = SinSesion;
                cancelacionBusqueda?.Cancel();
                busquedaLetra = null;
                letra = null;
            }
        }
        else
        {
            var cancion = actual.Cancion;

            // ¿Cambió la canción?
            if (cancion.Clave != claveAnterior)
            {
                EscribirLinea("");
                EscribirLinea($"App:      {cancion.App}");
                EscribirLinea($"Canción:  {TextoOPorDefecto(cancion.Titulo, "(sin título)")}");
                EscribirLinea($"Artista:  {TextoOPorDefecto(cancion.Artista, "(sin artista)")}");
                EscribirLinea($"Álbum:    {TextoOPorDefecto(cancion.Album, "(sin álbum)")}");
                EscribirLinea("Buscando letra...");
                claveAnterior = cancion.Clave;

                // Cancelar la búsqueda de la canción anterior, si seguía en curso,
                // y empezar la de la nueva sin esperar a que termine
                cancelacionBusqueda?.Cancel();
                cancelacionBusqueda = CancellationTokenSource.CreateLinkedTokenSource(cancelacion.Token);
                busquedaLetra = servicioLetras.ObtenerAsync(cancion, cancelacionBusqueda.Token);
                letra = null;
                indiceAnterior = -1;
            }

            // ¿Terminó la búsqueda? Se revisa sin esperar, para no frenar el ciclo
            if (busquedaLetra is { IsCompleted: true })
            {
                letra = MostrarResultado(busquedaLetra, cancion.Duracion);
                busquedaLetra = null;
            }

            // Mostrar la línea actual cuando cambia (también al adelantar o retroceder)
            if (letra is { EsSincronizada: true })
            {
                int indice = letra.IndiceLineaEn(actual.Posicion);
                if (indice != indiceAnterior)
                {
                    indiceAnterior = indice;
                    if (indice >= 0)
                    {
                        var linea = letra.Lineas[indice];
                        var texto = linea.Texto.Length > 0 ? linea.Texto : "♪";
                        EscribirLinea($"  [{Formatear(linea.Tiempo)}] {texto}");
                    }
                }
            }

            // Línea de estado: "\r" vuelve al inicio de la línea para reescribirla en el mismo lugar
            Console.Write(
                $"\r  {TextoEstado(actual.Estado),-14} {Formatear(actual.Posicion)} / {Formatear(cancion.Duracion)}    ");
        }
    }
    catch (Exception ex)
    {
        // Errores puntuales, como una sesión que se cierra justo al consultarla,
        // no deben detener el programa
        EscribirLinea($"Aviso: {ex.Message}");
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

// Informa en la consola cómo terminó la búsqueda y devuelve la letra, si la hay
static Letra? MostrarResultado(Task<ResultadoLetra> busqueda, TimeSpan duracionCancion)
{
    if (busqueda.IsCanceled)
    {
        return null;
    }

    if (busqueda.IsFaulted)
    {
        EscribirLinea($"Error inesperado al buscar la letra: {busqueda.Exception?.GetBaseException().Message}");
        return null;
    }

    var resultado = busqueda.Result;
    var origen = resultado.DesdeCache ? "desde la caché" : "descargada de LRCLIB";

    // Qué registro de LRCLIB se usó, para detectar si es otra versión de la canción
    if (resultado.Registro is { } registro)
    {
        var duracionRegistro = TimeSpan.FromSeconds(registro.Duration);
        var diferencia = (duracionRegistro - duracionCancion).TotalSeconds;
        EscribirLinea($"Registro: LRCLIB #{registro.Id}");
        EscribirLinea($"  {registro.TrackName} — {registro.ArtistName} — {registro.AlbumName}");
        EscribirLinea($"  Duración {Formatear(duracionRegistro)} (diferencia con la canción: {diferencia:+0;-0;0} s)");
    }

    switch (resultado.Estado)
    {
        case EstadoLetra.Encontrada when resultado.Letra!.EsSincronizada:
            EscribirLinea($"Letra sincronizada: {resultado.Letra.Lineas.Count} líneas ({origen})");
            break;

        case EstadoLetra.Encontrada:
            EscribirLinea($"Letra sin sincronizar ({origen}):");
            foreach (var linea in resultado.Letra!.TextoPlano.Split('\n'))
            {
                EscribirLinea($"  {linea.TrimEnd('\r')}");
            }
            break;

        case EstadoLetra.Instrumental:
            EscribirLinea("Canción instrumental, sin letra.");
            break;

        case EstadoLetra.NoEncontrada:
            EscribirLinea("LRCLIB no tiene la letra de esta canción.");
            break;

        case EstadoLetra.Error:
            EscribirLinea($"No se pudo consultar LRCLIB: {resultado.MensajeError}");
            break;
    }

    return resultado.Letra;
}

// Escribe una línea completa, borrando antes la línea de estado que está debajo
static void EscribirLinea(string texto)
{
    Console.Write("\r" + new string(' ', AnchoConsola() - 1) + "\r");
    Console.WriteLine(texto);
}

static int AnchoConsola()
{
    try
    {
        return Math.Max(Console.WindowWidth, 20);
    }
    catch (IOException)
    {
        // Sin ventana de consola (por ejemplo, salida redirigida a un archivo)
        return 80;
    }
}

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
