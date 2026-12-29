using System;
using System.IO;
using System.Media;

namespace MissionStart
{
    /// <summary>
    /// The sound of the animation, one part for each thing that moves. It takes its times from Scene, so the
    /// two stay together. All of it is made here, so there is no audio file.
    /// </summary>
    public sealed class Sound
    {
        const int Rate = 44100;
        const double Seconds = 4.2;
        const double Loudness = 0.30; // of the loudest a sound can be

        readonly double[] mix = new double[(int)(Rate * Seconds)];
        readonly Random random = new Random(6);

        /// <summary>Starts the sound and returns at once. No speakers is no reason to stop.</summary>
        public static SoundPlayer Play(string title)
        {
            try
            {
                SoundPlayer player = new SoundPlayer(new MemoryStream(Wave(title)));
                player.Play();
                return player;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The sound as a WAV file in memory: one channel, 16 bits.</summary>
        public static byte[] Wave(string title)
        {
            Sound sound = new Sound();
            sound.Compose(title);
            return sound.File();
        }

        void Compose(string title)
        {
            // The line shoots out: a quick rising sweep. Then the band opens: a rush of air.
            Tone(Scene.ShootAt, 0.24, 180, 1100, 0.30, 0.10, 5);
            Air(Scene.ShootAt, 0.24, 0.05, 0.40, 0.35);
            Air(Scene.SplitAt, 0.45, 0.30, 0.03, 0.55);
            Tone(Scene.SplitAt, 0.50, 150, 82, 0.35, 0.02, 5);

            // A quiet hum under it all, until the lines shut.
            Hum(Scene.SplitAt, Scene.ShutAt - Scene.SplitAt);

            // A click as each letter locks, stepping up a little each time.
            for (int i = 0; i < title.Length; i++)
                if (title[i] != ' ') Click(Scene.LockAt + i * Scene.LockEach, 1500 + i * 70, 0.42);

            // The flash: a low thump, with overtones that small speakers can play.
            Tone(Scene.FlashAt, 0.55, 130, 46, 1.00, 0.004, 7);
            Tone(Scene.FlashAt, 0.30, 260, 110, 0.40, 0.003, 12);
            Air(Scene.FlashAt, 0.12, 0.35, 0.05, 0.50);
            Tone(Scene.FlashAt, 0.90, 440, 440, 0.07, 0.01, 4);
            Tone(Scene.FlashAt, 0.90, 660, 660, 0.05, 0.01, 4);

            // The parts list checks itself off, climbing a little.
            for (int i = 0; i < 10; i++) Click(Scene.CheckAt(i), 1900 + i * 60, 0.16);

            // The small lines type themselves in.
            for (int i = 0; i < 16; i++) Click(Scene.ReportAt + 0.12 + i * 0.024, 2600 + 500 * random.NextDouble(), 0.05);

            // ONLINE blinks: two short beeps, the second higher.
            Beep(Scene.OnlineAt, 0.07, 880, 0.26);
            Beep(Scene.OnlineAt + 0.12, 0.16, 1175, 0.26);

            // The parts flicker out, then the lines drop shut.
            for (int i = 0; i < 9; i++) Click(Scene.LeaveAt + i * 0.027 + 0.012 * random.NextDouble(), 700 + 900 * random.NextDouble(), 0.09);
            Tone(Scene.ShutAt, 0.26, 620, 95, 0.32, 0.01, 6);
            Air(Scene.ShutAt, 0.16, 0.30, 0.04, 0.30);
            Tone(Scene.ShutAt + 0.12, 0.35, 105, 52, 0.55, 0.004, 9);
        }

        /// <summary>A note that slides between two pitches in hertz, comes in over rise seconds, and dies away.</summary>
        void Tone(double at, double length, double from, double to, double strength, double rise, double fall)
        {
            double turn = 0;
            for (int i = Index(at); i < Index(at + length); i++)
            {
                double t = (double)i / Rate - at, part = Math.Max(0, t / length);
                turn += 2 * Math.PI * from * Math.Pow(to / from, Math.Sqrt(part)) / Rate;
                mix[i] += strength * Edge(t, rise, length) * Math.Exp(-fall * Math.Max(0, t - rise)) * (Math.Sin(turn) + 0.2 * Math.Sin(2 * turn));
            }
        }

        /// <summary>Noise whose sharpness goes from one value to another: 0 is dull, 1 is a hiss.</summary>
        void Air(double at, double length, double from, double to, double strength)
        {
            double soft = 0, softer = 0;
            for (int i = Index(at); i < Index(at + length); i++)
            {
                double part = Math.Max(0, Math.Min(1, ((double)i / Rate - at) / length));
                double sharp = from + (to - from) * part;
                soft += (random.NextDouble() * 2 - 1 - soft) * sharp;
                softer += (soft - softer) * sharp;
                mix[i] += strength * softer * Math.Sin(Math.PI * Math.Sqrt(part));
            }
        }

        void Click(double at, double pitch, double strength)
        {
            for (int i = Index(at); i < Index(at + 0.03); i++)
            {
                double t = (double)i / Rate - at;
                mix[i] += strength * Edge(t, 0.0008, 0.03) * Math.Exp(-190 * t) * (Math.Sin(2 * Math.PI * pitch * t) + 0.35 * (random.NextDouble() * 2 - 1));
            }
        }

        void Beep(double at, double length, double pitch, double strength)
        {
            for (int i = Index(at); i < Index(at + length); i++)
            {
                double t = (double)i / Rate - at, turn = 2 * Math.PI * pitch * t;
                mix[i] += strength * Edge(t, 0.004, length) * Math.Exp(-5 * t) * (Math.Sin(turn) + 0.18 * Math.Sin(3 * turn));
            }
        }

        void Hum(double at, double length)
        {
            for (int i = Index(at); i < Index(at + length); i++)
            {
                double t = (double)i / Rate - at, turn = 2 * Math.PI * 110 * t;
                double swell = Math.Min(1, t / 0.4) * Math.Min(1, (length - t) / 0.2);
                mix[i] += 0.075 * Math.Max(0, swell) * (Math.Sin(turn) + 0.6 * Math.Sin(turn * 1.503) + 0.3 * Math.Sin(turn * 2.004));
            }
        }

        /// <summary>Eases a sound in and out, or its ends would crackle.</summary>
        static double Edge(double t, double rise, double length)
        {
            return Math.Max(0, Math.Min(1, t / rise)) * Math.Max(0, Math.Min(1, (length - t) / Math.Min(0.03, length / 3)));
        }

        int Index(double seconds) { return Math.Min(mix.Length, (int)Math.Ceiling(seconds * Rate)); }

        byte[] File()
        {
            double peak = 0;
            for (int i = 0; i < mix.Length; i++)
            {
                mix[i] = Math.Tanh(mix[i]); // rounds off the loudest moments
                peak = Math.Max(peak, Math.Abs(mix[i]));
            }

            MemoryStream wave = new MemoryStream();
            BinaryWriter write = new BinaryWriter(wave);
            int size = mix.Length * 2;
            write.Write("RIFF".ToCharArray());
            write.Write(36 + size);
            write.Write("WAVEfmt ".ToCharArray());
            write.Write(16);
            write.Write((short)1);
            write.Write((short)1);
            write.Write(Rate);
            write.Write(Rate * 2);
            write.Write((short)2);
            write.Write((short)16);
            write.Write("data".ToCharArray());
            write.Write(size);
            foreach (double sample in mix) write.Write((short)(sample / peak * Loudness * short.MaxValue));
            return wave.ToArray();
        }
    }
}
