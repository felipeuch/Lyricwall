# Lyricwall

Aplicación de escritorio para Windows 11 que muestra la letra sincronizada de la
canción que está sonando, en una ventana semitransparente sobre el escritorio,
sin tener que abrir la app de música.

Gratuita, liviana y de código abierto.

## Estado

En desarrollo, por fases:

- [x] **Fase 1**: detectar la canción actual y su posición (SMTC)
- [x] **Fase 2**: obtener y parsear la letra sincronizada desde LRCLIB
- [ ] **Fase 3**: ventana transparente con la línea actual resaltada
- [ ] **Fase 4**: configuración (opacidad, fuente, posición) e icono en la bandeja del sistema,
  con opción para probar otra versión de la letra cuando la elegida no calza
- [ ] **Fase 5**: modo fondo de pantalla (detrás de los íconos)
- [ ] **Fase 6**: ejecutable e inicio automático con Windows

## Cómo funciona

1. **Detección de la canción**: usa SMTC (System Media Transport Controls), la API
   de Windows para el control de medios. Funciona con Spotify, Apple Music y otras
   apps que publiquen su reproducción en Windows.
2. **Letras**: se obtienen de [LRCLIB](https://lrclib.net), una base de datos
   pública y gratuita de letras sincronizadas en formato LRC.
3. **Visualización**: ventana sin bordes, transparente y que deja pasar los clics.

## Requisitos

- Windows 10 (versión 2004) o Windows 11
- [SDK de .NET 10](https://dotnet.microsoft.com/download) para compilar

## Compilar y ejecutar

Desde la carpeta del proyecto:

```powershell
# App con la ventana de letras
dotnet run --project src/Lyricwall.App

# Programa de pruebas en consola
dotnet run --project src/Lyricwall.Consola
```

Las letras descargadas se guardan en `%LOCALAPPDATA%\Lyricwall\cache\letras`.

## Estructura

```
Lyricwall.slnx               Solución que agrupa los proyectos
Directory.Build.props        Configuración común a todos los proyectos
src/
  Lyricwall.Core/            Lógica sin interfaz: detección, letras, caché
  Lyricwall.Consola/         Programa de pruebas en consola (fases 1 y 2)
  Lyricwall.App/             App de escritorio (WPF) con la ventana de letras
```

## Licencia

[MIT](LICENSE)
