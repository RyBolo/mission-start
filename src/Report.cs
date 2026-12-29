using System;
using System.Collections.Generic;
using System.IO;

namespace MissionStart
{
    /// <summary>What the big words say, by the hour on the PC's clock.</summary>
    public static class Title
    {
        public static string At(int hour)
        {
            if (hour < 5 || hour >= 22) return "NIGHT OPERATION";
            if (hour < 12) return "MISSION START";
            if (hour < 18) return "SORTIE READY";
            return "COMBAT READY";
        }
    }

    /// <summary>What the title block says about this PC.</summary>
    public sealed class Report
    {
        const double LowDiskShare = 0.10;

        public readonly string Machine, Drive;
        public readonly bool IsWarning;

        public Report(string machine, string drive, bool isWarning)
        {
            Machine = machine;
            Drive = drive;
            IsWarning = isWarning;
        }

        /// <summary>The PC's name and the free space on the Windows drive. Warns when it is nearly full.</summary>
        public static Report Read()
        {
            string pc = Environment.MachineName.ToUpperInvariant();
            try
            {
                DriveInfo drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                bool isLow = drive.AvailableFreeSpace < drive.TotalSize * LowDiskShare;
                long free = drive.AvailableFreeSpace / (1024 * 1024 * 1024);
                return new Report(pc, (isLow ? "LOW: " : "") + free + " GB FREE", isLow);
            }
            catch (Exception)
            {
                return new Report(pc, "NOT READ", false); // could not look, so claim nothing
            }
        }
    }

    /// <summary>The random line at the bottom.</summary>
    public static class Tip
    {
        public static string Pick()
        {
            List<string> tips = All();
            return tips[Chance.Below(tips.Count)];
        }

        /// <summary>The lines of tips.txt, which is built into the program.</summary>
        public static List<string> All()
        {
            List<string> tips = new List<string>();
            using (Stream file = typeof(Tip).Assembly.GetManifestResourceStream("tips.txt"))
            using (StreamReader reader = new StreamReader(file))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line != "" && !line.StartsWith("#")) tips.Add(line.ToUpperInvariant());
                }
            }
            if (tips.Count == 0) tips.Add("AWAITING ORDERS");
            return tips;
        }
    }

    public static class Chance
    {
        // Seeded this way, since the PC's timer reads much the same at every start.
        static readonly Random random = new Random(Guid.NewGuid().GetHashCode());

        public static int Below(int count) { return random.Next(count); }
    }
}
