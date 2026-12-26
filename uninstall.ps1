# Removes everything install.ps1 added.
$ErrorActionPreference = 'Stop'

$folder = Join-Path $env:LOCALAPPDATA 'MissionStart'
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'MissionStart.lnk'

foreach ($path in $link, (Join-Path $folder 'MissionStart.exe'), $folder) {
    if (Test-Path $path) { Remove-Item $path }
}
Write-Host 'Removed. Nothing is left behind.'
