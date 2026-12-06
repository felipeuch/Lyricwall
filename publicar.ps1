# Genera Lyricwall.exe listo para compartir: un solo archivo que funciona
# sin tener .NET instalado (lo lleva incluido).
#
# Uso, desde la carpeta del proyecto:
#   powershell -ExecutionPolicy Bypass -File .\publicar.ps1
#
# (-ExecutionPolicy Bypass permite ejecutar este script aunque Windows tenga
#  bloqueados los scripts de PowerShell, que es lo normal; solo afecta a esta ejecución)
#
# El resultado queda en la carpeta "publish", que git ignora.

$ErrorActionPreference = 'Stop'

$proyecto = Join-Path $PSScriptRoot 'src\Lyricwall.App'
$salida = Join-Path $PSScriptRoot 'publish'

Write-Host 'Publicando Lyricwall (puede tardar un par de minutos la primera vez)...'

# -c Release ............................ versión optimizada, sin datos de depuración
# -r win-x64 ............................ para Windows de 64 bits
# --self-contained true ................. incluye .NET dentro del .exe
# PublishSingleFile ..................... todo en un solo archivo
# IncludeNativeLibrariesForSelfExtract .. incluye también las bibliotecas nativas de WPF
# EnableCompressionInSingleFile ......... comprime el contenido para que pese menos
# DebugType=none ........................ sin archivos .pdb de depuración
dotnet publish $proyecto `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -o $salida

if ($LASTEXITCODE -ne 0) {
    throw 'La publicación falló. Revisa los mensajes de arriba.'
}

$exe = Join-Path $salida 'Lyricwall.exe'
$megas = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host ''
Write-Host "Listo: $exe ($megas MB)"
