# betterstartup

**Sign in to Windows like you're launching a mech.**

A dark `MISSION START` screen slams in over your desktop, shows your PC's name and a random tip, then
shuts itself away. It takes about three and a half seconds. Inspired by Armored Core VI.

![A line splits into a dark see-through band. MISSION START locks in letter by letter, then hits with an orange flash and a sideways glitch. A scan line draws a pulled-apart mech part, ONLINE lights up, and the tip fades away last](docs/preview.gif)

- **Leaves nothing running.** The program ends when the animation does.
- **Stays out of your way.** Clicks and keys go straight through it.
- **Private.** It never uses the internet and saves nothing about you.
- **Easy to remove.** One small program and one shortcut. No admin rights, no changes to Windows settings.

## Install

You need Windows 10 or 11. There is nothing else to download.

1. On this page, click **Code**, then **Download ZIP**.
2. Unzip it.
3. Double-click `install.cmd`. If Windows warns you about the file, click **More info**, then **Run anyway**.
   The scripts and code are plain text, so you can read them first.
4. Press Enter to have sound, or type `n` for none.

It builds the program on your PC with the compiler that comes with Windows, then plays it once. From
then on it plays each time you sign in.

**To update,** or to change your answer about sound, download the latest ZIP and run `install.cmd` again.

> Tested on Windows 11. It has not been tried on Windows 10 yet.

## What's on the screen

**The title** changes with the time of day:

| Time | Title |
| --- | --- |
| 5am to noon | `MISSION START` |
| Noon to 6pm | `SORTIE READY` |
| 6pm to 10pm | `COMBAT READY` |
| 10pm to 5am | `NIGHT OPERATION` |

**Your PC's name** is under the title. If your Windows drive is under 10% free, the line turns amber
and says how much space is left.

**A schematic** of a mech part is on the left, one of five picked at random: a thruster, a knee motor, a
rifle, a head or a missile launcher.

![The five schematics, each pulled apart along dashed lines with numbered pieces](docs/schematics.png)

**`ONLINE`** on the right is part of the show. It does not check your internet.

**A PC tip or fact** is at the bottom. It fades away last, so you have time to read it.

**The sound** is quiet and plays in time with it all: a sweep, clicks, a thump and two beeps.

## Make it yours

Edit a file, then run `install.cmd` again to see the change. [Change it](docs/CUSTOMIZE.md) has examples.

| To change | Edit |
| --- | --- |
| Tips and facts | `src/tips.txt` |
| Titles, their hours and the disk warning | `src/Report.cs` |
| Colors, timing and layout | `src/Scene.cs` |
| The sound | `src/Sound.cs` |
| The schematics | `tools/mechs.py`, then run it with Python |

## Good to know

- It plays after you sign in, so Windows may show the desktop for a few seconds first.
- It does not play when the PC wakes from sleep.
- It plays on the main screen only.
- It does not play if **Animation effects** is off in the Windows accessibility settings.

Something not right? See [Fix a problem](docs/TROUBLESHOOTING.md). Curious about the code? See
[How it works](docs/HOW-IT-WORKS.md).

## Pause or remove it

To pause it, turn off **BetterStartup** in Task Manager, under **Startup apps**.

To remove it, double-click `uninstall.cmd`. If you no longer have that file, delete the `BetterStartup`
shortcut in `shell:startup` and the folder `%LOCALAPPDATA%\BetterStartup`.

## Credits

A fan project. Not affiliated with or endorsed by FromSoftware or Bandai Namco.
Armored Core is a trademark of its respective owner.

[MIT](LICENSE)
