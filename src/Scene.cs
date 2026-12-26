using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace BetterStartup
{
    /// <summary>
    /// Draws the start-up at any moment. The look comes from mission-complete:
    /// a spark opens the screen, a reticle locks on while the checks run,
    /// MISSION START comes up, and the screen switches off like an old television.
    /// </summary>
    public sealed class Scene : IDisposable
    {
        // All times are in seconds.
        const double SparkFor = 0.25;
        const double OpenFor = 0.25;
        const double AimAt = 0.50;
        const double ChecksAt = 0.70;
        const double CheckFor = 0.26;
        const double LockFor = 0.80;
        const double TitleFor = 1.10;
        const double OffFor = 0.50;

        const string Title = "MISSION START";
        const string Noise = "#%&/<>*+=0123456789";

        static readonly Color Panel = Color.FromArgb(15, 11, 10);
        static readonly Color Grid = Color.FromArgb(42, 31, 26);
        static readonly Color Red = Color.FromArgb(217, 35, 47);
        static readonly Color Amber = Color.FromArgb(255, 181, 46);
        static readonly Color Dim = Color.FromArgb(138, 106, 58);
        static readonly Color Faint = Color.FromArgb(58, 42, 24);
        static readonly Color Green = Color.FromArgb(95, 211, 141);

        readonly List<Check> checks;
        readonly int width, height;
        readonly float u; // one pixel on a 1920 by 1080 screen
        readonly Font small, body, title;
        readonly StringFormat format;
        readonly float smallCell, bodyCell, titleCell;

        public Scene(int width, int height, List<Check> checks)
        {
            this.width = width;
            this.height = height;
            this.checks = checks;
            u = Math.Min(width / 1920f, height / 1080f);
            small = MakeFont(18 * u);
            body = MakeFont(24 * u);
            title = MakeFont(92 * u);
            format = new StringFormat(StringFormat.GenericTypographic);
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(one))
            {
                smallCell = Cell(g, small);
                bodyCell = Cell(g, body);
                titleCell = Cell(g, title);
            }
        }

        double LockAt { get { return ChecksAt + checks.Count * CheckFor + 0.15; } }
        double TitleAt { get { return LockAt + LockFor; } }
        double OffAt { get { return TitleAt + TitleFor; } }

        /// <summary>When it is all over.</summary>
        public double Length { get { return OffAt + OffFor; } }

        /// <summary>The part of the screen still covered. It shrinks to nothing, uncovering the desktop.</summary>
        public Rectangle Visible(double t)
        {
            if (t < OffAt) return new Rectangle(0, 0, width, height);
            double at = Math.Min(1, (t - OffAt) / OffFor);
            double thin = Math.Max(4, 6 * u);
            // First the picture collapses to a bright line, then the line to a dot.
            double tall = at < 0.55 ? Math.Max(thin, height * Math.Pow(1 - at / 0.55, 2)) : thin;
            double wide = at < 0.55 ? width : Math.Max(2, width * Math.Pow(1 - (at - 0.55) / 0.45, 2));
            return new Rectangle((int)((width - wide) / 2), (int)((height - tall) / 2), (int)wide, (int)tall);
        }

        public void Draw(Graphics g, double t)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            if (t >= OffAt)
            {
                Rectangle left = Visible(t);
                double glow = Math.Min(1, (t - OffAt) / (OffFor * 0.55));
                g.Clear(Mix(Panel, Color.White, glow * glow));
                Fill(g, Amber, left.X, left.Y, left.Width, 3 * u);
                Fill(g, Amber, left.X, left.Bottom - 3 * u, left.Width, 3 * u);
                return;
            }

            if (t < SparkFor)
            {
                g.Clear(Color.Black);
                float reach = (float)(width * t / SparkFor);
                Fill(g, Color.White, (width - reach) / 2, height / 2f - 2 * u, reach, 4 * u);
                return;
            }

            g.Clear(Panel);
            Backdrop(g, t);
            if (t >= TitleAt) DrawTitle(g, t - TitleAt);
            else if (t >= AimAt) Hangar(g, t);

            if (t < SparkFor + OpenFor)
            {
                float open = (float)(height / 2f * (t - SparkFor) / OpenFor);
                Fill(g, Color.Black, 0, 0, width, height / 2f - open);
                Fill(g, Color.Black, 0, height / 2f + open, width, height);
                Fill(g, Amber, 0, height / 2f - open - 2 * u, width, 4 * u);
                Fill(g, Amber, 0, height / 2f + open - 2 * u, width, 4 * u);
            }
        }

        void Backdrop(Graphics g, double t)
        {
            float step = 96 * u;
            using (Pen pen = new Pen(Grid, Math.Max(1, 2 * u)))
            {
                for (float y = step; y < height - step / 2; y += step)
                    for (float x = step / 2; x < width; x += step)
                    {
                        g.DrawLine(pen, x - 6 * u, y, x + 6 * u, y);
                        g.DrawLine(pen, x, y - 6 * u, x, y + 6 * u);
                    }
            }

            // Hazard stripes sliding along the edges.
            float band = 18 * u, slant = 36 * u;
            float slide = (float)(t * 40 * u % (slant * 2));
            using (Brush brush = new SolidBrush(Faint))
                for (float x = -slant * 3; x < width + slant * 2; x += slant * 2)
                {
                    Stripe(g, brush, x + slide, 0, slant, band);
                    Stripe(g, brush, x + slide, height - band, slant, band);
                }
        }

        static void Stripe(Graphics g, Brush brush, float x, float y, float slant, float band)
        {
            g.FillPolygon(brush, new[]
            {
                new PointF(x + band, y), new PointF(x + band + slant, y),
                new PointF(x + slant, y + band), new PointF(x, y + band)
            });
        }

        /// <summary>The reticle, and beside it what the PC runs on.</summary>
        void Hangar(Graphics g, double t)
        {
            float size = 460 * u, gap = 90 * u, info = 860 * u;
            float left = (width - size - gap - info) / 2;
            float side = left + size + gap;
            bool isLocked = t >= LockAt;
            Reticle(g, left + size / 2, height / 2f, size / 2, t);

            float row = 50 * u;
            float top = height / 2f - (checks.Count + 1) * row / 2;
            float valueAt = side + 170 * u;
            int room = (int)((info - 170 * u - 80 * u) / bodyCell);

            for (int i = 0; i < checks.Count; i++)
            {
                double at = (t - ChecksAt - i * CheckFor) / CheckFor;
                if (at <= 0) break;
                Check check = checks[i];
                float y = top + i * row;
                string value = check.Value.Length > room ? check.Value.Substring(0, room - 3) + "..." : check.Value;
                int solved = (int)(Math.Min(1, at) * value.Length);
                Write(g, check.Label, body, Dim, side, y);
                Write(g, value.Substring(0, solved), body, Amber, valueAt, y);
                Write(g, Scramble(value.Length - solved, t), body, Red, valueAt + solved * bodyCell, y);
                string status = at < 1 ? ".." : check.Status;
                Write(g, status, body, at < 1 ? Dim : check.IsOk ? Green : Red, side + info - status.Length * bodyCell, y);
            }

            float foot = top + checks.Count * row + 14 * u;
            if (isLocked)
            {
                bool isFine = checks.TrueForAll(delegate(Check c) { return c.IsOk; });
                Color color = t - LockAt < 0.15 ? Color.White : isFine ? Green : Red;
                Write(g, isFine ? "ALL SYSTEMS NOMINAL" : "CAUTION: CHECK SYSTEMS", body, color, side, foot);
                return;
            }

            double part = Math.Max(0, Math.Min(1, (t - AimAt) / (LockAt - AimAt)));
            float bar = info - 90 * u;
            Fill(g, Faint, side, foot + 8 * u, bar, 14 * u);
            Fill(g, Amber, side, foot + 8 * u, (float)(bar * part), 14 * u);
            string percent = (int)(part * 100) + "%";
            Write(g, percent, small, Amber, side + info - percent.Length * smallCell, foot + 3 * u);
        }

        void Reticle(Graphics g, float x, float y, float radius, double t)
        {
            bool isLocked = t >= LockAt;
            double aim = Math.Max(0, Math.Min(1, (t - AimAt) / (LockAt - AimAt)));
            aim = aim * aim * (3 - 2 * aim);
            Color color = !isLocked ? Amber : t - LockAt < 0.15 ? Color.White : Red;
            Color quiet = isLocked ? color : Dim;
            float turn = (float)(Math.Min(t, LockAt) * 80);
            float inner = radius * (float)(0.85 - aim * 0.4);

            using (Pen thick = new Pen(quiet, 8 * u))
            using (Pen thin = new Pen(quiet, 3 * u))
            using (Pen lead = new Pen(color, 6 * u))
            {
                for (int i = 0; i < 3; i++)
                {
                    Arc(g, thick, x, y, radius, turn + i * 120, 84);
                    Arc(g, thin, x, y, radius * 0.92f, -turn * 1.5f + i * 120, 50);
                }

                Arc(g, lead, x, y, inner, 0, 360);
                for (int i = 0; i < 4; i++)
                {
                    float dx = i == 0 ? 1 : i == 2 ? -1 : 0, dy = i == 1 ? 1 : i == 3 ? -1 : 0;
                    g.DrawLine(thin, x + dx * inner * 0.6f, y + dy * inner * 0.6f, x + dx * radius, y + dy * radius);
                }
            }

            float dot = isLocked ? 26 * u : 7 * u;
            using (Brush brush = new SolidBrush(color)) g.FillEllipse(brush, x - dot, y - dot, dot * 2, dot * 2);
            if (isLocked) Write(g, "LOCKED", small, color, x - 3 * smallCell, y + radius + 18 * u);
        }

        void DrawTitle(Graphics g, double at)
        {
            float spacing = titleCell * 1.35f;
            float x = width / 2f - (spacing * (Title.Length - 1) + titleCell) / 2;
            float y = height / 2f - title.Height / 2f;
            Color color = Mix(Panel, Color.White, Math.Min(1, at / 0.3));
            for (int i = 0; i < Title.Length; i++) Write(g, Title.Substring(i, 1), title, color, x + i * spacing, y);

            double grow = Math.Min(1, at / 0.35);
            float reach = (float)(1240 * u * (1 - (1 - grow) * (1 - grow)));
            Fill(g, Red, (width - reach) / 2, height / 2f - 105 * u, reach, 5 * u);
            Fill(g, Red, (width - reach) / 2, height / 2f + 100 * u, reach, 5 * u);
        }

        void Write(Graphics g, string text, Font font, Color color, float x, float y)
        {
            if (text.Length == 0) return;
            using (Brush brush = new SolidBrush(color)) g.DrawString(text, font, brush, x, y, format);
        }

        static void Fill(Graphics g, Color color, float x, float y, float wide, float tall)
        {
            using (Brush brush = new SolidBrush(color)) g.FillRectangle(brush, x, y, wide, tall);
        }

        static void Arc(Graphics g, Pen pen, float x, float y, float radius, float from, float sweep)
        {
            g.DrawArc(pen, x - radius, y - radius, radius * 2, radius * 2, from, sweep);
        }

        static string Scramble(int length, double t)
        {
            char[] text = new char[length];
            int tick = (int)(t * 20);
            for (int i = 0; i < length; i++)
            {
                double wave = Math.Sin(tick * 12.9898 + i * 78.233) * 43758.5453;
                text[i] = Noise[(int)((wave - Math.Floor(wave)) * Noise.Length)];
            }
            return new string(text);
        }

        static Color Mix(Color from, Color to, double part)
        {
            return Color.FromArgb(
                (int)(from.R + (to.R - from.R) * part),
                (int)(from.G + (to.G - from.G) * part),
                (int)(from.B + (to.B - from.B) * part));
        }

        static Font MakeFont(float size)
        {
            // Consolas comes with Windows. Without it, any fixed-width font will do.
            Font font = new Font("Consolas", size, FontStyle.Bold, GraphicsUnit.Pixel);
            if (font.Name == "Consolas") return font;
            font.Dispose();
            return new Font(FontFamily.GenericMonospace, size, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        float Cell(Graphics g, Font font)
        {
            return g.MeasureString("MMMMMMMMMM", font, 100000, format).Width / 10;
        }

        public void Dispose()
        {
            small.Dispose();
            body.Dispose();
            title.Dispose();
            format.Dispose();
        }
    }
}
