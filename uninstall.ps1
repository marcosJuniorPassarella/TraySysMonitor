$ErrorActionPreference = 'Continue'

$process = Get-Process TraySysMonitor -ErrorAction SilentlyContinue
if ($process) {
    $process | Stop-Process -Force
    $process | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
}

Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'TraySysMonitor' -ErrorAction SilentlyContinue
Remove-Item -Path 'HKCU:\Software\TraySysMonitor' -Recurse -Force -ErrorAction SilentlyContinue

Get-ChildItem 'HKCU:\Control Panel\NotifyIconSettings' -ErrorAction SilentlyContinue |
    Where-Object { (Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).ExecutablePath -like '*TraySysMonitor.exe' } |
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

Remove-Item -Path (Join-Path $env:LOCALAPPDATA 'TraySysMonitor') -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "TraySysMonitor removido."
