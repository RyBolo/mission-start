using System;
using System.Collections.Generic;
using System.Drawing;

namespace BetterStartup
{
    /// <summary>
    /// Line drawings of a mech and its parts, made for this project. Each stroke is a list of x,y points,
    /// with x from -100 to 100 and y from 0 to 200. The letters before the points mean:
    /// m also draw it mirrored, c join the last point to the first, d a fine detail, o a circle (x,y then radius).
    /// </summary>
    public sealed class Schematic
    {
        public sealed class Stroke
        {
            public PointF[] Points;
            public bool IsDetail;
        }

        public readonly string Name;
        public readonly List<Stroke> Strokes = new List<Stroke>();

        public static readonly Schematic[] All =
        {
            new Schematic("FRAME",
                "m 0,8 8,9 13,17 10,28 0,31", "md 0,19 10,17", "- 10,10 18,-6",
                "m 0,33 14,31 27,37 31,53 21,75 11,85 0,85", "md 0,45 14,41 20,55 9,67 0,67",
                "mc 33,33 53,29 63,39 59,59 39,61 32,51", "md 39,40 56,37", "md 39,48 57,46",
                "mc 43,62 56,61 55,78 45,78", "mc 41,80 60,79 65,111 57,121 43,118", "md 47,88 56,88 58,106",
                "mc 45,121 56,124 54,134 46,132",
                "m 0,87 12,87 18,96 10,105 0,107",
                "mc 12,99 30,97 36,111 32,139 18,139 10,115", "md 18,108 28,107 27,130",
                "mc 17,141 34,141 38,150 26,158 14,150",
                "mc 14,155 26,161 39,154 45,185 36,191 16,190 11,170", "md 19,168 34,167 37,182",
                "mc 13,192 40,193 51,203 7,203",
                "c 36,27 36,3 60,3 63,27", "d 44,3 44,27", "d 52,3 53,27", "c -41,29 -47,-8 -39,-10 -33,29",
                "c 60,120 68,119 70,176 63,177", "- 66,177 67,192"),
            new Schematic("HEAD",
                "m 0,30 22,28 48,44 62,74 58,112 40,140 26,168 0,174", "m 0,30 7,10 15,28",
                "m 0,92 20,88 50,78 54,92 22,104 0,108", "mo 34,92 5", "m 0,62 26,60 57,70",
                "md 58,112 36,118 24,144 26,168", "md 0,126 18,124", "md 0,136 17,134", "md 0,146 15,144",
                "mc 62,74 78,78 80,108 59,112", "md 68,84 70,104",
                "c 64,72 78,56 92,6 84,4 62,52", "m 18,172 22,194 0,196", "md 0,40 14,40 22,54"),
            new Schematic("CORE",
                "m 0,20 30,16 62,34 82,60 77,96 52,130 36,170 0,178", "m 14,18 18,4 0,2",
                "m 0,50 24,46 36,70 22,100 0,106", "md 0,60 18,57 26,71 16,91 0,95",
                "mc 46,46 70,62 66,88 46,80", "md 50,56 66,66", "md 50,64 66,74", "md 50,72 65,82",
                "mo 91,72 10", "mc 60,30 70,6 86,10 80,46", "md 73,12 72,36",
                "md 52,130 24,118 0,120", "md 40,156 22,142 0,144", "mc 20,178 26,196 8,198 8,179"),
            new Schematic("LEGS",
                "m 0,8 22,8 32,24 18,44 0,48", "md 0,18 14,18 18,28 0,36", "mo 41,26 10",
                "mc 30,40 58,34 70,60 62,94 40,96 26,66", "md 40,50 54,47 60,64 54,84",
                "mo 52,105 10", "mc 36,116 68,112 83,158 75,179 45,178 33,146",
                "md 46,128 62,125 70,154", "md 44,164 74,163", "mc 40,182 77,183 97,198 28,198", "md 52,183 48,198",
                "mc 72,112 88,104 94,130 80,140"),
            new Schematic("RIFLE",
                "c -58,84 -38,84 -34,74 40,74 46,84 84,86 97,96 97,120 82,120 70,104 44,106 36,110 -36,108 -40,100 -58,100",
                "c -98,88 -58,88 -58,96 -98,96", "c -100,85 -90,85 -90,99 -100,99", "d -84,88 -84,96", "d -74,88 -74,96",
                "c -14,110 10,110 4,150 -20,148", "d -14,122 7,122", "d -16,134 5,134",
                "c 40,108 54,106 63,140 50,143", "- 14,110 18,122 42,120",
                "c -22,74 -18,58 26,58 30,74", "o -10,66 5", "d 0,62 22,62", "d 0,70 24,70",
                "d -28,84 34,84", "d -28,98 34,98", "c -8,87 14,87 14,95 -8,95"),
            new Schematic("MISSILES",
                "c -60,26 60,26 72,38 72,146 60,158 -60,158 -72,146 -72,38",
                "o -42,56 14", "o 0,56 14", "o 42,56 14", "o -42,92 14", "o 0,92 14", "o 42,92 14", "o -42,128 14", "o 0,128 14", "o 42,128 14",
                "do -42,56 5", "do 0,56 5", "do 42,56 5", "do -42,92 5", "do 0,92 5", "do 42,92 5", "do -42,128 5", "do 0,128 5", "do 42,128 5",
                "c -20,158 20,158 28,184 -28,184", "mc 72,60 88,68 88,116 72,124", "d -40,26 -34,12 34,12 40,26"),
        };

        Schematic(string name, params string[] strokes)
        {
            Name = name;
            foreach (string stroke in strokes) Add(stroke);
        }

        void Add(string text)
        {
            string[] parts = text.Split(' ');
            string kind = parts[0];
            List<PointF> points = new List<PointF>();
            if (kind.Contains("o"))
            {
                PointF center = Point(parts[1]);
                float radius = float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
                for (int i = 0; i <= 24; i++)
                    points.Add(new PointF(center.X + radius * (float)Math.Cos(i * Math.PI / 12), center.Y + radius * (float)Math.Sin(i * Math.PI / 12)));
            }
            else
            {
                for (int i = 1; i < parts.Length; i++) points.Add(Point(parts[i]));
                if (kind.Contains("c")) points.Add(points[0]);
            }

            Strokes.Add(new Stroke { Points = points.ToArray(), IsDetail = kind.Contains("d") });
            if (kind.Contains("m"))
                Strokes.Add(new Stroke
                {
                    Points = points.ConvertAll(delegate(PointF p) { return new PointF(-p.X, p.Y); }).ToArray(),
                    IsDetail = kind.Contains("d")
                });
        }

        static PointF Point(string text)
        {
            string[] both = text.Split(',');
            return new PointF(int.Parse(both[0]), int.Parse(both[1]));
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
