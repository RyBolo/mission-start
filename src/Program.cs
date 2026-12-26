using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("BetterStartup")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace BetterStartup
{
    /// <summary>Plays the start-up over the main screen, then the program ends.</summary>
    public sealed class Player : Form
    {
        readonly Scene scene;
        readonly Stopwatch clock = new Stopwatch();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

        Player(Rectangle screen)
        {
            Text = "BetterStartup";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = screen;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            scene = new Scene(screen.Width, screen.Height, Checks.Read());
            timer.Interval = 15;
            timer.Tick += delegate { Step(); };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate(); // so a key press can skip it
            clock.Start();
            timer.Start();
        }

        void Step()
        {
            double t = clock.Elapsed.TotalSeconds;
            if (t >= scene.Length)
            {
                Close();
                return;
            }

            Rectangle visible = scene.Visible(t);
            if (visible.Size != ClientSize)
            {
                Region old = Region;
                Region = new Region(visible);
                if (old != null) old.Dispose();
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            scene.Draw(e.Graphics, clock.Elapsed.TotalSeconds);
        }

        // Any key or click skips it.
        protected override void OnKeyDown(KeyEventArgs e) { Close(); }
        protected override void OnMouseDown(MouseEventArgs e) { Close(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                scene.Dispose();
            }
            base.Dispose(disposing);
        }

        [STAThread]
        static void Main()
        {
            // Whatever goes wrong, never stay on the screen.
            using (new System.Threading.Timer(delegate { Environment.Exit(1); }, null, 15000, Timeout.Infinite))
            {
                try
                {
                    if (!WantsAnimation()) return;
                    SetProcessDPIAware();
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    Application.Run(new Player(Screen.PrimaryScreen.Bounds));
                }
                catch (Exception)
                {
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

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SystemParametersInfo(uint action, uint param, [MarshalAs(UnmanagedType.Bool)] ref bool value, uint flags);
    }
}
