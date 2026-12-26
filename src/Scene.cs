using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BetterStartup
{
    /// <summary>
    /// Draws the see-through band across the middle of the screen at any moment:
    /// lines slide out from the middle, MISSION START fades in, then it all fades away.
    /// </summary>
    public sealed class Scene : IDisposable
    {
        // All times are in seconds.
        const double LinesFor = 0.45;
        const double TitleAt = 0.30;
        const double ReportAt = 0.60;
        const double FadeInFor = 0.40;
        const double FadeOutAt = 2.40;
        const double FadeOutFor = 0.70;

        /// <summary>When everything is on screen and nothing moves until the fade.</summary>
        const double StillAt = ReportAt + FadeInFor;

        public const double Length = FadeOutAt + FadeOutFor;

        /// <summary>How dark the desktop behind gets, from 0 to 1.</summary>
        public const double Dimming = 0.35;

        const string Title = "MISSION START";

        public static readonly Color Navy = Color.FromArgb(4, 16, 36);
        static readonly Color Tint = Color.FromArgb(150, 10, 46, 92);
        static readonly Color Line = Color.FromArgb(143, 211, 255);
        static readonly Color Bright = Color.FromArgb(223, 243, 255);
        static readonly Color Glow = Color.FromArgb(26, 70, 165, 255);
        static readonly Color ReportBlue = Color.FromArgb(169, 220, 255);
        static readonly Color Amber = Color.FromArgb(255, 190, 80);

        public readonly int Width, Height;
        readonly float u; // one pixel on a 1920 by 1080 screen
        readonly Bitmap title, report;

        public Scene(int screenWidth, int screenHeight, Report said)
        {
            u = Math.Min(screenWidth / 1920f, screenHeight / 1080f);
            Width = screenWidth;
            Height = (int)(296 * u);

            // The words never change, so they are drawn once and only faded after that.
            title = Words(Title, 100 * u, 34 * u, Color.White, 128 * u, true);
            report = Words(said.Text, 21 * u, 6 * u, said.IsWarning ? Amber : ReportBlue, 220 * u, false);
        }

        /// <summary>How much of everything shows, from 0 to 1. Only this changes during the fade.</summary>
        public static double Opacity(double t)
        {
            return 1 - Ease((t - FadeOutAt) / FadeOutFor);
        }

        /// <summary>How far the dimming of the desktop has come, from 0 to 1.</summary>
        public static double Dim(double t)
        {
            return Ease(t / LinesFor) * Opacity(t);
        }

        /// <summary>Whether the band looks the same as at any later moment, fading aside.</summary>
        public static bool IsStill(double t) { return t >= StillAt; }

        public void Draw(Graphics g, double t)
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            double open = Ease(t / LinesFor);
            float middle = Width / 2f;
            float top = 8 * u, bottom = Height - 8 * u;

            // The tint, strongest in the middle and gone at the edges.
            FillAcross(g, Fade(Tint, open), 0, top, Width, bottom - top);

            float reach = (float)(800 * u * open);
            if (reach >= 1)
            {
                FillAcross(g, Line, middle - reach, top - u, reach * 2, 2 * u);
                FillAcross(g, Line, middle - reach, bottom - u, reach * 2, 2 * u);
                float bar = (float)(100 * u * open);
                using (Brush brush = new SolidBrush(Bright))
                {
                    g.FillRectangle(brush, middle - bar, top - 2.5f * u, bar * 2, 5 * u);
                    g.FillRectangle(brush, middle - bar, bottom - 2.5f * u, bar * 2, 5 * u);
                }
            }

            double shown = Ease((t - TitleAt) / FadeInFor);
            if (shown > 0)
            {
                // Corner marks close in as the title appears.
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
            }

            Paste(g, report, Ease((t - ReportAt) / FadeInFor));
        }

        /// <summary>Spaced-out words, centered in a picture as wide as the band, on a transparent ground.</summary>
        Bitmap Words(string text, float size, float gap, Color color, float centerY, bool hasGlow)
        {
            Bitmap picture = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(picture))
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
                    x += g.MeasureString(letter.ToString(), font, 100000, format).Width + gap;
                }

                RectangleF box = path.GetBounds();
                using (Matrix move = new Matrix())
                {
                    // Too long for the screen: shrink to fit.
                    float fit = Math.Min(1, Width * 0.9f / box.Width);
                    move.Translate(Width / 2f, centerY);
                    move.Scale(fit, fit);
                    move.Translate(-box.X - box.Width / 2, -box.Y - box.Height / 2);
                    path.Transform(move);
                }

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
            return picture;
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

        void Paste(Graphics g, Bitmap picture, double shown)
        {
            if (shown <= 0) return;
            using (ImageAttributes how = new ImageAttributes())
            {
                ColorMatrix matrix = new ColorMatrix();
                matrix.Matrix33 = (float)shown;
                how.SetColorMatrix(matrix);
                g.DrawImage(picture, new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel, how);
            }
        }

        /// <summary>A bar that is solid in the middle and fades out towards both ends.</summary>
        static void FillAcross(Graphics g, Color color, float x, float y, float wide, float tall)
        {
            // The brush is a little wider than the bar, or its first column would wrap around.
            using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(x - 1, y - 1, wide + 2, tall + 2), color, color, 0f))
            {
                ColorBlend blend = new ColorBlend(4);
                Color none = Color.FromArgb(0, color);
                blend.Colors = new[] { none, color, color, none };
                blend.Positions = new[] { 0f, 0.3f, 0.7f, 1f };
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
            title.Dispose();
            report.Dispose();
        }
    }
}
