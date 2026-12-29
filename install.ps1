# Builds MissionStart with the compiler that comes with Windows, then runs it at every sign-in.
# Needs no admin rights. Adds one folder and one shortcut, both removed by uninstall.cmd.
param([switch]$Silent)
$ErrorActionPreference = 'Stop'

$folder = Join-Path $env:LOCALAPPDATA 'MissionStart'
$exe = Join-Path $folder 'MissionStart.exe'
$link = Join-Path ([Environment]::GetFolderPath('Startup')) 'MissionStart.lnk'

$compiler = 'Framework64', 'Framework' |
    ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe" } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $compiler) { throw 'The .NET Framework 4 compiler was not found on this PC.' }

New-Item -ItemType Directory -Force $folder | Out-Null
Push-Location (Join-Path $PSScriptRoot 'src')
$pictures = Get-ChildItem parts -File | ForEach-Object { "/resource:parts\$($_.Name),$($_.Name)" }
& $compiler /nologo /target:winexe /optimize+ "/out:$exe" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /resource:tips.txt $pictures *.cs
Pop-Location
if ($LASTEXITCODE -ne 0) { throw 'The build failed. Nothing was added to start-up.' }

if (-not $Silent) { $Silent = (Read-Host 'Play a short, quiet sound with it? [Y/n]') -match '^\s*n' }
$options = if ($Silent) { 'silent' } else { 'sound' }

$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$shortcut.TargetPath = $exe
$shortcut.Arguments = $options
$shortcut.WorkingDirectory = $folder
$shortcut.Save()

# It used to be called BetterStartup. Remove that copy, or both would play.
$oldFolder = Join-Path $env:LOCALAPPDATA 'BetterStartup'
$oldLink = Join-Path ([Environment]::GetFolderPath('Startup')) 'BetterStartup.lnk'
foreach ($path in $oldLink, (Join-Path $oldFolder 'BetterStartup.exe')) {
    if (Test-Path $path) { Remove-Item $path }
}
if ((Test-Path $oldFolder) -and -not (Get-ChildItem $oldFolder -Force)) { Remove-Item $oldFolder }

Write-Host 'Installed. It will play each time you sign in. Playing it once now.'
$played = Start-Process $exe -ArgumentList $options -Wait -PassThru
if ($played.ExitCode -ne 0) { Write-Warning "It did not play properly (code $($played.ExitCode)). Run uninstall.cmd to remove it." }
