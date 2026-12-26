using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BetterStartup
{
    /// <summary>
    /// Draws the see-through band across the middle of the screen at any moment:
    /// a line shoots out and splits into the band, the title locks in, then all of it closes up, the tip last.
    /// </summary>
    public sealed class Scene : IDisposable
    {
        // All times are in seconds. Each part starts as the one before it lands.
        // Sound uses these too.
        internal const double ShootAt = 0.06, ShootFor = 0.22;    // a dot shoots out into a line
        internal const double SplitAt = 0.24, SplitFor = 0.24;    // the line splits and the band opens
        internal const double TitleAt = 0.36, TitleFor = 0.46;    // the letters slide together
        internal const double LockAt = 0.50, LockEach = 0.026;    // and lock from left to right
        internal const double FlashAt = 0.84, FlashFor = 0.26;  // the title hits and glitches sideways
        internal const double FrameAt = 0.74, FrameFor = 0.18;    // corner marks and the rule
        internal const double TraceAt = 0.44, TraceFor = 0.80;    // the scan line draws the mech
        internal const double GaugeAt = 0.55, OnlineAt = 1.34;
        internal const double ReportAt = 0.80, ReportFor = 0.26;
        internal const double TipAt = 0.90, TipFor = 0.30;
        internal const double StillAt = 1.66;
        internal const double LeaveAt = 2.20, LeaveFor = 0.32;    // everything but the tip flickers out
        internal const double ShutAt = 2.48, ShutFor = 0.24;      // the lines snap shut around the tip
        internal const double TipOutAt = 3.05, TipOutFor = 0.40;

        public const double Length = TipOutAt + TipOutFor;

        /// <summary>How dark the desktop behind gets, from 0 to 1.</summary>
        public const double Dimming = 0.45;

        // Where things sit, on a 1920 by 1080 screen: x from the middle, y from the top of the band.
        // Uneven on purpose, so it reads as a cockpit and not a poster.
        const float BandHeight = 610;
        const float TitleX = -462, TitleY = 178, TitleWide = 1330;
        const float MechX = -700, MechY = 52, MechSize = 2.2f;
        const float ReportX = -462, ReportY = 322;
        const float TipX = -330, TipY = 546;
        const float StatusX = 705, StatusY = 392;

        public static readonly Color Night = Color.FromArgb(4, 5, 7);
        static readonly Color Tint = Color.FromArgb(200, 11, 13, 16);
        static readonly Color Line = Color.FromArgb(150, 162, 172);
        static readonly Color Bright = Color.FromArgb(236, 241, 245);
        static readonly Color Signal = Color.FromArgb(255, 74, 28); // only for the flash, the scan line and ONLINE
        static readonly Color ReportGrey = Color.FromArgb(182, 192, 200);
        static readonly Color Amber = Color.FromArgb(255, 190, 80);

        public readonly int Width, Height;
        readonly float u; // one pixel on a 1920 by 1080 screen
        readonly Words report, tip, figure, system, starting, online;
        readonly Words[] letters, scramble;
        readonly float titleLeft, titleRight;
        readonly int reportLength, tipLength;
        readonly Report said;
        readonly Schematic schematic;

        public Scene(int screenWidth, int screenHeight, string words, Report said, string tipText, Schematic schematic)
        {
            u = Math.Min(screenWidth / 1920f, screenHeight / 1080f);
            Width = screenWidth;
            Height = (int)(BandHeight * u);

            // The words never change, so they are drawn once and only faded after that.
            this.said = said;
            reportLength = said.Text.Length;
            tipLength = tipText.Length;
            titleLeft = Width / 2f + TitleX * u;
            letters = Letters(words, 210 * u, 9 * u, Color.White, titleLeft, TitleY * u, out titleRight);
            const string Others = "AEHKNRXZ047<>/#";
            scramble = new Words[Others.Length];
            for (int i = 0; i < scramble.Length; i++) scramble[i] = Draw(Others.Substring(i, 1), 210 * u, 0, Line, 0, TitleY * u, true);
            report = Draw(said.Text, 27 * u, 7 * u, said.IsWarning ? Amber : ReportGrey, Width / 2f + ReportX * u, ReportY * u, false, true);
            tip = Draw(tipText, 27 * u, 6 * u, Bright, Width / 2f + TipX * u, TipY * u, false, true);
            this.schematic = schematic;
            figure = Draw("FIG. " + schematic.Name, 19 * u, 6 * u, ReportGrey, Width / 2f + (MechX - 205) * u, 560 * u, false, true);
            system = Draw("MAIN SYSTEM", 21 * u, 7 * u, ReportGrey, Width / 2f + StatusX * u, StatusY * u, false);
            starting = Draw("STARTING", 34 * u, 7 * u, ReportGrey, Width / 2f + StatusX * u, (StatusY + 88) * u, false);
            online = Draw("ONLINE", 66 * u, 9 * u, Night, Width / 2f + StatusX * u, (StatusY + 88) * u, true);
        }

        /// <summary>How far the desktop is dimmed, from 0 to 1.</summary>
        public static double Open(double t)
        {
            return Ease(Part(t, 0.1, 0.4)) * (1 - Ease(Part(t, ShutAt, 0.4)));
        }

        /// <summary>Whether everything is on screen and nothing moves.</summary>
        public static bool IsStill(double t) { return t >= StillAt && t < LeaveAt; }

        public void Draw(Graphics g, double t)
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float line = TitleY * u; // it opens from where the title will be
            double split = Snap(Part(t, SplitAt, SplitFor)), shut = Snap(Part(t, ShutAt, ShutFor)), gone = Ease(Part(t, TipOutAt, TipOutFor));

            // The band opens from the middle line, and at the end shuts onto the tip.
            // At the end everything gathers around the tip, which is not in the middle.
            float middle = Between(Width / 2f, tip.Place.X + tip.Place.Width / 2f, shut);
            float around = tip.Place.Width / 2f + 220 * u;
            float tipTop = tip.Place.Y - 4 * u, tipBottom = tip.Place.Bottom + 4 * u;
            float top = Between(Between(line, 8 * u, split), tipTop, shut);
            float bottom = Between(Between(line, Height - 8 * u, split), tipBottom, shut);
            Color tint = Color.FromArgb((int)(Tint.A + 55 * shut), Tint);
            if (bottom - top > 1)
                FillAcross(g, Fade(tint, split * (1 - gone)), middle - Between(Width / 2f, around, shut), top, 2 * Between(Width / 2f, around, shut), bottom - top, 0.05f + 0.15f * (float)shut);

            // The lines: a dot, then a streak, then the two edges.
            double shoot = Snap(Part(t, ShootAt, ShootFor)), leave = Part(t, TipOutAt, 0.24);
            float reach = Between(Between(4 * u, 940 * u, shoot), around, shut) * (float)(1 - leave * leave * leave);
            double thick = 1 + 3 * (1 - Part(t, ShootAt, 0.34));
            if (reach >= 1)
            {
                float bar = Between(reach, 100 * u, Snap(Part(t, SplitAt - 0.04, 0.3))) * (float)(1 - 0.4 * shut) * (float)(1 - leave);
                foreach (float y in new[] { top, bottom })
                {
                    // The bright bars slide apart: one ends up left of the middle, one right.
                    float barAt = middle + (y == top ? -330 : 420) * u * (float)(split * (1 - shut));
                    FillAcross(g, Line, middle - reach, y - (float)thick * u, reach * 2, 2 * (float)thick * u, 0.3f);
                    if (bar >= 1)
                        using (Brush brush = new SolidBrush(Bright)) g.FillRectangle(brush, barAt - bar, y - 2.5f * u, bar * 2, 5 * u);
                }
            }

            DrawTitle(g, t);

            double shown = Flicker(t, 0);
            double frame = Snap(Part(t, FrameAt, FrameFor));
            if (frame > 0 && shown > 0)
            {
                float away = (float)(130 * (1 - frame)) * u, center = Width / 2f;
                using (Pen pen = new Pen(Fade(Line, frame * shown), 2.5f * u))
                {
                    Corner(g, pen, center - 500 * u - away, 50 * u, 60 * u, 40 * u);
                    Corner(g, pen, center + 912 * u + away, 46 * u, -110 * u, 60 * u);
                    Corner(g, pen, center - 420 * u - away, 578 * u, 44 * u, -30 * u);
                    Corner(g, pen, center + 912 * u + away, 566 * u, -70 * u, -44 * u);
                }
                using (Brush brush = new SolidBrush(Fade(Line, shown * 0.4)))
                    g.FillRectangle(brush, center + ReportX * u, 282 * u, 1010 * u * (float)frame, Math.Max(1, 1.5f * u));
                // Tick marks along the rule, every fifth one longer.
                using (Brush brush = new SolidBrush(Fade(Line, shown * 0.7)))
                    for (int i = 0; i <= (int)(50 * frame); i++)
                        g.FillRectangle(brush, center + (ReportX + i * 20.2f) * u, 282 * u, Math.Max(1, 1.5f * u), (i % 5 == 0 ? 12 : 6) * u);
            }

            Type(g, report, reportLength, Part(t, ReportAt, ReportFor), Flicker(t, 3), said.IsWarning ? Amber : ReportGrey);
            DrawSchematic(g, Part(t, TraceAt, TraceFor), Flicker(t, 5));
            DrawStatus(g, t, Flicker(t, 7));
            Type(g, tip, tipLength, Part(t, TipAt, TipFor), 1 - gone, Bright);
        }

        /// <summary>The letters rush in from wide apart, each flickering through others until it locks. Then the title hits.</summary>
        void DrawTitle(Graphics g, double t)
        {
            if (t < TitleAt) return;
            float spread = (float)(0.55 * (1 - Snap(Part(t, TitleAt, TitleFor))));
            double seen = Ease(Part(t, TitleAt, 0.12));

            double flash = t < FlashAt ? 0 : 1 - Ease(Part(t, FlashAt, FlashFor));
            if (flash > 0)
                using (Brush brush = new SolidBrush(Fade(Signal, flash * 0.9)))
                    g.FillRectangle(brush, titleLeft - 14 * u, (TitleY - 84) * u, titleRight - titleLeft + 28 * u, 168 * u);
            if (t >= FlashAt && t < FlashAt + 0.18)
            {
                Glitch(g, t);
                return;
            }

            for (int i = 0; i < letters.Length; i++)
            {
                if (letters[i] == null) continue; // a space
                float center = letters[i].Place.X + letters[i].Place.Width / 2f;
                float shift = (center - (titleLeft + titleRight) / 2) * spread;
                if (t >= LockAt + i * LockEach)
                {
                    Paste(g, letters[i], Flicker(t, 11 + i), shift);
                    continue;
                }
                Words other = scramble[(int)(Scatter(i, (int)(t * 26)) * scramble.Length)];
                Paste(g, other, seen * 0.65, center + shift);
            }
        }

        /// <summary>The title cut into strips that jump sideways, less each time, until they line up.</summary>
        void Glitch(Graphics g, double t)
        {
            const int Strips = 6;
            const float Tall = 176;
            int beat = (int)((t - FlashAt) / 0.045);
            float reach = 90 * u * (float)(1 - (t - FlashAt) / 0.18);
            for (int strip = 0; strip < Strips; strip++)
            {
                float shift = (float)(Scatter(strip, beat + 1) * 2 - 1) * reach;
                GraphicsState before = g.Save();
                g.SetClip(new RectangleF(0, (TitleY - Tall / 2 + strip * Tall / Strips) * u, Width, Tall / Strips * u), CombineMode.Intersect);
                foreach (Words letter in letters) if (letter != null) Paste(g, letter, 1, shift);
                g.Restore(before);
            }
        }

        /// <summary>How much shows as the parts cut out: on, off, on, off, each part to its own beat.</summary>
        static double Flicker(double t, int part)
        {
            double at = Part(t, LeaveAt + Scatter(part, 1) * 0.1, LeaveFor - 0.1);
            if (at <= 0) return 1;
            if (at >= 1) return 0;
            return at < 0.2 ? 0.25 : at < 0.45 ? 0.9 : at < 0.65 ? 0.1 : 0.5;
        }

        /// <summary>Words appearing a letter at a time behind a block cursor.</summary>
        void Type(Graphics g, Words words, int length, double typed, double shown, Color color)
        {
            if (typed <= 0 || shown <= 0) return;
            if (typed >= 1)
            {
                Paste(g, words, shown);
                return;
            }
            float edge = 12 * u, inside = words.Place.Width - 2 * edge;
            float to = edge + inside * (float)(Math.Floor(typed * length) / length);
            GraphicsState before = g.Save();
            g.SetClip(new RectangleF(words.Place.X, words.Place.Y, to, words.Place.Height), CombineMode.Intersect);
            Paste(g, words, shown);
            g.Restore(before);
            using (Brush brush = new SolidBrush(Fade(color, shown)))
                g.FillRectangle(brush, words.Place.X + to, words.Place.Y + edge - 2 * u, 11 * u, words.Place.Height - 2 * edge + 4 * u);
        }

        /// <summary>The drawing on the left, on a faint measuring frame. A scan line passes down and draws it.</summary>
        void DrawSchematic(Graphics g, double traced, double shown)
        {
            if (traced <= 0 || shown <= 0) return;
            float x = Width / 2f + MechX * u, y = MechY * u, size = MechSize * u, half = 107 * size;
            using (Pen faint = new Pen(Fade(Line, shown * 0.25), Math.Max(1, u)))
            using (Pen fine = new Pen(Fade(Line, shown * 0.5), Math.Max(0.7f, 0.8f * u)))
            using (Pen edge = new Pen(Fade(Line, shown * 0.9), Math.Max(0.8f, 1.1f * u)))
            using (Pen main = new Pen(Fade(Bright, shown), 2.5f * u))
            {
                faint.DashPattern = new[] { 8f, 5f };
                g.DrawLine(faint, x, y - 12 * u, x, y + 208 * size);
                g.DrawLine(faint, x - half, y + 100 * size, x + half, y + 100 * size);
                main.LineJoin = edge.LineJoin = fine.LineJoin = LineJoin.Bevel;
                Pen[] pens = { main, edge, fine };
                float scan = (float)traced * 212;
                foreach (Schematic.Stroke stroke in schematic.Strokes)
                {
                    float at = stroke.Points[0].Y;
                    if (at > scan) continue;
                    // Each stroke is drawn in the moment after the scan line passes it.
                    PointF[] points = Schematic.Traced(stroke.Points, traced >= 1 ? 1 : (scan - at) / 16);
                    if (points.Length < 2) continue;
                    points = Array.ConvertAll(points, delegate(PointF p) { return new PointF(x + p.X * size, y + p.Y * size); });
                    g.DrawLines(pens[stroke.Weight], points);
                }
                if (traced < 1)
                {
                    float at = y + scan * size;
                    using (LinearGradientBrush trail = new LinearGradientBrush(new RectangleF(x - half, at - 71 * u, half * 2, 72 * u), Color.FromArgb(0, Signal), Color.FromArgb(80, Signal), 90f))
                        g.FillRectangle(trail, x - half, at - 70 * u, half * 2, 70 * u);
                    FillAcross(g, Signal, x - half * 1.05f, at - 1.5f * u, half * 2.1f, 3 * u, 0.15f);
                }
            }
            Type(g, figure, 12, traced * 2, shown, Line);
        }

        /// <summary>The status on the right: a gauge fills, then STARTING turns to ONLINE.</summary>
        void DrawStatus(Graphics g, double t, double shown)
        {
            if (t < GaugeAt || shown <= 0) return;
            // Two blinks, then it stays.
            double since = t - OnlineAt;
            bool isUp = since >= 0;
            bool isDark = isUp && since < 0.24 && (int)(since / 0.06) % 2 == 1;
            double flash = isUp ? 1 - Ease(since / 0.3) : 0;
            double filled = Part(t, GaugeAt + 0.1, OnlineAt - GaugeAt - 0.14);
            float x = Width / 2f + StatusX * u, wide = 300 * u;
            const int Cells = 30;

            Type(g, system, 11, Part(t, GaugeAt, 0.16), shown * 0.7, Line);
            for (int i = 0; i < Cells; i++)
            {
                bool isLit = filled * Cells >= i + 1;
                Color color = isLit ? (isUp ? Bright : Line) : Fade(Line, 0.2);
                using (Brush brush = new SolidBrush(Fade(color, shown)))
                    g.FillRectangle(brush, x - wide / 2 + i * wide / Cells, (StatusY + 28) * u, wide / Cells - 4 * u, 14 * u);
            }
            if (isUp && !isDark)
            {
                // ONLINE sits on a solid plate with two corners cut off.
                float left = x - wide / 2, right = x + wide / 2 - 4 * u, top = (StatusY + 54) * u, bottom = (StatusY + 122) * u, cut = 18 * u;
                PointF[] plate = { new PointF(left + cut, top), new PointF(right, top), new PointF(right, bottom - cut),
                    new PointF(right - cut, bottom), new PointF(left, bottom), new PointF(left, top + cut) };
                using (Brush brush = new SolidBrush(Fade(Signal, shown))) g.FillPolygon(brush, plate);
                using (Brush brush = new SolidBrush(Fade(Color.White, shown * flash * 0.7))) g.FillPolygon(brush, plate);
            }
            if (!isUp) Type(g, starting, 8, Part(t, GaugeAt + 0.1, 0.16), shown * 0.7, Line);
            else if (!isDark) Paste(g, online, shown);
        }

        /// <summary>The same as Draw, with a picture for each letter and null for a space.</summary>
        Words[] Letters(string text, float size, float gap, Color color, float left, float centerY, out float right)
        {
            float[] at = new float[text.Length];
            float total = 0;
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics measure = Graphics.FromImage(one))
            using (FontFamily family = Family(true))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                for (int pass = 0; pass < 2; pass++)
                {
                    total = 0;
                    using (Font font = new Font(family, size, Style(family, true), GraphicsUnit.Pixel))
                        for (int i = 0; i < text.Length; i++)
                        {
                            float wide = measure.MeasureString(text.Substring(i, 1), font, 100000, format).Width;
                            at[i] = total + wide / 2;
                            total += wide + gap;
                        }
                    total -= gap;
                    float fit = TitleWide * u / total;
                    if (fit >= 1) break;
                    size *= fit;
                    gap *= fit;
                }
            }
            Words[] made = new Words[text.Length];
            for (int i = 0; i < text.Length; i++)
                if (text[i] != ' ') made[i] = Draw(text.Substring(i, 1), size, 0, color, left + at[i], centerY, true);
            right = left + total;
            return made;
        }

        /// <summary>Spaced-out words around a point, or starting at it, on a transparent ground.</summary>
        Words Draw(string text, float size, float gap, Color color, float x0, float centerY, bool isHeavy, bool isFromLeft = false)
        {
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics measure = Graphics.FromImage(one))
            using (FontFamily family = Family(isHeavy))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            using (Font font = new Font(family, size, Style(family, isHeavy), GraphicsUnit.Pixel))
            // Winding, because Bahnschrift's strokes overlap, and the default cuts a hole where they do.
            using (GraphicsPath path = new GraphicsPath(FillMode.Winding))
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                float x = 0;
                foreach (char letter in text)
                {
                    path.AddString(letter.ToString(), family, (int)font.Style, size, new PointF(x, 0), format);
                    x += measure.MeasureString(letter.ToString(), font, 100000, format).Width + gap;
                }

                RectangleF box = path.GetBounds();
                using (Matrix move = new Matrix())
                {
                    // Too long for its place: shrink to fit.
                    float fit = Math.Min(1, 1190 * u / box.Width);
                    move.Translate(isFromLeft ? x0 + box.Width * fit / 2 : x0, centerY);
                    move.Scale(fit, fit);
                    move.Translate(-box.X - box.Width / 2, -box.Y - box.Height / 2);
                    path.Transform(move);
                }

                Rectangle place = Rectangle.Ceiling(RectangleF.Inflate(path.GetBounds(), 12 * u, 12 * u));
                Bitmap picture = new Bitmap(place.Width, place.Height, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(picture))
                {
                    g.TranslateTransform(-place.X, -place.Y);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Brush brush = new SolidBrush(color)) g.FillPath(brush, path);
                }
                return new Words(picture, place);
            }
        }

        /// <summary>Bahnschrift and Segoe UI both come with Windows.</summary>
        static FontFamily Family(bool isHeavy)
        {
            foreach (string name in new[] { isHeavy ? "Bahnschrift Condensed" : "Bahnschrift", "Bahnschrift", "Segoe UI" })
            {
                try { return new FontFamily(name); }
                catch (ArgumentException) { }
            }
            return new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif);
        }

        static FontStyle Style(FontFamily family, bool isHeavy)
        {
            return isHeavy && family.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
        }

        static void Paste(Graphics g, Words words, double shown, float shift = 0)
        {
            if (shown <= 0) return;
            using (ImageAttributes how = new ImageAttributes())
            {
                ColorMatrix matrix = new ColorMatrix();
                matrix.Matrix33 = (float)shown;
                how.SetColorMatrix(matrix);
                Rectangle place = words.Place;
                place.Offset((int)Math.Round(shift), 0);
                g.DrawImage(words.Picture, place, 0, 0, words.Place.Width, words.Place.Height, GraphicsUnit.Pixel, how);
            }
        }

        /// <summary>A bar that is solid in the middle and fades out towards both ends.</summary>
        static void FillAcross(Graphics g, Color color, float x, float y, float wide, float tall, float edge)
        {
            // The brush is a little wider than the bar, or its first column would wrap around.
            using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(x - 1, y - 1, wide + 2, tall + 2), color, color, 0f))
            {
                ColorBlend blend = new ColorBlend(4);
                Color none = Color.FromArgb(0, color);
                blend.Colors = new[] { none, color, color, none };
                blend.Positions = new[] { 0f, edge, 1 - edge, 1f };
                brush.InterpolationColors = blend;
                g.FillRectangle(brush, x, y, wide, tall);
            }
        }

        /// <summary>A corner mark with its corner cut off at an angle.</summary>
        static void Corner(Graphics g, Pen pen, float x, float y, float dx, float dy)
        {
            float cut = Math.Abs(dy) / 2;
            g.DrawLines(pen, new[] { new PointF(x, y + dy), new PointF(x, y + Math.Sign(dy) * cut), new PointF(x + Math.Sign(dx) * cut, y), new PointF(x + dx, y) });
        }

        static Color Fade(Color color, double part) { return Color.FromArgb((int)(color.A * part), color); }

        static float Between(float from, float to, double part) { return from + (to - from) * (float)part; }

        /// <summary>How far t is through a stretch of time, from 0 to 1.</summary>
        static double Part(double t, double from, double length) { return Math.Max(0, Math.Min(1, (t - from) / length)); }

        /// <summary>From 0 to 1, nearly all of it at once, like something slamming into place.</summary>
        static double Snap(double part) { return 1 - Math.Pow(1 - part, 5); }

        /// <summary>A steady scatter from 0 to 1: the same for the same two numbers.</summary>
        static double Scatter(int a, int b)
        {
            double wave = Math.Sin(a * 12.9898 + b * 78.233) * 43758.5453;
            return wave - Math.Floor(wave);
        }

        /// <summary>From 0 to 1, starting fast and settling gently.</summary>
        static double Ease(double part)
        {
            part = Math.Max(0, Math.Min(1, part));
            return 1 - (1 - part) * (1 - part);
        }

        public void Dispose()
        {
            foreach (Words words in new[] { report, tip, figure, system, starting, online }) words.Picture.Dispose();
            foreach (Words words in letters) if (words != null) words.Picture.Dispose();
            foreach (Words words in scramble) words.Picture.Dispose();
        }

        /// <summary>Words already drawn, and where on the band they go.</summary>
        sealed class Words
        {
            public readonly Bitmap Picture;
            public readonly Rectangle Place;

            public Words(Bitmap picture, Rectangle place)
            {
                Picture = picture;
                Place = place;
            }
        }
    }
}
