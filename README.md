# betterstartup

A see-through `MISSION START` that comes up over your Windows desktop when you sign in, then
shuts itself away. It takes about three and a half seconds. Inspired by Armored Core VI.

![A dot shoots out into a line, the line splits into a see-through band, MISSION START locks in letter by letter, a scan line draws a mech part pulled into its pieces, and the tip fades away last](docs/preview.gif)

The title depends on the time:

| Time | Title |
| --- | --- |
| 5am to noon | `MISSION START` |
| Noon to 6pm | `SORTIE READY` |
| 6pm to 10pm | `COMBAT READY` |
| 10pm to 5am | `NIGHT OPERATION` |

Quiet sounds play in time with it: a sweep, clicks, a thump and two beeps. You can say no to the sound when you install.

On the left, a part of a mech is drawn pulled apart and numbered, as in a service manual. It is one
of five, picked at random: a thruster, a knee motor, a rifle, a head or a missile launcher.

On the right, the status goes from `STARTING` to `ONLINE`. That is part of the show: it does not
check your internet.

The small line under the title shows your PC's name. If your Windows drive is under 10% free, it
turns amber and says how much space is left.

At the bottom is a random PC tip or fact. It fades away last, so you have time to read it.

Your mouse and keyboard keep working while it plays. Clicks go straight through it.

## Not bloatware

- The program ends when the animation does. Nothing stays running.
- No service, no updater, no settings app, no tray icon.
- It never uses the internet and saves nothing about you.
- It needs no admin rights and changes no Windows settings.
- It adds one small program and one shortcut. Uninstalling removes both.

## Install

1. Download this repository: **Code**, then **Download ZIP**.
2. Unzip it.
3. Double-click `install.cmd`.

4. Answer the question about sound: press Enter for yes, or type `n` for no.

It builds the program on your PC with the compiler that comes with Windows, then plays it
once. Keep `uninstall.cmd` and `uninstall.ps1` if you want the easy way to remove it. You can
delete the rest of the download.

## Remove

Double-click `uninstall.cmd`.

Or by hand: delete the `BetterStartup` shortcut in `shell:startup` and the folder
`%LOCALAPPDATA%\BetterStartup`.

To pause it, turn off **BetterStartup** in Task Manager, under **Startup apps**.

## Good to know

- It plays after you sign in, not before. Windows may show the desktop for a few seconds first.
- It does not play when the PC wakes from sleep.
- It plays on the main screen only.
- To turn the sound on or off later, run `install.cmd` again and change your answer.
- It does not play if **Animation effects** is off in the Windows accessibility settings.

## Change it

| To change | Edit |
| --- | --- |
| Titles and their hours | `src/Report.cs` |
| Colors and timing | `src/Scene.cs` |
| The sound | `src/Sound.cs` |
| Tips and facts, one a line | `src/tips.txt` |
| The mech drawings | `tools/mechs.py`, then run it with Python |
| The disk warning | `src/Report.cs` |

Then run `install.cmd` again.

## Credits

A fan project. Not affiliated with or endorsed by FromSoftware or Bandai Namco.
Armored Core is a trademark of its respective owner.

[MIT](LICENSE)
