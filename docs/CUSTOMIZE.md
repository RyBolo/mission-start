# Change it

For every change here:

1. Edit the file in your copy of this repository, in Notepad or any editor.
2. Run `install.cmd`. It rebuilds the program and plays it, so you see the change at once.

If you make a mistake in a `.cs` file, the build stops and names the file and line. The version you
already had stays installed.

## Add a tip or fact

Open `src/tips.txt` and add a line:

```
Win + D: show the desktop
```

- One tip a line. Capital letters are added for you.
- Keep it to about six words. There are only about two seconds to read it.
- Lines that start with `#` are ignored.

## Change the titles

Open `src/Report.cs` and find `Title`. Hours are 0 to 23:

```csharp
if (hour < 5 || hour >= 22) return "NIGHT OPERATION";
if (hour < 12) return "MISSION START";
if (hour < 18) return "SORTIE READY";
return "COMBAT READY";
```

The first line that fits wins. A long title shrinks to fit.

## Change when the disk warning shows

Open `src/Report.cs`. `0.10` means under 10% free:

```csharp
const double LowDiskShare = 0.10;
```

## Change the colors

Open `src/Scene.cs`. Each color is red, green and blue, from 0 to 255. Where there are four numbers,
the first is how solid it is: 0 is invisible, 255 is solid.

| Name | What it colors |
| --- | --- |
| `Night` | The dimming over the desktop |
| `Paper` | The sheet. `PaperAlpha` is how solid it is |
| `Ink` | Words and lines, in different strengths |
| `Signal` | The one red: the flash, the scan line, the picked part and `ONLINE` |
| `Amber` | The disk warning |

`Dimming`, just above, is how dark the desktop gets. `0` is not at all and `1` hides it completely.

## Change the timing

The times are at the top of `src/Scene.cs`, in seconds. Names that end in `At` are when a part starts.
Names that end in `For` are how long it takes.

To give yourself one more second to read the tip, add 1 to `TipOutAt`:

```csharp
internal const double TipOutAt = 5.05, TipOutFor = 0.40;
```

- Keep the parts in order. If you move one, check the ones after it.
- `StillAt` must come after everything has arrived. From then until `LeaveAt`, the picture is not
  redrawn.
- The sound uses the same times, so it moves with the picture.
- The program always closes itself after 10 seconds, so keep the whole thing well under that.

## Move or resize things

The positions are in `src/Scene.cs`, under the times. They are for a 1920 by 1080 screen and scale to
fit yours. Wider screens give the extra room to the drawings.

- `x` is measured from the middle of the screen. Less than 0 is left, more than 0 is right.
- `y` is measured from the top of the band. A bigger number is lower.
- `BandHeight` is how tall the sheet is, and `partWide` is how much room the part on the left gets.

## Change the sound

Open `src/Sound.cs`. `Loudness` sets the volume, from 0 to 1:

```csharp
const double Loudness = 0.30;
```

`Compose` lists every sound in order, with a note on what each one is for. Delete a line to drop that
sound. To turn all of it off, run `install.cmd` again and answer `n`.

## Change the mech parts

The pictures come from the AC Parts Sheet wallpaper. Change a model there, then run this with
[Node](https://nodejs.org/) and install again:

```
node tools/bake.js C:\path\to\ac-partsheet\index.html
```

The angle and label side of each part are in `SHOTS`, near the top of `tools/bake.js`. `src/parts` is made
by this tool, so do not edit it by hand. The total mass is typed into `src/Scene.cs`.
