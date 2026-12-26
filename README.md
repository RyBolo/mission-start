# betterstartup

A five second cockpit start-up for Windows, played when you sign in. Inspired by Armored
Core, and based on the start-up in [mission-complete](https://github.com/RyBolo/mission-complete).

![A reticle locks on while the PC's parts are checked off, MISSION START comes up, and the screen switches off to show the desktop](docs/preview.gif)

The checks are real: your user name, PC name, processor, graphics card, memory, free disk
space and network. If the disk is under 10% free, or there is no network, that line turns red.

Press any key or click to skip it.

## Not bloatware

- It plays for about five seconds, then the program ends. Nothing stays running.
- No service, no updater, no settings app, no tray icon.
- It sends nothing over the internet and saves nothing about you.
- It needs no admin rights and changes no Windows settings.
- It adds one small program and one shortcut. Uninstalling removes both.

## Install

1. Download this repository: **Code**, then **Download ZIP**.
2. Unzip it.
3. Double-click `install.cmd`.

It builds the program on your PC with the compiler that comes with Windows, then plays it
once. You can delete the download afterwards, but keep `uninstall.cmd` and `uninstall.ps1`
if you want the easy way to remove it.

## Remove

Double-click `uninstall.cmd`.

Or by hand: delete the `BetterStartup` shortcut in `shell:startup` and the folder
`%LOCALAPPDATA%\BetterStartup`.

To pause it, turn off **BetterStartup** in Task Manager, under **Startup apps**.

## Good to know

- It plays after you sign in, not before. Windows may show the desktop for a few seconds first.
- It does not play when the PC wakes from sleep.
- It covers the main screen only.
- It does not play if **Animation effects** is off in the Windows accessibility settings.

## Change it

| To change | Edit |
| --- | --- |
| Words, colors and timing | `src/Scene.cs` |
| What gets checked | `src/Checks.cs` |

Then run `install.cmd` again.

## Credits

A fan project. Not affiliated with or endorsed by FromSoftware or Bandai Namco.
Armored Core is a trademark of its respective owner.

[MIT](LICENSE)
