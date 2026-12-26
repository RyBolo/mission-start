using System;
using System.Collections.Generic;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BetterStartup
{
    /// <summary>One line of the systems check. Status is OK unless something needs a look.</summary>
    public sealed class Check
    {
        public readonly string Label;
        public readonly string Value;
        public readonly string Status;

        public Check(string label, string value, string status)
        {
            Label = label;
            Value = value;
            Status = status;
        }

        public bool IsOk { get { return Status == "OK"; } }
    }

    /// <summary>Reads the PC's real details. A detail that cannot be read shows as unknown.</summary>
    public static class Checks
    {
        const double LowDiskShare = 0.10;
        const double GB = 1024d * 1024 * 1024;

        public static List<Check> Read()
        {
            List<Check> all = new List<Check>();
            all.Add(Try("PILOT", delegate { return Ok("PILOT", Environment.UserName); }));
            all.Add(Try("FRAME", delegate { return Ok("FRAME", Environment.MachineName + " / " + WindowsName()); }));
            all.Add(Try("CORE", delegate { return Ok("CORE", CpuName()); }));
            all.Add(Try("OPTICS", delegate { return Ok("OPTICS", GpuName()); }));
            all.Add(Try("MEMORY", delegate { return Ok("MEMORY", MemorySize()); }));
            all.Add(Try("STORAGE", Storage));
            all.Add(Try("COMMS", Network));
            return all;
        }

        static Check Ok(string label, string value)
        {
            return string.IsNullOrEmpty(value) ? new Check(label, "Unknown", "--") : new Check(label, value, "OK");
        }

        static Check Try(string label, Func<Check> read)
        {
            try { return read(); }
            catch (Exception) { return new Check(label, "Unknown", "--"); }
        }

        static string Reg(string key, string name)
        {
            object value = Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + key, name, null);
            return value == null ? "" : value.ToString().Trim();
        }

        static string WindowsName()
        {
            const string key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            int build;
            int.TryParse(Reg(key, "CurrentBuildNumber"), out build);
            // Windows 11 still calls itself Windows 10 in the registry; the build number tells them apart.
            string name = build >= 22000 ? "Windows 11" : "Windows 10";
            return (name + " " + Reg(key, "DisplayVersion")).Trim();
        }

        static string CpuName()
        {
            string name = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
            name = name.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", "").Replace(" CPU", "");
            int at = name.IndexOf(" @", StringComparison.Ordinal);
            if (at > 0) name = name.Substring(0, at);
            return string.Join(" ", name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        static string GpuName()
        {
            string first = "";
            for (uint i = 0; i < 16; i++)
            {
                DisplayDevice device = new DisplayDevice();
                device.Size = Marshal.SizeOf(typeof(DisplayDevice));
                if (!EnumDisplayDevices(null, i, ref device, 0)) break;
                if ((device.State & 4) != 0) return device.Name.Replace("(R)", "").Replace("(TM)", ""); // 4: the main display
                if (first == "") first = device.Name;
            }
            return first;
        }

        static string MemorySize()
        {
            MemoryStatus status = new MemoryStatus();
            status.Length = (uint)Marshal.SizeOf(typeof(MemoryStatus));
            if (!GlobalMemoryStatusEx(ref status)) return "";
            // Windows keeps a little for itself, so round up to the size on the box.
            return Math.Ceiling(status.TotalPhysical / GB) + " GB / " + (100 - status.Load) + "% free";
        }

        static Check Storage()
        {
            DriveInfo drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
            double free = drive.AvailableFreeSpace / GB;
            bool isLow = drive.AvailableFreeSpace < drive.TotalSize * LowDiskShare;
            string value = drive.Name.TrimEnd('\\') + " " + free.ToString("0") + " GB free of " + (drive.TotalSize / GB).ToString("0");
            return new Check("STORAGE", value, isLow ? "LOW" : "OK");
        }

        static Check Network()
        {
            // Asks Windows whether a network is connected. Sends nothing.
            bool isUp = NetworkInterface.GetIsNetworkAvailable();
            return new Check("COMMS", isUp ? "Network connected" : "No network", isUp ? "OK" : "OFF");
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
            public uint State;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length;
            public uint Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, AvailableExtended;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice info, uint flags);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    }
}
