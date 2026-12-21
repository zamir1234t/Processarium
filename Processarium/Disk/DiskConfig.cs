using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Processarium
{
    public sealed class DiskConfig : IDisposable
    {
        private PerformanceCounter? _total;
        private PerformanceCounter? _read;
        private PerformanceCounter? _write;

        public struct Sample
        {
            public float Percent;
            public double ReadMbPerSec;
            public double WriteMbPerSec;
        }

        public struct DriveSample
        {
            public string Name;
            public string Label;
            public string Type;
            public double TotalGb;
            public double FreeGb;
            public double UsedPercent;
        }

        public DiskConfig()
        {
            try { _total = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total"); _total.NextValue(); }
            catch { _total = null; }
            try { _read = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total"); _read.NextValue(); }
            catch { _read = null; }
            try { _write = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total"); _write.NextValue(); }
            catch { _write = null; }
        }

        public Sample Read()
        {
            var s = new Sample();
            if (_total != null) { try { s.Percent = Math.Min(100f, _total.NextValue()); } catch { } }
            if (_read != null) { try { s.ReadMbPerSec = _read.NextValue() / 1024.0 / 1024.0; } catch { } }
            if (_write != null) { try { s.WriteMbPerSec = _write.NextValue() / 1024.0 / 1024.0; } catch { } }
            return s;
        }

        public static List<DriveSample> ReadDrives()
        {
            var list = new List<DriveSample>();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                if (!d.IsReady) continue;
                double total = d.TotalSize / 1024.0 / 1024.0 / 1024.0;
                double free = d.TotalFreeSpace / 1024.0 / 1024.0 / 1024.0;
                list.Add(new DriveSample
                {
                    Name = d.Name,
                    Label = d.VolumeLabel,
                    Type = d.DriveType.ToString(),
                    TotalGb = total,
                    FreeGb = free,
                    UsedPercent = total > 0 ? (total - free) / total * 100.0 : 0
                });
            }
            return list;
        }

        public void Dispose()
        {
            _total?.Dispose();
            _read?.Dispose();
            _write?.Dispose();
        }
    }
}