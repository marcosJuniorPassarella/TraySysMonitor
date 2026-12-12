$ErrorActionPreference = 'Continue'
$failed = $false
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$installDir = Join-Path $env:LOCALAPPDATA 'TraySysMonitor'

$process = Get-Process TraySysMonitor -ErrorAction SilentlyContinue
if ($process) {
    $process | Stop-Process -Force
    $process | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
}
if (Get-Process TraySysMonitor -ErrorAction SilentlyContinue) {
    Write-Warning "Não foi possível encerrar o TraySysMonitor."
    $failed = $true
}

Remove-ItemProperty -Path $runKey -Name 'TraySysMonitor' -ErrorAction SilentlyContinue
if ((Get-ItemProperty $runKey -ErrorAction SilentlyContinue).TraySysMonitor) {
    Write-Warning "Não foi possível remover a inicialização automática."
    $failed = $true
}

Remove-Item -Path 'HKCU:\Software\TraySysMonitor' -Recurse -Force -ErrorAction SilentlyContinue

Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' -ErrorAction SilentlyContinue |
    Where-Object { (Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).ExecutablePath -like '*TraySysMonitor.exe' } |
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

Remove-Item -Path $installDir -Recurse -Force -ErrorAction SilentlyContinue
if (Test-Path $installDir) {
    Write-Warning "Não foi possível remover $installDir."
    $failed = $true
}

if ($failed) {
    Write-Host "Remoção incompleta. Feche o app e tente novamente."
    exit 1
}

Write-Host "TraySysMonitor removido."
