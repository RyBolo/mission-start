# Removes everything install.ps1 added.
$ErrorActionPreference = 'Stop'

$folder = Join-Path $env:LOCALAPPDATA 'BetterStartup'
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'BetterStartup.lnk'

foreach ($path in $link, (Join-Path $folder 'BetterStartup.exe'), $folder) {
    if (Test-Path $path) { Remove-Item $path }
}
Write-Host 'Removed. Nothing is left behind.'
