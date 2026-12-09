$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw "Compiler not found: $compiler"
}

& (Join-Path $root 'tools\make-icon.ps1')

$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' |
    Sort-Object Name |
    ForEach-Object { $_.FullName }

$output = Join-Path $root 'dist\QingRunEyeCare.exe'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $output) | Out-Null

$arguments = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/warn:4',
    '/codepage:65001',
    ('/win32manifest:"{0}"' -f (Join-Path $root 'src\app.manifest')),
    ('/win32icon:"{0}"' -f (Join-Path $root 'src\app.ico')),
    ('/out:"{0}"' -f $output),
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll'
) + $sourceFiles

& $compiler $arguments
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE"
}

Get-FileHash -LiteralPath $output -Algorithm SHA256 |
    Select-Object Algorithm, Hash, Path
