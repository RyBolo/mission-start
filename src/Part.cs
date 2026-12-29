using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;

namespace MissionStart
{
    /// <summary>
    /// One part of the mech, from the src/parts folder, which is built into the program.
    /// tools/bake.js makes that folder from the AC Parts Sheet wallpaper.
    /// </summary>
    public sealed class Part
    {
        public sealed class Label
        {
            public string Number, Name;
            /// <summary>The point it names, from 0 to 1 across and down the picture.</summary>
            public PointF At;
        }

        public string Number, Name, Code, Mass, Wide, Tall;
        public int Power;
        /// <summary>Labels above and below, for long parts. Otherwise they go on both sides.</summary>
        public bool IsLong;
        public readonly List<Label> Labels = new List<Label>();

        /// <summary>All of them, in the order of the parts list.</summary>
        public static List<Part> All()
        {
            List<Part> all = new List<Part>();
            using (Stream file = Open("parts.txt"))
            using (StreamReader reader = new StreamReader(file))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] q = line.Split('|');
                    if (q[0] == "part")
                        all.Add(new Part { Number = q[1], Name = q[2], Code = q[3], Mass = q[4], Power = int.Parse(q[5]), IsLong = q[6] == "tb", Wide = q[7], Tall = q[8] });
                    else if (q[0] == "label")
                        all[all.Count - 1].Labels.Add(new Label { Number = q[1], Name = q[2], At = new PointF(Number01(q[3]), Number01(q[4])) });
                }
            }
            return all;
        }

        static float Number01(string text) { return float.Parse(text, CultureInfo.InvariantCulture); }

        static Stream Open(string name) { return typeof(Part).Assembly.GetManifestResourceStream(name); }

        /// <summary>A picture from the folder, scaled once to the size it is shown at.</summary>
        public static Bitmap Picture(string name, float fitWide, float fitTall)
        {
            using (Stream file = Open(name + ".png"))
            using (Bitmap full = new Bitmap(file))
            {
                float scale = Math.Min(fitWide / full.Width, fitTall / full.Height);
                Bitmap made = new Bitmap(Math.Max(1, (int)(full.Width * scale)), Math.Max(1, (int)(full.Height * scale)), PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(made))
                using (ImageAttributes how = new ImageAttributes())
                {
                    how.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY); // or the edges would fade
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    g.DrawImage(full, new Rectangle(0, 0, made.Width, made.Height), 0, 0, full.Width, full.Height, GraphicsUnit.Pixel, how);
                }
                return made;
            }
        }
    }
}
