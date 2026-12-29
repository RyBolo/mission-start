# How it works

This is for anyone who wants to read or change the code.

## From install to sign-in

```mermaid
flowchart TD
    A[install.cmd] --> B[install.ps1]
    B -->|builds src with the Windows compiler| C[MissionStart.exe]
    B -->|adds a shortcut| D[Startup folder]
    E[You sign in] --> D
    D --> C
    C -->|plays for 4.45 seconds| F[Closes itself]
```

The installer makes two things on your PC:

| What | Where |
| --- | --- |
| The program | `%LOCALAPPDATA%\MissionStart\MissionStart.exe` |
| The shortcut | `MissionStart.lnk` in your Startup folder |

The shortcut passes the program one word: `sound` or `silent`.

`install.cmd` starts PowerShell with `-ExecutionPolicy Bypass`, because Windows blocks scripts by
default. It applies to that one run and changes no setting.

## The files

| File | What it does |
| --- | --- |
| `src/Program.cs` | Makes the windows, runs the clock and closes everything |
| `src/Scene.cs` | Draws the picture for any moment in time. Holds the timing, layout and colors |
| `src/Sound.cs` | Makes the sound in memory from the times in `Scene.cs` |
| `src/Report.cs` | Picks the title, checks the disk and picks a tip |
| `src/Part.cs` | Reads the mech parts, their labels and pictures |
| `src/tips.txt` | Tips and facts. Built into the program |
| `src/parts` | Pictures of each part, and `parts.txt` with their labels. Built into the program |
| `tools/bake.js` | Makes `src/parts`. Not used when installing or playing |

## What it reads

- The time, your PC's name and the free space on the Windows drive
- The size of the main screen
- The **Animation effects** switch

It does not read your files, keyboard or mouse. It has no code that uses the network, and it writes
nothing while it plays.

## The two windows

1. A plain dark one covers the main screen and dims it.
2. A second one on top holds the picture. Each of its pixels has its own transparency, so the desktop
   shows through.

Both let clicks and keys pass to whatever is behind them, never take the focus, and stay out of
Alt + Tab.

## The timeline

| Seconds | What happens |
| --- | --- |
| 0.06 | A dot shoots out into a line |
| 0.24 | The line splits and the band opens |
| 0.36 | Scrambled letters slide together, and lock from 0.50 |
| 0.44 | The scan line starts to draw the part as an x-ray. Its red-hot armour follows 0.26 later |
| 0.62 | The parts list and the whole mech appear, and the list starts to check itself off |
| 0.88 | The flash, once the title has locked. The title glitches sideways |
| 0.90 | The title block types in |
| 1.00 | The labels, then the measurements and the tip |
| 1.55 | The part cools to bare metal |
| 1.62 | `ONLINE` blinks on |
| 2.10 | Nothing moves, so nothing is redrawn |
| 3.10 | Everything but the tip flickers out |
| 3.38 | The lines snap shut around the tip |
| 4.05 | The tip fades |
| 4.45 | The program ends |

`Scene.Draw` is given a time and draws that moment. It remembers nothing from the last one. So a slow PC
drops pictures instead of playing in slow motion, and any moment can be drawn alone for a test.

## Why it was built this way

**Built on your PC, not downloaded ready-made.** You can read exactly what runs. The compiler that
comes with Windows is old, so the code has to stick to C# 5: no `$"..."` strings and no `?.`.

**A shortcut in the Startup folder, not a scheduled task or a service.** It needs no admin rights, you
can see it, and Task Manager can switch it off. The cost is that Windows may show the desktop for a few
seconds first.

**Not on the screen before sign-in.** That would mean changing how Windows boots. A mistake there can
stop a PC from starting.

**The parts are drawn ahead of time.** Shading them needs a graphics card and a browser. The program only
has to show the finished pictures.

**It can never get stuck.** A separate timer ends the program after 10 seconds, whatever else happens.

## How the parts are made

`tools/bake.js` opens the AC Parts Sheet wallpaper in a hidden Edge window and uses its own models and
shading. For each part it saves:

1. A shaded picture and an x-ray of its lines.
2. Up to eight labels and where they point.
3. The red layer that picks the part out on the whole mech, from the front and the side.

## What has been tested

On a Windows 11 PC: still frames of all ten parts at 3440 x 1440 and 1920 x 1080, one on a tall screen,
and the installer and program from start to finish.

Not tested yet: Windows 10.
