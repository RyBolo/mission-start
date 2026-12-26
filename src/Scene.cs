using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BetterStartup
{
    /// <summary>
    /// Draws the see-through band across the middle of the screen at any moment:
    /// lines slide out from the middle, the title fades in, then all of it closes up, the tip last.
    /// </summary>
    public sealed class Scene : IDisposable
    {
        // All times are in seconds. The tip leaves last, so there is time to read it.
        const double LinesFor = 0.45;
        const double TitleAt = 0.30;
        const double ReportAt = 0.50;
        const double TipAt = 0.60;
        const double FadeInFor = 0.40;
        const double TraceFor = 0.90;
        const double OnlineAt = 1.30;
        const double FlashFor = 0.30;
        const double TitleOutAt = 2.20;
        const double TitleOutFor = 0.40;
        const double LinesOutAt = 2.50;
        const double TipOutAt = 3.00;
        const double FadeOutFor = 0.50;

        public const double Length = TipOutAt + FadeOutFor;

        /// <summary>How dark the desktop behind gets, from 0 to 1.</summary>
        public const double Dimming = 0.35;

        /// <summary>How far the drawing and the status sit from the middle.</summary>
        const float SideAt = 800;

        public static readonly Color Navy = Color.FromArgb(4, 16, 36);
        static readonly Color Tint = Color.FromArgb(150, 10, 46, 92);
        static readonly Color Patch = Color.FromArgb(205, 8, 34, 70);
        static readonly Color Line = Color.FromArgb(143, 211, 255);
        static readonly Color Bright = Color.FromArgb(223, 243, 255);
        static readonly Color Glow = Color.FromArgb(26, 70, 165, 255);
        static readonly Color ReportBlue = Color.FromArgb(169, 220, 255);
        static readonly Color Amber = Color.FromArgb(255, 190, 80);

        public readonly int Width, Height;
        readonly float u; // one pixel on a 1920 by 1080 screen
        readonly Words title, report, tip, figure, system, starting, online;
        readonly Schematic schematic;

        public Scene(int screenWidth, int screenHeight, string words, Report said, string tipText, Schematic schematic)
        {
            u = Math.Min(screenWidth / 1920f, screenHeight / 1080f);
            Width = screenWidth;
            Height = (int)(336 * u);

            // The words never change, so they are drawn once and only faded after that.
            title = Draw(words, 100 * u, 34 * u, Color.White, Width / 2f, 128 * u, true);
            report = Draw(said.Text, 21 * u, 6 * u, said.IsWarning ? Amber : ReportBlue, Width / 2f, 220 * u, false);
            tip = Draw(tipText, 21 * u, 5 * u, Bright, Width / 2f, 276 * u, false);
            this.schematic = schematic;
            figure = Draw("FIG. " + schematic.Name, 14 * u, 4 * u, ReportBlue, Width / 2f - SideAt * u, 308 * u, false);
            system = Draw("MAIN SYSTEM", 16 * u, 5 * u, ReportBlue, Width / 2f + SideAt * u, 122 * u, false);
            starting = Draw("STARTING", 24 * u, 5 * u, ReportBlue, Width / 2f + SideAt * u, 201 * u, false);
            online = Draw("ONLINE", 32 * u, 8 * u, Color.White, Width / 2f + SideAt * u, 201 * u, true);
        }

        /// <summary>How far the lines are open, and the desktop dimmed, from 0 to 1.</summary>
        public static double Open(double t)
        {
            return Ease(t / LinesFor) * (1 - Ease((t - LinesOutAt) / FadeOutFor));
        }

        /// <summary>Whether everything is on screen and nothing moves.</summary>
        public static bool IsStill(double t) { return t >= OnlineAt + FlashFor && t < TitleOutAt; }

        public void Draw(Graphics g, double t)
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            double open = Open(t);
            float middle = Width / 2f;
            float top = 8 * u, bottom = Height - 8 * u;

            // The tint, strongest in the middle and gone at the edges.
            FillAcross(g, Fade(Tint, open), 0, top, Width, bottom - top, 0.1f);

            float reach = (float)(940 * u * open);
            if (reach >= 1)
            {
                FillAcross(g, Line, middle - reach, top - u, reach * 2, 2 * u, 0.3f);
                FillAcross(g, Line, middle - reach, bottom - u, reach * 2, 2 * u, 0.3f);
                float bar = (float)(100 * u * open);
                using (Brush brush = new SolidBrush(Bright))
                {
                    g.FillRectangle(brush, middle - bar, top - 2.5f * u, bar * 2, 5 * u);
                    g.FillRectangle(brush, middle - bar, bottom - 2.5f * u, bar * 2, 5 * u);
                }
            }

            double shown = Ease((t - TitleAt) / FadeInFor) * (1 - Ease((t - TitleOutAt) / TitleOutFor));
            if (shown > 0)
            {
                // Corner marks close in as the title appears, and open again as it goes.
                float away = (float)(630 + 60 * (1 - shown)) * u;
                using (Pen pen = new Pen(Fade(Line, shown), 2 * u))
                    for (int x = -1; x <= 1; x += 2)
                    {
                        Corner(g, pen, middle + x * away, top + 18 * u, -x * 22 * u, 12 * u);
                        Corner(g, pen, middle + x * away, bottom - 18 * u, -x * 22 * u, -12 * u);
                    }
                using (Brush brush = new SolidBrush(Fade(Line, shown * 0.35)))
                    g.FillRectangle(brush, middle - 400 * u, 192 * u, 800 * u, Math.Max(1, u));
                Paste(g, title, shown);
                DrawSchematic(g, Ease((t - TitleAt) / TraceFor), shown);
                DrawStatus(g, t, shown);
            }

            Paste(g, report, Ease((t - ReportAt) / FadeInFor) * (1 - Ease((t - TitleOutAt) / TitleOutFor)));

            double said = Ease((t - TipAt) / FadeInFor) * (1 - Ease((t - TipOutAt) / FadeOutFor));
            // As the tint goes, a patch takes its place, or a light wallpaper would hide the words.
            Rectangle words = tip.Place;
            FillAcross(g, Fade(Patch, said * (1 - open)), words.X - words.Width * 0.6f, words.Y - 6 * u, words.Width * 2.2f, words.Height + 12 * u, 0.3f);
            Paste(g, tip, said);
        }

        /// <summary>The drawing on the left, on a faint measuring frame. The pen works from the top down.</summary>
        void DrawSchematic(Graphics g, double traced, double shown)
        {
            float x = Width / 2f - SideAt * u, y = 34 * u, size = 1.25f * u;
            using (Pen faint = new Pen(Fade(Line, shown * 0.25), Math.Max(1, u)))
            using (Pen fine = new Pen(Fade(Line, shown * 0.45), Math.Max(0.7f, 0.7f * u)))
            using (Pen edge = new Pen(Fade(Line, shown * 0.8), Math.Max(0.8f, 0.8f * u)))
            using (Pen main = new Pen(Fade(Bright, shown), 1.4f * u))
            {
                faint.DashPattern = new[] { 8f, 5f };
                g.DrawLine(faint, x, y - 10 * u, x, y + 258 * u);
                g.DrawLine(faint, x - 134 * u, y + 125 * u, x + 134 * u, y + 125 * u);
                main.LineJoin = edge.LineJoin = fine.LineJoin = LineJoin.Round;
                Pen[] pens = { main, edge, fine };
                foreach (Schematic.Stroke stroke in schematic.Strokes)
                {
                    // Each stroke gets its turn by how far down it starts.
                    double part = traced * 1.4 - stroke.Points[0].Y / 200;
                    if (part <= 0) continue;
                    PointF[] points = Schematic.Traced(stroke.Points, part / 0.4);
                    if (points.Length < 2) continue;
                    points = Array.ConvertAll(points, delegate(PointF p) { return new PointF(x + p.X * size, y + p.Y * size); });
                    g.DrawLines(pens[stroke.Weight], points);
                }
            }
            Paste(g, figure, shown);
        }

        /// <summary>The status on the right: a gauge fills, then STARTING turns to ONLINE.</summary>
        void DrawStatus(Graphics g, double t, double shown)
        {
            bool isUp = t >= OnlineAt;
            double flash = isUp ? 1 - Ease((t - OnlineAt) / FlashFor) : 0;
            double filled = Math.Max(0, Math.Min(1, (t - TitleAt) / (OnlineAt - TitleAt)));
            float x = Width / 2f + SideAt * u, wide = 200 * u;
            const int Cells = 10;

            Paste(g, system, shown * 0.7);
            for (int i = 0; i < Cells; i++)
            {
                bool isLit = filled * Cells >= i + 1;
                Color color = isLit ? (isUp ? Bright : Line) : Fade(Line, 0.2);
                using (Brush brush = new SolidBrush(Fade(color, shown)))
                    g.FillRectangle(brush, x - wide / 2 + i * wide / Cells, 150 * u, wide / Cells - 5 * u, 10 * u);
            }
            if (flash > 0)
                using (Brush brush = new SolidBrush(Fade(Color.White, shown * flash * 0.6)))
                    g.FillRectangle(brush, x - wide / 2 - 5 * u, 176 * u, wide + 5 * u, 50 * u);
            Paste(g, isUp ? online : starting, isUp ? shown : shown * 0.7);
        }

        /// <summary>Spaced-out words around a point, on a transparent ground.</summary>
        Words Draw(string text, float size, float gap, Color color, float centerX, float centerY, bool hasGlow)
        {
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics measure = Graphics.FromImage(one))
            using (FontFamily family = Family())
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            using (Font font = new Font(family, size, FontStyle.Regular, GraphicsUnit.Pixel))
            using (GraphicsPath path = new GraphicsPath())
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                float x = 0;
                foreach (char letter in text)
                {
                    path.AddString(letter.ToString(), family, (int)FontStyle.Regular, size, new PointF(x, 0), format);
                    x += measure.MeasureString(letter.ToString(), font, 100000, format).Width + gap;
                }

                RectangleF box = path.GetBounds();
                using (Matrix move = new Matrix())
                {
                    // Too long to sit between the corner marks: shrink to fit.
                    float fit = Math.Min(1, 1190 * u / box.Width);
                    move.Translate(centerX, centerY);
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
                    if (hasGlow)
                        for (int wide = 4; wide <= 16; wide += 4)
                            using (Pen pen = new Pen(Glow, wide * u))
                            {
                                pen.LineJoin = LineJoin.Round;
                                g.DrawPath(pen, path);
                            }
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

        static void Paste(Graphics g, Words words, double shown)
        {
            if (shown <= 0) return;
            using (ImageAttributes how = new ImageAttributes())
            {
                ColorMatrix matrix = new ColorMatrix();
                matrix.Matrix33 = (float)shown;
                how.SetColorMatrix(matrix);
                g.DrawImage(words.Picture, words.Place, 0, 0, words.Place.Width, words.Place.Height, GraphicsUnit.Pixel, how);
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

        static void Corner(Graphics g, Pen pen, float x, float y, float dx, float dy)
        {
            g.DrawLines(pen, new[] { new PointF(x, y + dy), new PointF(x, y), new PointF(x + dx, y) });
        }

        static Color Fade(Color color, double part) { return Color.FromArgb((int)(color.A * part), color); }

        /// <summary>From 0 to 1, starting fast and settling gently.</summary>
        static double Ease(double part)
        {
            part = Math.Max(0, Math.Min(1, part));
            return 1 - (1 - part) * (1 - part);
        }

        public void Dispose()
        {
            foreach (Words words in new[] { title, report, tip, figure, system, starting, online }) words.Picture.Dispose();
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
