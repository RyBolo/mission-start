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
| `Tint` | The see-through band |
| `Line` | Lines, corner marks and the edges in the schematic |
| `Bright` | Bright bars, the tip, the status bar and the schematic's outlines |
| `Signal` | The flash, the scan line and the plate behind `ONLINE` |
| `ReportGrey` | Your PC's name and the labels |
| `Amber` | The disk warning |

`Dimming`, just above, is how dark the desktop gets. `0` is not at all and `1` hides it completely.

## Change the timing

The times are at the top of `src/Scene.cs`, in seconds. Names that end in `At` are when a part starts.
Names that end in `For` are how long it takes.

To give yourself one more second to read the tip, add 1 to `TipOutAt`:

```csharp
internal const double TipOutAt = 4.05, TipOutFor = 0.40;
```

- Keep the parts in order. If you move one, check the ones after it.
- `StillAt` must come after everything has arrived. From then until `LeaveAt`, the picture is not
  redrawn.
- The sound uses the same times, so it moves with the picture.
- The program always closes itself after 10 seconds, so keep the whole thing well under that.

## Move or resize things

The positions are in `src/Scene.cs`, under the times. They are for a 1920 by 1080 screen and scale to
fit yours.

- `X` is measured from the middle of the screen. Less than 0 is left, more than 0 is right.
- `Y` is measured from the top of the band. A bigger number is lower.
- `BandHeight` is how tall the band is, and `MechSize` is how big the schematic is.

## Change the sound

Open `src/Sound.cs`. `Loudness` sets the volume, from 0 to 1:

```csharp
const double Loudness = 0.30;
```

`Compose` lists every sound in order, with a note on what each one is for. Delete a line to drop that
sound. To turn all of it off, run `install.cmd` again and answer `n`.

## Change or add a schematic

This one needs [Python](https://www.python.org/downloads/) and two packages:

```
pip install numpy scipy
```

The pieces are modelled in 3D in `tools/mechs.py`. This is a complete small one:

```python
def piston(m):
    m.lathe((0, 4), (20, 4), (20, 7), (0, 7))   # a hollow sleeve
    m.lathe((32, .01), (58, .01), (58, 3), (32, 3))   # the rod, pulled out of it
    m.guide((0, 0, 20), (0, 0, 32))   # the dashed line between them
    m.bolt((0, 0, 72), r=2.4, long=8)
    m.tag((0, 7, 10), 4, -30)   # number 1
    m.tag((0, 3, 45), 4, -30)   # number 2
```

Add it to `FIGURES`, at the bottom of the file. The numbers are the angle you see it from, sideways
then downwards, and the shortest line to keep:

```python
('PISTON', piston, -42, 34, 1.0),
```

Then run it, and install:

```
python tools/mechs.py
```

| Piece | What it makes |
| --- | --- |
| `lathe` | A round part, from an outline of (distance along it, radius). It can be hollow, or a gear with `teeth` |
| `tube`, `washer`, `bolt`, `spring`, `piston` | Ready-made round parts |
| `box` | An armour block with cut corners |
| `hull` | A sharp shape around a set of points |
| `guide` | A dashed line that shows how pieces fit together |
| `tag` | The next number, with a line to its piece. One drawing can have up to nine |

`src/mechs.txt` is made by this tool, so do not edit it by hand.
