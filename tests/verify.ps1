$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\QingRunEyeCare.exe'
$resultDir = Join-Path $root 'test-results'
$rescuePath = Join-Path $env:LOCALAPPDATA 'QingRunEyeCare\rescue.dat'

if (-not (Test-Path -LiteralPath $exe)) {
    throw "Executable not found: $exe. Run build.ps1 first."
}

if (Get-Process QingRunEyeCare -ErrorAction SilentlyContinue) {
    throw "Close the running QingRunEyeCare instance before verification."
}

if (Test-Path -LiteralPath $rescuePath) {
    throw "A pending recovery file exists. Start QingRunEyeCare and restore colors first."
}

New-Item -ItemType Directory -Force -Path $resultDir | Out-Null
$diagnosticPath = Join-Path $resultDir 'verify-diagnostic.txt'
$selfTestPath = Join-Path $resultDir 'verify-self-test.txt'

$diagnostic = Start-Process -FilePath $exe `
    -ArgumentList @('--diagnose', '--silent', '--output', ('"' + $diagnosticPath + '"')) `
    -PassThru -Wait
$selfTest = Start-Process -FilePath $exe `
    -ArgumentList @('--self-test', '--silent', '--output', ('"' + $selfTestPath + '"')) `
    -PassThru -Wait

Get-Content -Encoding UTF8 -Raw $diagnosticPath
Get-Content -Encoding UTF8 -Raw $selfTestPath

if ($diagnostic.ExitCode -ne 0) {
    throw "Gamma diagnostic failed with exit code $($diagnostic.ExitCode)."
}
if ($selfTest.ExitCode -ne 0) {
    throw "Self-test failed with exit code $($selfTest.ExitCode)."
}
if (Test-Path -LiteralPath $rescuePath) {
    throw "Verification left a recovery file behind."
}
if (Get-Process QingRunEyeCare -ErrorAction SilentlyContinue) {
    throw "Verification left a running process behind."
}

Write-Host 'PASS: diagnostic, full self-test, process cleanup and rescue cleanup verified.'

