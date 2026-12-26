# Builds BetterStartup with the compiler that comes with Windows, then runs it at every sign-in.
# Needs no admin rights. Adds one folder and one shortcut, both removed by uninstall.cmd.
param([switch]$Silent)
$ErrorActionPreference = 'Stop'

$folder = Join-Path $env:LOCALAPPDATA 'BetterStartup'
$exe = Join-Path $folder 'BetterStartup.exe'
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'BetterStartup.lnk'

$compiler = 'Framework64', 'Framework' |
    ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe" } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $compiler) { throw 'The .NET Framework 4 compiler was not found on this PC.' }

New-Item -ItemType Directory -Force $folder | Out-Null
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter *.cs | ForEach-Object { $_.FullName }
& $compiler /nologo /target:winexe /optimize+ "/out:$exe" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'The build failed. Nothing was added to start-up.' }

if (-not $Silent) { $Silent = (Read-Host 'Play a short, quiet sound with it? [Y/n]') -match '^\s*n' }
$options = if ($Silent) { 'silent' } else { 'sound' }

$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$shortcut.TargetPath = $exe
$shortcut.Arguments = $options
$shortcut.WorkingDirectory = $folder
$shortcut.Save()

Write-Host 'Installed. It will play each time you sign in. Playing it once now.'
$played = Start-Process $exe -ArgumentList $options -Wait -PassThru
if ($played.ExitCode -ne 0) { Write-Warning "It did not play properly (code $($played.ExitCode)). Run uninstall.cmd to remove it." }
