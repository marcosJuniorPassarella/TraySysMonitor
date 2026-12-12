$ErrorActionPreference = 'Stop'

$source = Join-Path $PSScriptRoot 'bin\TraySysMonitor.exe'
if (-not (Test-Path $source)) {
    throw "Compile primeiro com build.ps1. Não encontrado: $source"
}

$destDir = Join-Path $env:LOCALAPPDATA 'TraySysMonitor'
$destExe = Join-Path $destDir 'TraySysMonitor.exe'

# Uma instância antiga impediria a nova de subir (mutex) e manteria o exe em uso.
$old = Get-Process TraySysMonitor -ErrorAction SilentlyContinue
if ($old) {
    $old | Stop-Process -Force
    $old | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
}

New-Item -ItemType Directory -Force -Path $destDir | Out-Null
Copy-Item $source $destExe -Force

$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
Set-ItemProperty -Path $runKey -Name 'TraySysMonitor' -Value ('"' + $destExe + '"')

$process = Start-Process -FilePath $destExe -PassThru
Start-Sleep -Seconds 2
if ($process.HasExited) {
    throw "O TraySysMonitor encerrou logo após iniciar. Veja $destDir\error.log"
}

# Promove o ícone para a área visível da barra de tarefas (Windows 11 esconde novos ícones).
$notifySettings = 'HKCU:\Control Panel\NotifyIconSettings'
$promoted = $false
if (Test-Path $notifySettings) {
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $deadline -and -not $promoted) {
        $entry = Get-ChildItem $notifySettings -ErrorAction SilentlyContinue |
            Where-Object { (Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).ExecutablePath -eq $destExe } |
            Select-Object -First 1
        if ($entry) {
            Set-ItemProperty $entry.PSPath -Name IsPromoted -Value 1 -Type DWord
            $promoted = $true
        } else {
            Start-Sleep -Milliseconds 500
        }
    }
}

Write-Host "Instalado em: $destExe"
Write-Host "Inicialização automática: $runKey\TraySysMonitor"
if ($promoted) {
    Write-Host "Ícone promovido na barra de tarefas."
} elseif (-not (Test-Path $notifySettings)) {
    Write-Host "Ative o ícone em Configurações > Personalização > Barra de tarefas > Selecionar quais ícones aparecem na barra de tarefas."
} else {
    Write-Warning "Não consegui promover o ícone. Ative em Configurações > Personalização > Barra de tarefas > Ícones da bandeja do sistema."
}
