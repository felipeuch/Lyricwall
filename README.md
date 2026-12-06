# Lyricwall

Aplicación de escritorio para Windows 11 que muestra la letra sincronizada de la
canción que está sonando, en una ventana semitransparente sobre el escritorio,
sin tener que abrir la app de música.

Gratuita, liviana y de código abierto.

![Lyricwall mostrando la letra sincronizada sobre el escritorio](docs/lyricwall-escritorio.png)

**[Descargar la última versión](https://github.com/felipeuch/Lyricwall/releases/latest)**

## Estado

Versión 1.0. Desarrollada por fases:

- [x] **Fase 1**: detectar la canción actual y su posición (SMTC)
- [x] **Fase 2**: obtener y parsear la letra sincronizada desde LRCLIB
- [x] **Fase 3**: ventana transparente con la línea actual resaltada
- [x] **Fase 4**: configuración (opacidad, fuente, posición) e icono en la bandeja del sistema,
  con opción para probar otra versión de la letra cuando la elegida no calza
- ~~**Fase 5**: modo fondo de pantalla (detrás de los íconos)~~ (descartada: se probó y se prefirió solo el modo flotante)
- [x] **Fase 6**: ejecutable e inicio automático con Windows

## Cómo funciona

1. **Detección de la canción**: usa SMTC (System Media Transport Controls), la API
   de Windows para el control de medios. Funciona con Spotify, Apple Music y otras
   apps que publiquen su reproducción en Windows.
2. **Letras**: se obtienen de [LRCLIB](https://lrclib.net), una base de datos
   pública y gratuita de letras sincronizadas en formato LRC.
3. **Visualización**: ventana sin bordes y transparente; los clics fuera del texto pasan a lo que está detrás.

## Instalación

1. Descarga `Lyricwall.exe` desde [Releases](https://github.com/felipeuch/Lyricwall/releases/latest)
   (o genéralo tú mismo, ver más abajo).
2. Guárdalo en una carpeta fija, por ejemplo `C:\Programas\Lyricwall`.
3. Ábrelo. No necesita instalación ni tener .NET instalado.
4. Si quieres que se abra solo al encender el PC, actívalo en
   **Configuración → Sistema → Iniciar Lyricwall al encender el PC**.

Requisitos: Windows 10 (versión 2004) o Windows 11, de 64 bits.

## Uso

Al iniciar, Lyricwall muestra la letra abajo al centro de la pantalla y agrega un
icono en la bandeja del sistema (junto al reloj). Desde su menú puedes:

- **Mostrar letra**: mostrarla u ocultarla (atajo por defecto: `Ctrl+Alt+L`).
- **Mover ventana de letras**: muestra un recuadro para arrastrar la ventana aunque no haya letra.
  Clic derecho para cancelar.
- **Probar otra versión de la letra**: cuando la letra no calza con la canción,
  pasa a otra versión disponible en LRCLIB y la recuerda para la próxima vez.
- **Configuración** (también con doble clic en el icono): opacidad, tamaño, ancho, animación,
  desfase de sincronización por app (Spotify, Apple Music, otras), atajo de teclado e inicio
  con Windows. Los cambios se ven en vivo.

La letra flota sobre cualquier ventana, sin estorbar:

![La letra flotando sobre otras ventanas](docs/lyricwall-sobre-ventanas.png)

Directamente sobre la letra:

- **Mover**: haz clic sobre el texto y arrástralo.
- **Tamaño**: `Ctrl` + rueda del mouse.
- **Ancho**: al pasar el mouse aparecen dos bordes a los lados; arrástralos.

Fuera del texto, los clics pasan a lo que está detrás, como si la ventana no estuviera.
El cambio de línea se anima con un deslizamiento suave (se puede desactivar en Configuración).

## Compilar y ejecutar

Necesitas el [SDK de .NET 10](https://dotnet.microsoft.com/download). Desde la carpeta del proyecto:

```powershell
# App con la ventana de letras
dotnet run --project src/Lyricwall.App

# Programa de pruebas en consola
dotnet run --project src/Lyricwall.Consola
```

Para generar el `Lyricwall.exe` para compartir (un solo archivo, con .NET incluido):

```powershell
powershell -ExecutionPolicy Bypass -File .\publicar.ps1
```

Queda en la carpeta `publish`.

Archivos que usa Lyricwall:

| Qué | Dónde |
|---|---|
| Configuración | `%APPDATA%\Lyricwall\configuracion.json` |
| Letras descargadas | `%LOCALAPPDATA%\Lyricwall\cache\letras` |
| Registro de diagnóstico | `%LOCALAPPDATA%\Lyricwall\lyricwall.log` |

## Estructura

```
Lyricwall.slnx               Solución que agrupa los proyectos
Directory.Build.props        Configuración común a todos los proyectos (incluida la versión)
publicar.ps1                 Genera el Lyricwall.exe para compartir
src/
  Lyricwall.Core/            Lógica sin interfaz: detección, letras, caché, configuración
  Lyricwall.Consola/         Programa de pruebas en consola (fases 1 y 2)
  Lyricwall.App/             App de escritorio (WPF): ventana de letras, bandeja y configuración
```

## Autor

Creado por **Felipe Silva** · [LinkedIn](https://www.linkedin.com/in/felipeasilvaf/)

## Licencia

[MIT](LICENSE)
