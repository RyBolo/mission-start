using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("MissionStart")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace MissionStart
{
    /// <summary>A window you can see but not touch: clicks and keys go to whatever is behind it.</summary>
    public class Overlay : Form
    {
        const int Layered = 0x80000, ClickThrough = 0x20, NoTaskSwitcher = 0x80, NeverFocused = 0x8000000, OnTop = 0x8;

        protected Overlay(Rectangle place)
        {
            Text = "MissionStart";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            Bounds = place;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams made = base.CreateParams;
                made.ExStyle |= Layered | ClickThrough | NoTaskSwitcher | NeverFocused | OnTop;
                return made;
            }
        }
    }

    /// <summary>Darkens the desktop a little, so the words stand out on any wallpaper.</summary>
    public sealed class Dimmer : Overlay
    {
        public Dimmer(Rectangle screen) : base(screen)
        {
            BackColor = Scene.Night;
            Opacity = 0;
        }
    }

    /// <summary>Plays the band over the main screen, then closes, which ends the program.</summary>
    public sealed class Band : Overlay
    {
        readonly Scene scene;
        readonly Dimmer dimmer;
        readonly Stopwatch clock = new Stopwatch();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly IntPtr canvas, bits, before;
        readonly Bitmap picture;
        readonly Graphics graphics;
        bool isStill;

        public Band(Rectangle screen, Scene scene)
            : base(new Rectangle(screen.X, screen.Y + (screen.Height - scene.Height) / 2, scene.Width, scene.Height))
        {
            this.scene = scene;
            dimmer = new Dimmer(screen);
            Owner = dimmer; // keeps the words above the dimming

            // One picture that both the drawing code and Windows can use, so nothing is copied.
            BitmapInfo info = new BitmapInfo();
            info.Size = 40;
            info.Width = scene.Width;
            info.Height = -scene.Height; // top row first
            info.Planes = 1;
            info.BitCount = 32;
            IntPtr pixels;
            canvas = CreateCompatibleDC(IntPtr.Zero);
            bits = CreateDIBSection(canvas, ref info, 0, out pixels, IntPtr.Zero, 0);
            if (bits == IntPtr.Zero) throw new Win32Exception();
            before = SelectObject(canvas, bits);
            picture = new Bitmap(scene.Width, scene.Height, scene.Width * 4, PixelFormat.Format32bppPArgb, pixels);
            graphics = Graphics.FromImage(picture);

            timer.Interval = 15;
            timer.Tick += delegate { Step(); };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            clock.Start();
            Step();
            timer.Start();
        }

        void Step()
        {
            double t = clock.Elapsed.TotalSeconds;
            if (t >= Scene.Length)
            {
                timer.Stop();
                Close();
                return;
            }

            dimmer.Opacity = Scene.Dimming * Scene.Open(t);

            // While nothing moves, what is on screen can stay.
            bool wasStill = isStill;
            isStill = Scene.IsStill(t);
            if (wasStill && isStill) return;
            scene.Draw(graphics, t);
            graphics.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);

            Point place = Location, from = Point.Empty;
            Size size = new Size(scene.Width, scene.Height);
            Blend blend = new Blend();
            blend.Alpha = 255;
            blend.Format = 1; // each pixel has its own transparency
            if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref place, ref size, canvas, ref from, 0, ref blend, 2))
                throw new Win32Exception();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                graphics.Dispose();
                picture.Dispose();
                SelectObject(canvas, before);
                DeleteObject(bits);
                DeleteDC(canvas);
            }
            base.Dispose(disposing);
        }

        [STAThread]
        static void Main(string[] options)
        {
            // Whatever goes wrong, never stay on the screen.
            using (new System.Threading.Timer(delegate { Environment.Exit(1); }, null, 10000, Timeout.Infinite))
            {
                try
                {
                    if (!WantsAnimation()) return;
                    SetProcessDPIAware();
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    Rectangle screen = Screen.PrimaryScreen.Bounds;
                    string title = Title.At(DateTime.Now.Hour);
                    System.Collections.Generic.List<Part> parts = Part.All();
                    using (Scene scene = new Scene(screen.Width, screen.Height, title, Report.Read(),
                        Tip.Pick(), parts, Chance.Below(parts.Count), DateTime.Now))
                    using (Band band = new Band(screen, scene))
                    {
                        band.dimmer.Show();
                        bool isSilent = Array.IndexOf(options, "silent") >= 0;
                        using (isSilent ? null : Sound.Play(title)) Application.Run(band);
                    }
                }
                catch (Exception problem)
                {
                    Console.Error.WriteLine(problem); // seen only when run from a console
                    Environment.Exit(1);
                }
            }
        }

        /// <summary>Follows the "Animation effects" switch in the Windows accessibility settings.</summary>
        static bool WantsAnimation()
        {
            bool isOn = true;
            return !SystemParametersInfo(0x1042, 0, ref isOn, 0) || isOn;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfo
        {
            public int Size, Width, Height;
            public short Planes, BitCount;
            public int Compression, ImageSize, XPerMeter, YPerMeter, Used, Important, Colors;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Blend
        {
            public byte Operation, Flags, Alpha, Format;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point place, ref Size size,
            IntPtr source, ref Point from, int key, ref Blend blend, int flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SystemParametersInfo(uint action, uint param, [MarshalAs(UnmanagedType.Bool)] ref bool value, uint flags);

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateCompatibleDC(IntPtr like);

        [DllImport("gdi32.dll", SetLastError = true)]
        static extern IntPtr CreateDIBSection(IntPtr canvas, ref BitmapInfo info, uint usage, out IntPtr pixels, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        static extern IntPtr SelectObject(IntPtr canvas, IntPtr thing);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool DeleteObject(IntPtr thing);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool DeleteDC(IntPtr canvas);
    }
}
