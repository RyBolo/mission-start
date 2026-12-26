using System;
using System.IO;
using System.Media;

namespace BetterStartup
{
    /// <summary>One quiet, low chord with a soft rush of air. Made here, so there is no audio file.</summary>
    public static class Sound
    {
        const int Rate = 22050;
        const double Seconds = 2.4;
        const double Loudness = 0.22; // of the loudest a sound can be

        // Pitch in hertz, when it comes in, and how strong it is.
        static readonly double[][] Notes =
        {
            new[] { 110.0, 0.00, 1.0 },
            new[] { 164.8, 0.00, 0.6 },
            new[] { 220.0, 0.30, 0.6 }, // as the title appears
            new[] { 329.6, 0.60, 0.3 }, // as the small line appears
        };

        /// <summary>Starts the sound and returns at once. No speakers is no reason to stop.</summary>
        public static SoundPlayer Play()
        {
            try
            {
                SoundPlayer player = new SoundPlayer(new MemoryStream(Wave()));
                player.Play();
                return player;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The sound as a WAV file in memory: one channel, 16 bits.</summary>
        public static byte[] Wave()
        {
            double[] samples = new double[(int)(Rate * Seconds)];
            Random random = new Random(6);
            double air = 0, peak = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double t = (double)i / Rate;
                double sum = 0;
                foreach (double[] note in Notes)
                {
                    double at = t - note[1];
                    if (at <= 0) continue;
                    double swell = Math.Min(1, at / 0.12) * Math.Exp(-at * 1.6);
                    double turn = 2 * Math.PI * note[0] * at;
                    sum += note[2] * swell * (Math.Sin(turn) + 0.25 * Math.Sin(turn * 2));
                }

                // Noise with the sharpness taken off, rising and falling as the lines slide out.
                air += (random.NextDouble() * 2 - 1 - air) * 0.12;
                if (t < 0.5) sum += air * 0.9 * Math.Pow(Math.Sin(Math.PI * t / 0.5), 2);

                samples[i] = sum * Math.Min(1, (Seconds - t) / 0.4); // ends in silence, not a click
                peak = Math.Max(peak, Math.Abs(samples[i]));
            }

            MemoryStream wave = new MemoryStream();
            BinaryWriter write = new BinaryWriter(wave);
            int size = samples.Length * 2;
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
            foreach (double sample in samples) write.Write((short)(sample / peak * Loudness * short.MaxValue));
            return wave.ToArray();
        }
    }
}
