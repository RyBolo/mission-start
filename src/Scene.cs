using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MissionStart
{
    /// <summary>
    /// Draws the band across the middle of the screen at any moment. A line shoots out and splits open onto a
    /// technical drawing sheet, one part of the mech is scanned in, the parts list checks itself off, then all
    /// of it closes up, the tip last.
    /// </summary>
    public sealed class Scene : IDisposable
    {
        // All times are in seconds. Sound uses these too.
        internal const double ShootAt = 0.06, ShootFor = 0.22;    // a dot shoots out into a line
        internal const double SplitAt = 0.24, SplitFor = 0.26;    // the line splits and the sheet opens
        internal const double TitleAt = 0.36, TitleFor = 0.46;    // the letters slide together
        internal const double LockAt = 0.50, LockEach = 0.026;    // and lock from left to right
        internal const double FlashAt = 0.88, FlashFor = 0.26;    // the title hits and glitches sideways
        internal const double TraceAt = 0.44, TraceFor = 0.80;    // the scan line draws the part as an x-ray
        internal const double MetalLate = 0.26;                   // its armour follows this long after, red hot
        internal const double CoolAt = 1.55, CoolFor = 0.50;      // and cools to bare metal
        internal const double LabelAt = 1.00, LabelEach = 0.055, LabelFor = 0.22;
        internal const double SizeAt = 1.10, SizeFor = 0.30;      // the measuring lines
        internal const double ListAt = 0.62, ListEach = 0.075;    // the parts list checks itself off
        internal const double ReportAt = 0.90, ReportFor = 0.26;
        internal const double OnlineAt = 1.62;
        internal const double TipAt = 1.10, TipFor = 0.30;
        internal const double StillAt = 2.10;
        internal const double LeaveAt = 3.10, LeaveFor = 0.32;    // everything but the tip flickers out
        internal const double ShutAt = 3.38, ShutFor = 0.24;      // the lines snap shut around the tip
        internal const double TipOutAt = 4.05, TipOutFor = 0.40;

        public const double Length = TipOutAt + TipOutFor;

        /// <summary>How dark the desktop behind gets, from 0 to 1.</summary>
        public const double Dimming = 0.55;

        // Where things sit, on a screen 1080 tall. x is measured from the middle of the screen, y from the top of
        // the band. Wider screens get more room for the drawings.
        const float BandHeight = 720;
        const float TitleY = 150, TitleTall = 170;
        const float RowsY = 296, RowTall = 25;
        const float TipY = 648;

        // The same colors as the wallpaper: near black, grey ink and one red.
        public static readonly Color Night = Color.FromArgb(4, 5, 6);
        static readonly Color Paper = Color.FromArgb(10, 12, 13);
        static readonly Color Ink = Color.FromArgb(214, 222, 226);
        static readonly Color Signal = Color.FromArgb(255, 59, 41);
        static readonly Color Amber = Color.FromArgb(255, 190, 80);
        const int PaperAlpha = 246;

        public readonly int Width, Height;
        readonly float u;                 // one pixel on a 1920 by 1080 screen
        readonly float half;              // from the middle of the screen to its edge
        readonly float partX, partWide;   // the drawing on the left
        readonly float right, end;        // everything else
        readonly float listWide, mechX, mechWide, blockX;
        const float BlockWide = 280;

        readonly Report said;
        readonly List<Part> parts;
        readonly Part part;
        readonly Bitmap paper, xray, metal, hot, front, frontHot, side, sideHot;
        readonly PointF partAt, frontAt, sideAt;
        readonly Words tip, note, starting, online, clock, wideText, tallText, total;
        readonly Words[] letters, scramble, heading, block, blockSmall;
        readonly Words[][] rows;
        readonly Words[] waiting, ready;
        readonly Callout[] callouts;
        readonly float titleLeft, titleRight;
        readonly int tipLength;
        readonly List<IDisposable> made = new List<IDisposable>();

        public Scene(int screenWidth, int screenHeight, string words, Report said, string tipText, List<Part> parts, int picked, DateTime now)
        {
            u = Math.Min(screenWidth / 1920f, screenHeight / 1080f);
            Width = screenWidth;
            Height = (int)(BandHeight * u);
            this.said = said;
            this.parts = parts;
            part = parts[picked];

            half = Width / 2f / u;
            partX = -half + 72;
            partWide = 672 + (half - 960) * 0.6f;
            right = partX + partWide + 40;
            end = half - 72;
            blockX = end - BlockWide;
            float spare = blockX - right - 48;
            listWide = Math.Min(660, spare - 200);
            mechX = right + listWide + 24;
            mechWide = blockX - 24 - mechX;

            paper = Keep(DrawPaper());

            // The words never change, so they are drawn once and only faded after that.
            tipLength = tipText.Length;
            titleLeft = X(right - 4);
            letters = Letters(words, TitleTall * u, 5 * u, Color.White, titleLeft, TitleY * u, (end - right) * u, out titleRight);
            const string Others = "AEHKNRXZ047<>/#";
            scramble = new Words[Others.Length];
            for (int i = 0; i < scramble.Length; i++) scramble[i] = Text(Others.Substring(i, 1), TitleTall, Shade(0.6), 0, TitleY, 0, true);
            clock = Text(now.ToString("HH:mm"), 17, Shade(0.85), Middle(titleLeft, titleRight), 252, 0);
            note = Text("NOTE", 17, Shade(0.5), right, TipY, -1, true);
            tip = Text(tipText, 25, Shade(0.95), right + 66, TipY, -1, false, 2, end - right - 66);

            heading = new[] { Text(part.Number, 21, Signal, partX + 20, 83, 0, true), Text(part.Name, 25, Signal, partX + 54, 74, -1, true),
                Text(part.Code + "     " + part.Mass, 17, Shade(0.6), partX + 54, 99, -1) };

            // The part, with room around it for its labels and measurements.
            float sides = part.IsLong ? 26 : 174, above = part.IsLong ? 60 : 10, below = part.IsLong ? 62 : 16;
            if (part.Wide != "") { sides += part.IsLong ? 22 : 10; below += 34; }
            RectangleF room = RectangleF.FromLTRB(partX + sides, 130 + above, partX + partWide - sides, 668 - below);
            metal = Keep(Part.Picture(part.Number, room.Width * u, room.Height * u));
            xray = Keep(Part.Picture(part.Number + "-lines", room.Width * u, room.Height * u));
            hot = Keep(Reddened(metal));
            partAt = new PointF(X(room.X + room.Width / 2) - metal.Width / 2, (room.Y + room.Height / 2) * u - metal.Height / 2);
            callouts = Place(room);
            if (part.Wide != "")
            {
                wideText = Text(part.Wide, 16, Shade(0.8), Middle(partAt.X, partAt.X + metal.Width), SizeY(), 0);
                tallText = Text(part.Tall, 16, Shade(0.8), 0, 0, 0);
            }

            // The parts list.
            float[] at = Columns();
            heading = Join(heading, Text("NO.", 14, Shade(0.55), at[0], RowsY + 13, -1), Text("PART", 14, Shade(0.55), at[1], RowsY + 13, -1), Text("CODE", 14, Shade(0.55), at[2], RowsY + 13, -1),
                Text("MASS", 14, Shade(0.55), at[3], RowsY + 13, 1), Text("CHECK", 14, Shade(0.55), at[4], RowsY + 13, 1));
            rows = new Words[parts.Count][];
            waiting = new Words[parts.Count];
            ready = new Words[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                float y = RowY(i) + RowTall / 2 + 0.5f;
                Color strong = p == part ? Signal : Shade(0.92), weak = p == part ? Signal : Shade(0.72);
                rows[i] = new[] { Text(p.Number, 16, strong, at[0], y, -1, true), Text(p.Name, 16, strong, at[1], y, -1, true),
                    Text(p.Code, 16, weak, at[2], y, -1), Text(p.Mass, 16, weak, at[3], y, 1) };
                waiting[i] = Text("WAIT", 16, Shade(0.35), at[4], y, 1);
                ready[i] = Text("READY", 16, strong, at[4], y, 1, true);
            }
            total = Text("TOTAL     94.9 t", 16, Shade(0.9), at[3], RowY(parts.Count) + RowTall / 2 + 0.5f, 1, true);

            // The whole mech, with the part picked out. A wide screen has room for a side view too.
            bool hasSide = mechWide > 400;
            float each = hasSide ? (mechWide - 24) / 2 : mechWide;
            front = Keep(Part.Picture("front", each * u, 296 * u));
            frontHot = Keep(Part.Picture("front-" + part.Number, each * u, 296 * u));
            float feet = (RowsY + 300) * u;
            frontAt = new PointF(X(mechX + each / 2) - front.Width / 2, feet - front.Height);
            if (hasSide)
            {
                side = Keep(Part.Picture("side", each * u, 296 * u));
                sideHot = Keep(Part.Picture("side-" + part.Number, each * u, 296 * u));
                sideAt = new PointF(X(mechX + 24 + each * 1.5f) - side.Width / 2, feet - side.Height);
            }

            // The title block.
            blockSmall = new[] { Text("UNIT", 13, Shade(0.5), blockX + 14, RowsY + 18, -1), Text("DATE", 13, Shade(0.5), blockX + 14, RowsY + 100, -1),
                Text("SYSTEM DRIVE", 13, Shade(0.5), blockX + 14, RowsY + 164, -1), Text("MAIN SYSTEM", 13, Shade(0.5), blockX + 14, RowsY + 228, -1) };
            block = new[] { Text(said.Machine, 28, Shade(0.95), blockX + 14, RowsY + 52, -1, true, 0, BlockWide - 28),
                Text(now.ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant(), 20, Shade(0.9), blockX + 14, RowsY + 126, -1),
                Text(said.Drive, 20, said.IsWarning ? Amber : Shade(0.9), blockX + 14, RowsY + 190, -1, false, 0, BlockWide - 28) };
            starting = Text("STARTING", 22, Shade(0.6), blockX + BlockWide / 2, RowsY + 268, 0);
            online = Text("ONLINE", 36, Night, blockX + BlockWide / 2, RowsY + 268, 0, true, 4);
        }

        float X(float x) { return Width / 2f + x * u; }
        float Middle(float a, float b) { return ((a + b) / 2 - Width / 2f) / u; }
        float SizeY() { return part.IsLong ? 640 : (partAt.Y + metal.Height) / u + 24; }
        static float RowY(int i) { return RowsY + 26 + i * RowTall; }
        float[] Columns() { return new[] { right + 12, right + 48, right + listWide * 0.46f, right + listWide * 0.76f, right + listWide - 12 }; }
        static Color Shade(double a) { return Color.FromArgb((int)(255 * a), Ink); }
        static Words[] Join(Words[] a, params Words[] b) { Words[] all = new Words[a.Length + b.Length]; a.CopyTo(all, 0); b.CopyTo(all, a.Length); return all; }
        T Keep<T>(T thing) where T : IDisposable { made.Add(thing); return thing; }

        /// <summary>How far the desktop is dimmed, from 0 to 1.</summary>
        public static double Open(double t)
        {
            return Ease(Along(t, 0.1, 0.4)) * (1 - Ease(Along(t, ShutAt, 0.4)));
        }

        /// <summary>Whether everything is on screen and nothing moves.</summary>
        public static bool IsStill(double t) { return t >= StillAt && t < LeaveAt; }

        /// <summary>The empty sheet: a faint grid, a double border and its zone marks.</summary>
        Bitmap DrawPaper()
        {
            Bitmap sheet = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(PaperAlpha, Paper));
                float middle = Width / 2f, step = 40 * u;
                for (int i = -(int)(middle / step); i <= middle / step; i++) Rule(g, middle + i * step, 0, 1, Height, i % 5 == 0 ? 0.05 : 0.025);
                for (int i = 0; i * step < Height; i++) Rule(g, 0, i * step, Width, 1, i % 5 == 0 ? 0.05 : 0.025);

                float outer = 14, inner = 38;
                Frame(g, -half + outer, outer, half - outer, BandHeight - outer, 0.28, 1);
                Frame(g, -half + inner, inner, half - inner, BandHeight - inner, 0.55, 2);
                int across = (int)Math.Round(half * 2 / 290);
                for (int i = 0; i < across; i++)
                {
                    float a = -half + inner + (half - inner) * 2 * i / across, next = (half - inner) * 2 / across;
                    foreach (float y in new[] { outer, BandHeight - inner })
                    {
                        if (i > 0) Rule(g, X(a), y * u, Math.Max(1, u), (inner - outer) * u, 0.35);
                        using (Words w = Draw((i + 1).ToString(), 14 * u, 0, Shade(0.45), X(a + next / 2), (y + 12) * u, 0, false, 1000)) Paste(g, w, 1);
                    }
                }
                for (int i = 0; i < 3; i++)
                {
                    float a = inner + (BandHeight - inner * 2) * i / 3, next = (BandHeight - inner * 2) / 3;
                    foreach (float x in new[] { -half + outer, half - inner })
                    {
                        if (i > 0) Rule(g, X(x), a * u, (inner - outer) * u, Math.Max(1, u), 0.35);
                        using (Words w = Draw("ABC".Substring(i, 1), 14 * u, 0, Shade(0.45), X(x + 12), (a + next / 2) * u, 0, false, 1000)) Paste(g, w, 1);
                    }
                }
            }
            return sheet;
        }

        static void Rule(Graphics g, float x, float y, float wide, float tall, double shade)
        {
            using (Brush brush = new SolidBrush(Shade(shade))) g.FillRectangle(brush, (float)Math.Round(x), (float)Math.Round(y), wide, tall);
        }

        void Frame(Graphics g, float x0, float y0, float x1, float y1, double shade, float thick)
        {
            using (Pen pen = new Pen(Shade(shade), Math.Max(1, thick * u))) g.DrawRectangle(pen, X(x0), y0 * u, (x1 - x0) * u, (y1 - y0) * u);
        }

        /// <summary>The same picture as if lit in the signal color.</summary>
        static Bitmap Reddened(Bitmap from)
        {
            Bitmap red = new Bitmap(from.Width, from.Height, PixelFormat.Format32bppPArgb);
            float r = 0.62f, b = 0.13f;
            using (Graphics g = Graphics.FromImage(red))
            using (ImageAttributes how = new ImageAttributes())
            {
                how.SetColorMatrix(new ColorMatrix(new[] { new[] { r, b, b * 0.7f, 0, 0 }, new[] { r, b, b * 0.7f, 0, 0 }, new[] { r, b, b * 0.7f, 0, 0 },
                    new float[] { 0, 0, 0, 1, 0 }, new[] { 0.05f, 0, 0, 0, 1f } }));
                g.DrawImage(from, new Rectangle(0, 0, from.Width, from.Height), 0, 0, from.Width, from.Height, GraphicsUnit.Pixel, how);
            }
            return red;
        }

        sealed class Callout
        {
            public Words Words;
            public PointF At, Knee, End;
        }

        /// <summary>Finds a clear place for each label: above and below a long part, on both sides of any other.</summary>
        Callout[] Place(RectangleF room)
        {
            List<Callout> all = new List<Callout>();
            List<Part.Label> left = new List<Part.Label>(part.Labels);
            left.Sort(delegate(Part.Label a, Part.Label b) { return part.IsLong ? a.At.Y.CompareTo(b.At.Y) : a.At.X.CompareTo(b.At.X); });
            float x0 = (partAt.X - Width / 2f) / u, y0 = partAt.Y / u, wide = metal.Width / u, tall = metal.Height / u;
            for (int half2 = 0; half2 < 2; half2++)
            {
                int cut = left.Count / 2;
                List<Part.Label> some = half2 == 0 ? left.GetRange(0, cut) : left.GetRange(cut, left.Count - cut);
                some.Sort(delegate(Part.Label a, Part.Label b) { return part.IsLong ? a.At.X.CompareTo(b.At.X) : a.At.Y.CompareTo(b.At.Y); });
                float[] at = new float[some.Count], size = new float[some.Count];
                Words[] words = new Words[some.Count];
                for (int i = 0; i < some.Count; i++)
                {
                    words[i] = Text(some[i].Number + "  " + some[i].Name, 15.5f, Shade(0.85), 0, 0, 0);
                    at[i] = part.IsLong ? x0 + some[i].At.X * wide : y0 + some[i].At.Y * tall;
                    size[i] = part.IsLong ? words[i].Place.Width / u - 8 : 29;
                }
                if (part.IsLong) Spread(at, size, partX, partX + partWide); else Spread(at, size, 136, 620);
                for (int i = 0; i < some.Count; i++)
                {
                    PointF point = new PointF(partAt.X + some[i].At.X * metal.Width, partAt.Y + some[i].At.Y * metal.Height);
                    Callout one = new Callout { Words = words[i], At = point };
                    float w = words[i].Place.Width / 2f - 12 * u;
                    if (part.IsLong)
                    {
                        // Kept near the drawing, or a slim part would have very long lines.
                        float y = half2 == 0 ? Math.Max(140, y0 - 62) : Math.Min(604, y0 + tall + 58), inward = half2 == 0 ? 1 : -1;
                        words[i].MoveTo(X(at[i]), y * u);
                        one.End = new PointF(X(at[i]), (y + inward * 13) * u);
                        one.Knee = new PointF(X(at[i]), (y + inward * 24) * u);
                    }
                    else
                    {
                        float edge = half2 == 0 ? x0 - 26 : x0 + wide + 26 + (part.Tall != "" ? 34 : 0), away = half2 == 0 ? -1 : 1;
                        words[i].MoveTo(X(edge) + away * w, at[i] * u);
                        one.End = new PointF(X(edge) - away * 7 * u, at[i] * u);
                        one.Knee = new PointF(X(edge) - away * 19 * u, at[i] * u);
                    }
                    all.Add(one);
                }
            }
            return all.ToArray();
        }

        /// <summary>Pushes things along a line apart until none overlap, keeping them between two ends.</summary>
        static void Spread(float[] at, float[] size, float low, float high)
        {
            for (int pass = 0; pass < 60; pass++)
            {
                for (int i = 1; i < at.Length; i++)
                {
                    float over = (size[i - 1] + size[i]) / 2 - (at[i] - at[i - 1]);
                    if (over > 0) { at[i - 1] -= over / 2; at[i] += over / 2; }
                }
                if (at.Length == 0) return;
                at[0] = Math.Max(at[0], low + size[0] / 2);
                at[at.Length - 1] = Math.Min(at[at.Length - 1], high - size[at.Length - 1] / 2);
            }
        }

        public void Draw(Graphics g, double t)
        {
            g.ResetClip();
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.NearestNeighbor; // every picture is already the right size

            float line = TitleY * u; // it opens from where the title will be
            double split = Snap(Along(t, SplitAt, SplitFor)), shut = Snap(Along(t, ShutAt, ShutFor)), gone = Ease(Along(t, TipOutAt, TipOutFor));

            // The sheet opens from the line, and at the end shuts onto the tip.
            float middle = Between(Width / 2f, tip.Place.X + tip.Place.Width / 2f, shut);
            float around = tip.Place.Width / 2f + 180 * u;
            float top = Between(Between(line, 3 * u, split), tip.Place.Y - 4 * u, shut);
            float bottom = Between(Between(line, Height - 3 * u, split), tip.Place.Bottom + 4 * u, shut);
            float reach = Between(Width / 2f, around, shut);
            if (bottom - top > 1)
            {
                if (shut <= 0) g.DrawImage(paper, new RectangleF(0, top, Width, bottom - top), new RectangleF(0, top, Width, bottom - top), GraphicsUnit.Pixel);
                else FillAcross(g, Color.FromArgb((int)(PaperAlpha * (1 - gone)), Paper), middle - reach, top, 2 * reach, bottom - top, 0.01f + 0.19f * (float)shut);
            }

            GraphicsState all = g.Save();
            g.SetClip(new RectangleF(0, top, Width, Math.Max(0, bottom - top)));
            if (shut < 0.6)
            {
                DrawPart(g, t, Flicker(t, 5));
                DrawTitle(g, t);
                DrawList(g, t, Flicker(t, 3));
                DrawMech(g, t, Flicker(t, 9));
                DrawBlock(g, t, Flicker(t, 7));
                Paste(g, note, Ease(Along(t, TipAt, 0.2)) * Flicker(t, 4));
            }
            Type(g, tip, tipLength, Along(t, TipAt, TipFor), 1 - gone, Ink);
            g.Restore(all);

            // The lines: a dot, then a streak, then the two edges.
            double shoot = Snap(Along(t, ShootAt, ShootFor)), leave = Along(t, TipOutAt, 0.24);
            float far = Between(Between(4 * u, Width / 2f, shoot), around, shut) * (float)(1 - leave * leave * leave);
            float thick = (float)(1 + 2.5 * (1 - Along(t, ShootAt, 0.34))) * u;
            if (t < ShootAt || far < 1) return;
            float bar = Between(far, 100 * u, Snap(Along(t, SplitAt - 0.04, 0.3))) * (float)(1 - 0.4 * shut) * (float)(1 - leave);
            foreach (bool isTop in new[] { true, false })
            {
                // The bright bars slide apart: one ends up left of the middle, one right.
                float y = isTop ? top : bottom, barAt = middle + (isTop ? -0.35f : 0.42f) * half * u * (float)(split * (1 - shut));
                FillAcross(g, Shade(0.75), middle - far, y - thick, far * 2, 2 * thick, 0.2f);
                if (bar >= 1) using (Brush brush = new SolidBrush(isTop ? Signal : Ink)) g.FillRectangle(brush, barAt - bar, y - 2.5f * u, bar * 2, 5 * u);
            }
        }

        /// <summary>The part on the left. A scan line leaves an x-ray behind it, then the armour lands red hot and cools.</summary>
        void DrawPart(Graphics g, double t, double shown)
        {
            if (t < TraceAt || shown <= 0) return;
            float x = partAt.X, y = partAt.Y, wide = metal.Width, tall = metal.Height;
            double traced = Along(t, TraceAt, TraceFor), plated = Along(t, TraceAt + MetalLate, TraceFor), cooled = Ease(Along(t, CoolAt, CoolFor));

            // Center lines.
            using (Pen pen = new Pen(Fade(Shade(0.2), shown), 1))
            {
                pen.DashPattern = new[] { 16 * u, 5 * u, 3 * u, 5 * u };
                float grown = (float)Snap(Along(t, TraceAt, 0.5));
                g.DrawLine(pen, x + wide / 2 - (wide / 2 + 18 * u) * grown, y + tall / 2, x + wide / 2 + (wide / 2 + 18 * u) * grown, y + tall / 2);
                g.DrawLine(pen, x + wide / 2, y + tall / 2 - (tall / 2 + 18 * u) * grown, x + wide / 2, y + tall / 2 + (tall / 2 + 18 * u) * grown);
            }

            // Long parts are scanned from left to right, the rest from top to bottom.
            Slice(g, xray, traced, plated, shown * 0.85);
            if (cooled > 0) Slice(g, metal, plated, 0, shown);
            if (cooled < 1) Slice(g, hot, plated, 0, shown * (1 - cooled));
            if (traced < 1)
            {
                float over = 22 * u, trail = 80 * u;
                Color none = Color.FromArgb(0, Signal), some = Color.FromArgb(70, Signal);
                RectangleF glow = part.IsLong ? new RectangleF(x + (float)traced * wide - trail, y - over, trail, tall + 2 * over) : new RectangleF(x - over, y + (float)traced * tall - trail, wide + 2 * over, trail);
                using (LinearGradientBrush brush = new LinearGradientBrush(RectangleF.Inflate(glow, 1, 1), none, some, part.IsLong ? 0f : 90f)) g.FillRectangle(brush, glow);
                using (Brush brush = new SolidBrush(Signal))
                    if (part.IsLong) g.FillRectangle(brush, glow.Right, glow.Y, 2.5f * u, glow.Height); else g.FillRectangle(brush, glow.X, glow.Bottom, glow.Width, 2.5f * u);
            }

            // Number, name and code.
            double named = Snap(Along(t, TraceAt, 0.3));
            using (Pen pen = new Pen(Fade(Signal, shown), 2 * u)) g.DrawArc(pen, X(partX), 63 * u, 40 * u, 40 * u, -90, (float)(360 * named));
            for (int i = 0; i < 3; i++) Paste(g, heading[i], named * shown);

            for (int i = 0; i < callouts.Length; i++)
            {
                Callout one = callouts[i];
                double drawn = Ease(Along(t, LabelAt + i * LabelEach, LabelFor));
                if (drawn <= 0) continue;
                using (Pen pen = new Pen(Fade(Shade(0.45), shown), Math.Max(1, 0.9f * u))) g.DrawLines(pen, Traced(new[] { one.At, one.Knee, one.End }, drawn));
                using (Brush brush = new SolidBrush(Fade(Ink, shown))) g.FillEllipse(brush, one.At.X - 2.6f * u, one.At.Y - 2.6f * u, 5.2f * u, 5.2f * u);
                Paste(g, one.Words, Along(drawn, 0.6, 0.4) * shown);
            }

            double sized = Snap(Along(t, SizeAt, SizeFor));
            if (wideText == null || sized <= 0) return;
            Measure(g, x, x + wide, SizeY() * u, false, sized, shown, wideText, y + tall);
            Measure(g, y, y + tall, x + wide + 24 * u, true, sized, shown, tallText, x + wide);
        }

        /// <summary>Part of a picture, between two shares of the way along the scan.</summary>
        void Slice(Graphics g, Bitmap picture, double to, double from, double shown)
        {
            int length = part.IsLong ? picture.Width : picture.Height, a = (int)(from * length), b = (int)(to * length);
            if (b <= a || shown <= 0) return;
            Rectangle piece = part.IsLong ? new Rectangle(a, 0, b - a, picture.Height) : new Rectangle(0, a, picture.Width, b - a);
            Stamp(g, picture, new Rectangle((int)partAt.X + piece.X, (int)partAt.Y + piece.Y, piece.Width, piece.Height), piece, shown);
        }

        /// <summary>A measuring line with arrow heads, growing from its middle, with its size in a gap.</summary>
        void Measure(Graphics g, float from, float to, float across, bool isUpright, double grown, double shown, Words words, float edge)
        {
            float middle = (from + to) / 2, reach = (to - from) / 2 * (float)grown, a = middle - reach, b = middle + reach, h = 9 * u, w = 3 * u;
            float gap = words == null ? 0 : words.Place.Width / 2f - 5 * u;
            GraphicsState before = g.Save();
            if (isUpright) { g.TranslateTransform(across, middle); g.RotateTransform(-90); } else g.TranslateTransform(middle, across);
            a -= middle; b -= middle;
            using (Pen pen = new Pen(Fade(Shade(0.42), shown), Math.Max(1, u)))
            {
                if (reach > gap) { g.DrawLine(pen, a, 0, -gap, 0); g.DrawLine(pen, gap, 0, b, 0); }
                float back = edge - across; // short lines from the drawing to the arrows
                if (Math.Abs(back) > 1) foreach (float x in new[] { -(to - from) / 2, (to - from) / 2 }) g.DrawLine(pen, x, Math.Max(back + 5 * u, -16 * u), x, 5 * u);
            }
            using (Brush brush = new SolidBrush(Fade(Shade(0.65), shown)))
            {
                g.FillPolygon(brush, new[] { new PointF(a, 0), new PointF(a + h, -w), new PointF(a + h, w) });
                g.FillPolygon(brush, new[] { new PointF(b, 0), new PointF(b - h, -w), new PointF(b - h, w) });
            }
            if (words != null)
            {
                if (isUpright) g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                Stamp(g, words.Picture, new Rectangle(-words.Place.Width / 2, -words.Place.Height / 2, words.Place.Width, words.Place.Height), new Rectangle(Point.Empty, words.Place.Size), grown * shown);
            }
            g.Restore(before);
        }

        /// <summary>The letters rush in from wide apart, each flickering through others until it locks. Then the title hits.</summary>
        void DrawTitle(Graphics g, double t)
        {
            if (t < TitleAt) return;
            double flash = t < FlashAt ? 0 : 1 - Ease(Along(t, FlashAt, FlashFor));
            if (flash > 0)
                using (Brush brush = new SolidBrush(Fade(Signal, flash * 0.9)))
                    g.FillRectangle(brush, titleLeft - 14 * u, (TitleY - 76) * u, titleRight - titleLeft + 28 * u, 152 * u);

            // Under it, a measuring line with the time.
            double sized = Snap(Along(t, FlashAt, 0.4)), kept = Flicker(t, 2);
            if (sized > 0 && kept > 0) Measure(g, titleLeft, titleRight, 252 * u, false, sized, kept, clock, 252 * u);

            if (t >= FlashAt && t < FlashAt + 0.18)
            {
                Glitch(g, t);
                return;
            }
            float spread = (float)(0.4 * (1 - Snap(Along(t, TitleAt, TitleFor))));
            double seen = Ease(Along(t, TitleAt, 0.12));
            for (int i = 0; i < letters.Length; i++)
            {
                if (letters[i] == null) continue; // a space
                float center = letters[i].Place.X + letters[i].Place.Width / 2f;
                float shift = (center - (titleLeft + titleRight) / 2) * spread;
                if (t >= LockAt + i * LockEach) Paste(g, letters[i], Flicker(t, 11 + i), shift);
                else
                {
                    Words other = scramble[(int)(Scatter(i, (int)(t * 26)) * scramble.Length)];
                    Paste(g, other, seen * 0.65, center + shift - other.Place.X - other.Place.Width / 2f);
                }
            }
        }

        /// <summary>The title cut into strips that jump sideways, less each time, until they line up.</summary>
        void Glitch(Graphics g, double t)
        {
            const int Strips = 6;
            const float Tall = 160;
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

        /// <summary>The parts list. Each row slides in, waits, then reads READY.</summary>
        void DrawList(Graphics g, double t, double shown)
        {
            if (t < ListAt || shown <= 0) return;
            float x = X(right), wide = listWide * u;
            double opened = Snap(Along(t, ListAt, 0.45));
            for (int i = 3; i < heading.Length; i++) Paste(g, heading[i], opened * shown);
            for (int i = 0; i < rows.Length; i++)
            {
                double here = Ease(Along(t, ListAt + i * 0.03, 0.2));
                if (here <= 0) continue;
                float y = RowY(i) * u;
                if (parts[i] == part)
                    using (Brush brush = new SolidBrush(Fade(Signal, 0.17 * here * shown))) g.FillRectangle(brush, x, y, wide, RowTall * u);
                foreach (Words words in rows[i]) Paste(g, words, here * shown, (float)(1 - here) * -30 * u);

                double checkedAt = CheckAt(i), since = t - checkedAt;
                if (since < 0) { Paste(g, waiting[i], here * shown); continue; }
                double flash = 1 - Ease(since / 0.2);
                if (flash > 0) using (Brush brush = new SolidBrush(Fade(Ink, 0.22 * flash * shown))) g.FillRectangle(brush, x, y, wide, RowTall * u);
                Paste(g, ready[i], shown);
            }
            Paste(g, total, Ease(Along(t, CheckAt(rows.Length), 0.15)) * shown);

            float tall = (RowY(rows.Length + 1) - RowsY) * u * (float)opened;
            using (Pen thin = new Pen(Fade(Shade(0.16), shown), 1))
                for (int i = 0; i <= rows.Length; i++) if ((RowY(i) - RowsY) * u <= tall) g.DrawLine(thin, x, RowY(i) * u, x + wide, RowY(i) * u);
            using (Pen pen = new Pen(Fade(Shade(0.5), shown), 1.3f * u)) g.DrawRectangle(pen, x, RowsY * u, wide, tall);
        }

        /// <summary>When a row of the list is checked off.</summary>
        internal static double CheckAt(int row) { return ListAt + 0.18 + row * ListEach; }

        /// <summary>The whole mech, scanned in, with the part on the left picked out in red.</summary>
        void DrawMech(Graphics g, double t, double shown)
        {
            double traced = Along(t, ListAt, 0.7);
            if (traced <= 0 || shown <= 0) return;
            // The red blinks twice before it stays.
            double since = t - 1.35;
            bool isLit = since >= 0 && !(since < 0.24 && (int)(since / 0.06) % 2 == 1);
            for (int i = 0; i < (side == null ? 1 : 2); i++)
            {
                Bitmap plain = i == 0 ? front : side, red = i == 0 ? frontHot : sideHot;
                PointF at = i == 0 ? frontAt : sideAt;
                int tall = (int)(plain.Height * traced);
                if (tall < 1) continue;
                Rectangle piece = new Rectangle(0, plain.Height - tall, plain.Width, tall), place = new Rectangle((int)at.X, (int)at.Y + plain.Height - tall, plain.Width, tall);
                Stamp(g, plain, place, piece, shown);
                if (isLit) Stamp(g, red, place, piece, shown);
                if (traced < 1) using (Brush brush = new SolidBrush(Fade(Signal, 0.9))) g.FillRectangle(brush, at.X, place.Y, plain.Width, 2 * u);
            }
        }

        /// <summary>The title block: the PC, the date and its drive, then STARTING turns to ONLINE.</summary>
        void DrawBlock(Graphics g, double t, double shown)
        {
            double opened = Snap(Along(t, ReportAt - 0.2, 0.4));
            if (opened <= 0 || shown <= 0) return;
            float x = X(blockX), y = RowsY * u, wide = BlockWide * u, tall = (RowY(rows.Length + 1) - RowsY) * u;
            using (Pen pen = new Pen(Fade(Shade(0.5), shown), 1.4f * u))
            {
                g.DrawRectangle(pen, x + wide * (float)(1 - opened), y, wide * (float)opened, tall);
                foreach (float down in new[] { 82f, 146f, 210f }) g.DrawLine(pen, x + wide * (float)(1 - opened), y + down * u, x + wide, y + down * u);
            }
            foreach (Words words in blockSmall) Paste(g, words, Along(opened, 0.5, 0.5) * shown);
            for (int i = 0; i < block.Length; i++) Type(g, block[i], 14, Along(t, ReportAt + i * 0.09, ReportFor), shown, i == 2 && said.IsWarning ? Amber : Ink);

            // Two blinks, then it stays.
            double since = t - OnlineAt;
            if (since < 0) { Type(g, starting, 8, Along(t, ReportAt + 0.2, 0.2), shown, Ink); return; }
            if (since < 0.24 && (int)(since / 0.06) % 2 == 1) return;
            RectangleF plate = new RectangleF(x + 12 * u, y + 242 * u, wide - 24 * u, 52 * u);
            using (Brush brush = new SolidBrush(Fade(Signal, shown))) g.FillRectangle(brush, plate);
            using (Brush brush = new SolidBrush(Fade(Color.White, shown * 0.7 * (1 - Ease(since / 0.3))))) g.FillRectangle(brush, plate);
            Paste(g, online, shown);
        }

        /// <summary>How much shows as the parts cut out: on, off, on, off, each part to its own beat.</summary>
        static double Flicker(double t, int part)
        {
            double at = Along(t, LeaveAt + Scatter(part, 1) * 0.1, LeaveFor - 0.1);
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
                g.FillRectangle(brush, words.Place.X + to, words.Place.Y + edge - 2 * u, 9 * u, words.Place.Height - 2 * edge + 4 * u);
        }

        /// <summary>The first part of a line with corners, as a pen would have drawn it so far.</summary>
        static PointF[] Traced(PointF[] points, double share)
        {
            if (share >= 1) return points;
            double left = 0;
            for (int i = 1; i < points.Length; i++) left += Distance(points[i - 1], points[i]);
            left *= share;
            List<PointF> drawn = new List<PointF> { points[0] };
            for (int i = 1; i < points.Length && left > 0; i++)
            {
                double step = Distance(points[i - 1], points[i]);
                double some = step == 0 ? 1 : Math.Min(1, left / step);
                drawn.Add(new PointF(Between(points[i - 1].X, points[i].X, some), Between(points[i - 1].Y, points[i].Y, some)));
                left -= step;
            }
            return drawn.ToArray();
        }

        static double Distance(PointF a, PointF b) { return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

        /// <summary>The title, with a picture for each letter and null for a space.</summary>
        Words[] Letters(string text, float size, float gap, Color color, float left, float centerY, float most, out float to)
        {
            float[] at = new float[text.Length];
            float all = 0;
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics measure = Graphics.FromImage(one))
            using (FontFamily family = Family())
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                for (int pass = 0; pass < 2; pass++)
                {
                    all = 0;
                    using (Font font = new Font(family, size, Style(family, true), GraphicsUnit.Pixel))
                        for (int i = 0; i < text.Length; i++)
                        {
                            float wide = measure.MeasureString(text.Substring(i, 1), font, 100000, format).Width;
                            at[i] = all + wide / 2;
                            all += wide + gap;
                        }
                    all -= gap;
                    float fit = most / all;
                    if (fit >= 1) break;
                    size *= fit;
                    gap *= fit;
                }
            }
            Words[] cut = new Words[text.Length];
            for (int i = 0; i < text.Length; i++)
                if (text[i] != ' ') cut[i] = Keep(Draw(text.Substring(i, 1), size, 0, color, left + at[i], centerY, 0, true, 100000));
            to = left + all;
            return cut;
        }

        /// <summary>Words kept until the end, placed in units. Side: -1 starts at x, 0 is centered on it, 1 ends at it.</summary>
        Words Text(string text, float size, Color color, float x, float y, int side, bool isHeavy = false, float gap = 0.4f, float most = 100000)
        {
            return Keep(Draw(text, size * u, gap * u, color, X(x), y * u, side, isHeavy, most * u));
        }

        /// <summary>Words on a transparent ground, shrunk if they are wider than most.</summary>
        Words Draw(string text, float size, float gap, Color color, float x0, float centerY, int side, bool isHeavy, float most)
        {
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics measure = Graphics.FromImage(one))
            using (FontFamily family = Family())
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            using (Font font = new Font(family, size, Style(family, isHeavy), GraphicsUnit.Pixel))
            // Winding, because Bahnschrift's strokes overlap, and the default cuts a hole where they do.
            using (GraphicsPath path = new GraphicsPath(FillMode.Winding))
            using (GraphicsPath capital = new GraphicsPath())
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                float x = 0;
                foreach (char letter in text)
                {
                    path.AddString(letter.ToString(), family, (int)font.Style, size, new PointF(x, 0), format);
                    x += measure.MeasureString(letter.ToString(), font, 100000, format).Width + gap;
                }
                // Lined up by a capital's height, so commas and slashes do not push a line up or down.
                capital.AddString("H", family, (int)font.Style, size, PointF.Empty, format);
                RectangleF box = path.GetBounds(), tall = capital.GetBounds();
                using (Matrix move = new Matrix())
                {
                    float fit = Math.Min(1, most / box.Width);
                    move.Translate(x0 - side * box.Width * fit / 2, centerY);
                    move.Scale(fit, fit);
                    move.Translate(-box.X - box.Width / 2, -tall.Y - tall.Height / 2);
                    path.Transform(move);
                }

                Rectangle place = Rectangle.Ceiling(RectangleF.Inflate(path.GetBounds(), 12 * u, 12 * u));
                Bitmap picture = new Bitmap(place.Width, place.Height, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(picture))
                {
                    g.TranslateTransform(-place.X, -place.Y);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    using (Brush brush = new SolidBrush(color)) g.FillPath(brush, path);
                }
                return new Words(picture, place);
            }
        }

        /// <summary>Bahnschrift and Segoe UI both come with Windows.</summary>
        static FontFamily Family()
        {
            foreach (string name in new[] { "Bahnschrift", "Segoe UI" })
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
            Rectangle place = words.Place;
            place.Offset((int)Math.Round(shift), 0);
            Stamp(g, words.Picture, place, new Rectangle(Point.Empty, place.Size), shown);
        }

        static void Stamp(Graphics g, Bitmap picture, Rectangle to, Rectangle from, double shown)
        {
            if (shown <= 0) return;
            if (shown >= 1)
            {
                g.DrawImage(picture, to, from, GraphicsUnit.Pixel);
                return;
            }
            using (ImageAttributes how = new ImageAttributes())
            {
                ColorMatrix matrix = new ColorMatrix();
                matrix.Matrix33 = (float)shown;
                how.SetColorMatrix(matrix);
                g.DrawImage(picture, to, from.X, from.Y, from.Width, from.Height, GraphicsUnit.Pixel, how);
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

        static Color Fade(Color color, double part) { return Color.FromArgb((int)(color.A * Math.Max(0, Math.Min(1, part))), color); }

        static float Between(float from, float to, double part) { return from + (to - from) * (float)part; }

        /// <summary>How far t is through a stretch of time, from 0 to 1.</summary>
        static double Along(double t, double from, double length) { return Math.Max(0, Math.Min(1, (t - from) / length)); }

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

        public void Dispose() { foreach (IDisposable thing in made) thing.Dispose(); }

        /// <summary>Words already drawn, and where on the band they go.</summary>
        sealed class Words : IDisposable
        {
            public readonly Bitmap Picture;
            public Rectangle Place;

            public Words(Bitmap picture, Rectangle place)
            {
                Picture = picture;
                Place = place;
            }

            public void MoveTo(float centerX, float centerY)
            {
                Place.Location = new Point((int)Math.Round(centerX - Place.Width / 2f), (int)Math.Round(centerY - Place.Height / 2f));
            }

            public void Dispose() { Picture.Dispose(); }
        }
    }
}
