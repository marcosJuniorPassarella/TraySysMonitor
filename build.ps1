param([switch]$Preview, [switch]$Symbols)

$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
    throw "Compilador C# do .NET Framework não encontrado."
}

$root = $PSScriptRoot
$outDir = if ($Preview) { Join-Path $root 'bin\preview' } else { Join-Path $root 'bin' }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/codepage:65001',
    "/win32manifest:$root\app.manifest",
    "/out:$outDir\TraySysMonitor.exe",
    '/reference:System.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Management.dll',
    "$root\TraySysMonitor.cs",
    "$root\AssemblyInfo.cs"
)
if ($Symbols) {
    $cscArgs += '/debug:pdbonly'
} else {
    $cscArgs += '/debug-'
}
if ($Preview) {
    $cscArgs += '/define:ICON_PREVIEW'
}

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Falha na compilação (csc exit code $LASTEXITCODE)"
}

Write-Host "OK: $outDir\TraySysMonitor.exe"
