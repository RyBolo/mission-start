using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace BetterStartup
{
    /// <summary>
    /// A line drawing of a part of a mech, pulled apart, from mechs.txt, which is built into the program.
    /// tools/mechs.py makes that file and says how it is laid out.
    /// </summary>
    public sealed class Schematic
    {
        public sealed class Stroke
        {
            /// <summary>0 for an outline, 1 for an edge, 2 for a fine detail.</summary>
            public int Weight;
            /// <summary>x from -100 to 100, y from 0 to 200.</summary>
            public PointF[] Points;
        }

        public readonly string Name;
        public readonly List<Stroke> Strokes = new List<Stroke>();

        Schematic(string name) { Name = name; }

        /// <summary>One of the drawings, picked at random.</summary>
        public static Schematic Pick()
        {
            List<Schematic> all = All();
            return all[Chance.Below(all.Count)];
        }

        public static List<Schematic> All()
        {
            List<Schematic> all = new List<Schematic>();
            using (Stream file = typeof(Schematic).Assembly.GetManifestResourceStream("mechs.txt"))
            using (StreamReader reader = new StreamReader(file))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith("= ")) all.Add(new Schematic(line.Substring(2)));
                    else if (line != "") all[all.Count - 1].Strokes.Add(Read(line));
                }
            }
            return all;
        }

        static Stroke Read(string line)
        {
            string[] parts = line.Split(' ');
            PointF[] points = new PointF[parts.Length - 1];
            for (int i = 0; i < points.Length; i++)
            {
                string[] both = parts[i + 1].Split(',');
                points[i] = new PointF(int.Parse(both[0]) / 10f, int.Parse(both[1]) / 10f);
            }
            return new Stroke { Weight = int.Parse(parts[0]), Points = points };
        }

        /// <summary>The first part of a stroke, as a pen would have drawn it so far.</summary>
        public static PointF[] Traced(PointF[] points, double part)
        {
            if (part >= 1) return points;
            double left = 0;
            for (int i = 1; i < points.Length; i++) left += Distance(points[i - 1], points[i]);
            left *= part;

            List<PointF> drawn = new List<PointF> { points[0] };
            for (int i = 1; i < points.Length && left > 0; i++)
            {
                double step = Distance(points[i - 1], points[i]);
                float share = (float)Math.Min(1, step == 0 ? 1 : left / step);
                drawn.Add(new PointF(
                    points[i - 1].X + (points[i].X - points[i - 1].X) * share,
                    points[i - 1].Y + (points[i].Y - points[i - 1].Y) * share));
                left -= step;
            }
            return drawn.ToArray();
        }

        static double Distance(PointF a, PointF b)
        {
            return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        }
    }
}
