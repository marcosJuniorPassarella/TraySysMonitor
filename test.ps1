$ErrorActionPreference = 'Stop'

& (Join-Path $PSScriptRoot 'build.ps1') -Preview

$exe = Join-Path $PSScriptRoot 'bin\preview\TraySysMonitor.exe'
$dir = Join-Path $env:TEMP 'TraySysMonitor-preview'
Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
Start-Process -FilePath $exe -ArgumentList '--dump-icons' -Wait

Add-Type -AssemblyName System.Drawing

function Compare-Bitmaps([string]$pathA, [string]$pathB) {
    $a = [System.Drawing.Bitmap]::FromFile($pathA)
    $b = [System.Drawing.Bitmap]::FromFile($pathB)
    try {
        if ($a.Width -ne $b.Width -or $a.Height -ne $b.Height) { return $false }
        for ($y = 0; $y -lt $a.Height; $y++) {
            for ($x = 0; $x -lt $a.Width; $x++) {
                if ($a.GetPixel($x, $y).ToArgb() -ne $b.GetPixel($x, $y).ToArgb()) { return $false }
            }
        }
        return $true
    } finally {
        $a.Dispose(); $b.Dispose()
    }
}

$count = @(Get-ChildItem $dir -Filter *.png).Count
if ($count -ne 72) {
    throw "Esperava 72 ícones de preview, encontrei $count."
}

# CPU 100% deve ser desenhado como 99 (nunca '-0').
if (-not (Compare-Bitmaps "$dir\cpu-16-cpu100-t100.png" "$dir\cpu-16-cpu99-t100.png")) {
    throw "Regressão: CPU 100% difere de CPU 99% no ícone."
}
# Temperatura 100 deve ser limitada a 99.
if (-not (Compare-Bitmaps "$dir\temp-16-cpu100-t100.png" "$dir\temp-16-cpu100-t99.png")) {
    throw "Regressão: temperatura 100 difere de 99 no ícone."
}
# Sem temperatura deve mostrar '--' e diferir de 0 °C.
if (Compare-Bitmaps "$dir\temp-16-cpu0-t-1.png" "$dir\temp-16-cpu0-t0.png") {
    throw "Regressão: estado sem temperatura igual a 0 °C."
}

Write-Host "OK: $count ícones gerados; clamps de 100 e fallback '--' verificados."
