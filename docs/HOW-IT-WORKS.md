# How it works

This is for anyone who wants to read or change the code.

## From install to sign-in

```mermaid
flowchart TD
    A[install.cmd] --> B[install.ps1]
    B -->|builds src with the Windows compiler| C[BetterStartup.exe]
    B -->|adds a shortcut| D[Startup folder]
    E[You sign in] --> D
    D --> C
    C -->|plays for 3.45 seconds| F[Closes itself]
```

The installer makes two things on your PC:

| What | Where |
| --- | --- |
| The program | `%LOCALAPPDATA%\BetterStartup\BetterStartup.exe` |
| The shortcut | `BetterStartup.lnk` in your Startup folder |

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
| `src/Schematic.cs` | Reads the drawings and traces them stroke by stroke |
| `src/tips.txt` | Tips and facts. Built into the program |
| `src/mechs.txt` | The drawings, as lists of lines. Built into the program |
| `tools/mechs.py` | Makes `mechs.txt`. Not used when installing or playing |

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
| 0.44 | The scan line starts to draw the schematic |
| 0.80 | The PC's name types in, then the tip at 0.90 |
| 0.84 | The flash, once the title has locked |
| 1.34 | `ONLINE` blinks on |
| 1.66 | Nothing moves, so nothing is redrawn |
| 2.20 | Everything but the tip flickers out |
| 2.48 | The lines snap shut around the tip |
| 3.05 | The tip fades |
| 3.45 | The program ends |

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

**The schematics are drawn ahead of time.** Working out which lines are hidden takes seconds. The
program only has to draw the finished lines.

**It can never get stuck.** A separate timer ends the program after 10 seconds, whatever else happens.

## How a schematic is made

`tools/mechs.py` does this for each drawing:

1. Builds every piece as a 3D shape.
2. Turns it to the angle you see it from.
3. Works out which surface is in front at each point.
4. Keeps the outlines, sharp edges and details that nothing hides.
5. Joins them into long strokes and adds the numbers.

## What has been tested

On Linux, with Mono:

- The drawing code, at 1080p, 4K and on a tall screen, on dark and white backgrounds
- The whole program from start to finish, with the Windows drawing calls replaced by stand-ins
- That it exits by itself, with and without sound, and with no speakers
- That `install.ps1` has no syntax errors

Not tested yet: anything on a real Windows PC. That includes the installer, the see-through windows,
clicks passing through and how the sound plays.
