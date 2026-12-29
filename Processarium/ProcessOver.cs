using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using LibreHardwareMonitor.Hardware;

namespace Processarium
{
    public partial class ProcessOver : Form
    {
        private const int WindowSeconds = 60;

        private PerformanceCounter? _total;
        private Series _series = null!;
        private ChartArea _area = null!;
        private bool _bound;
        private Computer? _computer;

        private DiskConfig? _disk;
        private Chart? _diskChart;
        private Series? _diskSeries;
        private ChartArea? _diskArea;

        // ОЗУ: элемент в дизайнере с именем chartRam
        private Chart? _ramChart;
        private Series? _ramSeries;
        private ChartArea? _ramArea;

        private Label? _lblDrives;
        private int _tickCount;

        private readonly Dictionary<int, long> _prevTicks = new Dictionary<int, long>();
        private readonly Dictionary<int, ulong> _prevDiskBytes = new Dictionary<int, ulong>();
        private DateTime _prevSnapTime = DateTime.MinValue;
        private readonly ToolTip _chartTip = new ToolTip { InitialDelay = 0, ReshowDelay = 0, AutoPopDelay = 10000 };
        private readonly Dictionary<int, double> _cpuEwma = new Dictionary<int, double>();
        private const int HoverRadiusPx = 14;

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        public ProcessOver()
        {
            InitializeComponent();
        }

        private (uint percent, double usedGb, double totalGb) GetRam()
        {
            var m = new MEMORYSTATUSEX();
            m.dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>();
            if (!GlobalMemoryStatusEx(ref m)) return (0, 0, 0);
            double total = m.ullTotalPhys / 1024.0 / 1024.0 / 1024.0;
            double used = (m.ullTotalPhys - m.ullAvailPhys) / 1024.0 / 1024.0 / 1024.0;
            return (m.dwMemoryLoad, used, total);
        }

        private float? GetCpuTemperature()
        {
            if (_computer == null) return null;
            float? fallback = null;
            foreach (var hw in _computer.Hardware)
            {
                if (hw.HardwareType != HardwareType.Cpu) continue;
                hw.Update();
                foreach (var s in hw.Sensors)
                {
                    if (s.SensorType != SensorType.Temperature || !s.Value.HasValue) continue;
                    if (s.Name.Contains("Package")) return s.Value;
                    fallback ??= s.Value;
                }
            }
            return fallback;
        }

        private float? GetGPUTemperature(out string gpuName, out bool gpuPresent)
        {
            gpuName = ""; gpuPresent = false;
            if (_computer == null) return null;
            float? fallback = null;
            foreach (var hw in _computer.Hardware)
            {
                if (hw.HardwareType != HardwareType.GpuAmd &&
                    hw.HardwareType != HardwareType.GpuNvidia &&
                    hw.HardwareType != HardwareType.GpuIntel) continue;
                gpuPresent = true; gpuName = hw.Name; hw.Update();
                foreach (var s in hw.Sensors)
                {
                    if (s.SensorType != SensorType.Temperature || !s.Value.HasValue) continue;
                    string n = s.Name.ToLowerInvariant();
                    if (n.Contains("core") || n.Contains("hot spot")) return s.Value;
                    fallback ??= s.Value;
                }
            }
            return fallback;
        }

        private async void ProcessOver_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;
            if (_bound) return;
            _bound = true;

            Exception? initError = null;
            await Task.Run(() =>
            {
                try
                {
                    _computer = new Computer { IsCpuEnabled = true, IsMotherboardEnabled = true, IsGpuEnabled = true };
                    _computer.Open();
                }
                catch (Exception ex) { initError = ex; _computer = null; }
            });

            if (initError != null)
                MessageBox.Show("Failed to initialize hardware monitor: " + initError.Message);

            _area = chartMain.ChartAreas["chartAreaMain"];
            _series = chartMain.Series["seriesTotal"];

            try
            {
                _total = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _total.NextValue();
            }
            catch { _total = null; }

            lblCoreCount.Text = "Logical processors: " + DetectCoreCount();

            _disk = new DiskConfig();
            EnsureDiskChart();
            EnsureRamChart();

            _lblDrives = new Label
            {
                Dock = DockStyle.Fill,
                AutoEllipsis = false,
                TextAlign = ContentAlignment.TopLeft,
                Padding = new Padding(10, 6, 10, 6),
                ForeColor = Color.FromArgb(40, 40, 40),
                BackColor = Color.WhiteSmoke,
                Text = "загрузка дисков..."
            };
            leftInfoPanel.Controls.Add(_lblDrives);
            _lblDrives.BringToFront();
            label1_Click_1(null, EventArgs.Empty);

            double now = DateTime.Now.ToOADate();
            _area.AxisX.Minimum = DateTime.Now.AddSeconds(-WindowSeconds).ToOADate();
            _area.AxisX.Maximum = now;
            if (_diskArea != null)
            {
                _diskArea.AxisX.Minimum = _area.AxisX.Minimum;
                _diskArea.AxisX.Maximum = now;
            }
            if (_ramArea != null)
            {
                _ramArea.AxisX.Minimum = _area.AxisX.Minimum;
                _ramArea.AxisX.Maximum = now;
            }

            // наведение на все три графика
            chartMain.MouseMove += Chart_MouseMove;
            chartMain.MouseLeave += Chart_MouseLeave;
            if (_diskChart != null)
            {
                _diskChart.MouseMove += Chart_MouseMove;
                _diskChart.MouseLeave += Chart_MouseLeave;
            }
            if (_ramChart != null)
            {
                _ramChart.MouseMove += Chart_MouseMove;
                _ramChart.MouseLeave += Chart_MouseLeave;
            }

            timerLive.Tick += TimerLive_Tick;
            timerLive.Start();
        }

        private void EnsureDiskChart()
        {
            _diskChart = graphLayout.Controls.Find("chartDisk", true).FirstOrDefault() as Chart;
            if (_diskChart == null)
            {
                _diskChart = new Chart { Name = "chartDisk", Dock = DockStyle.Fill, BackColor = Color.White };
                graphLayout.Controls.Add(_diskChart, 1, 0);
            }

            if (_diskChart.ChartAreas.Count == 0) _diskChart.ChartAreas.Add(new ChartArea("diskArea"));
            _diskArea = _diskChart.ChartAreas[0];
            _diskArea.BackColor = Color.White;
            _diskArea.AxisX.LineColor = Color.SteelBlue;
            _diskArea.AxisX.MajorGrid.LineColor = Color.FromArgb(190, 215, 240);
            _diskArea.AxisX.LabelStyle.Format = "HH:mm:ss";
            _diskArea.AxisX.IntervalType = DateTimeIntervalType.Seconds;
            _diskArea.AxisX.Interval = 10;
            _diskArea.AxisY.LineColor = Color.SteelBlue;
            _diskArea.AxisY.MajorGrid.LineColor = Color.FromArgb(190, 215, 240);
            _diskArea.AxisY.Minimum = 0;
            _diskArea.AxisY.Maximum = 100;
            _diskArea.AxisY.Title = "%";

            if (_diskChart.Series.Count == 0)
            {
                var s = new Series("diskTotal")
                {
                    ChartType = SeriesChartType.FastLine,
                    Color = Color.FromArgb(0, 120, 90),
                    BorderWidth = 2
                };
                _diskChart.Series.Add(s);
            }
            _diskSeries = _diskChart.Series[0];
            _diskSeries.ChartArea = _diskArea.Name;
            _diskChart.Legends.Clear();
        }

        private void EnsureRamChart()
        {
            _ramChart = graphLayout.Controls.Find("chartRam", true).FirstOrDefault() as Chart;
            if (_ramChart == null) return;

            if (_ramChart.ChartAreas.Count == 0) _ramChart.ChartAreas.Add(new ChartArea("ramArea"));
            _ramArea = _ramChart.ChartAreas[0];
            _ramArea.BackColor = Color.White;
            _ramArea.AxisX.LineColor = Color.SteelBlue;
            _ramArea.AxisX.MajorGrid.LineColor = Color.FromArgb(190, 215, 240);
            _ramArea.AxisX.LabelStyle.Format = "HH:mm:ss";
            _ramArea.AxisX.IntervalType = DateTimeIntervalType.Seconds;
            _ramArea.AxisX.Interval = 10;
            _ramArea.AxisY.LineColor = Color.SteelBlue;
            _ramArea.AxisY.MajorGrid.LineColor = Color.FromArgb(190, 215, 240);
            _ramArea.AxisY.Minimum = 0;
            _ramArea.AxisY.Maximum = 100;
            _ramArea.AxisY.Title = "%";

            if (_ramChart.Series.Count == 0)
            {
                var s = new Series("ramTotal")
                {
                    ChartType = SeriesChartType.FastLine,
                    Color = Color.FromArgb(150, 0, 150),
                    BorderWidth = 2
                };
                _ramChart.Series.Add(s);
            }
            _ramSeries = _ramChart.Series[0];
            _ramSeries.ChartArea = _ramArea.Name;
            _ramChart.Legends.Clear();
            // Исправлено создание Title для ramChart: аргументы должны быть (string, Docking, Font, Color)
            if (_ramChart.Titles.Count == 0)
                _ramChart.Titles.Add(new Title("", Docking.Top, new Font("Segoe UI", 8F), Color.FromArgb(60, 60, 60)));
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timerLive.Stop();
            _total?.Dispose();
            _disk?.Dispose();
            _computer?.Close();
            _chartTip.Dispose();
            base.OnFormClosed(e);
        }

        private static int DetectCoreCount()
        {
            try
            {
                var cat = new PerformanceCounterCategory("Processor");
                int n = cat.GetInstanceNames().Count(x => x != "_Total" && int.TryParse(x, out _));
                return n > 0 ? n : Environment.ProcessorCount;
            }
            catch { return Environment.ProcessorCount; }
        }

        private void TimerLive_Tick(object? sender, EventArgs e)
        {
            _tickCount++;
            DateTime nowDt = DateTime.Now;
            double now = nowDt.ToOADate();

            float v = 0f;
            if (_total != null) { try { v = _total.NextValue(); } catch { } }

            var snap = SystemSnapshot.Read();
            double sec = _prevSnapTime == DateTime.MinValue ? 0 : (nowDt - _prevSnapTime).TotalSeconds;
            _prevSnapTime = nowDt;

            var cpuLoads = new List<(int pid, double pct)>();
            var diskLoads = new List<(int pid, double mbps)>();
            if (sec > 0)
                foreach (var kv in snap)
                {
                    double cur = 0;
                    if (_prevTicks.TryGetValue(kv.Key, out long old))
                    {
                        long d = kv.Value.cpuTicks - old;
                        if (d > 0) cur = d / 1e7 / sec / Environment.ProcessorCount * 100;
                    }
                    _cpuEwma.TryGetValue(kv.Key, out double prevE);
                    double ewma = prevE * 0.6 + cur * 0.4;
                    _cpuEwma[kv.Key] = ewma;
                    if (kv.Key != 0 && ewma > 0.01) cpuLoads.Add((kv.Key, ewma));

                    if (_prevDiskBytes.TryGetValue(kv.Key, out ulong oldD))
                    {
                        ulong dd = kv.Value.diskBytes >= oldD ? kv.Value.diskBytes - oldD : 0;
                        if (dd > 0) diskLoads.Add((kv.Key, dd / 1024.0 / 1024.0 / sec));
                    }
                }
            _prevTicks.Clear();
            _prevDiskBytes.Clear();
            foreach (var kv in snap)
            {
                _prevTicks[kv.Key] = kv.Value.cpuTicks;
                _prevDiskBytes[kv.Key] = kv.Value.diskBytes;
            }
            foreach (var key in _cpuEwma.Keys.Where(k => !snap.ContainsKey(k)).ToList())
                _cpuEwma.Remove(key);

            cpuLoads.Sort((a, b) => b.pct.CompareTo(a.pct));
            diskLoads.Sort((a, b) => b.mbps.CompareTo(a.mbps));

            int pi = _series.Points.AddXY(now, v);
            _series.Points[pi].Tag = cpuLoads.Count > 0 ? cpuLoads[0].pid : -1;
            while (_series.Points.Count > WindowSeconds) _series.Points.RemoveAt(0);
            _area.AxisX.Minimum = nowDt.AddSeconds(-WindowSeconds).ToOADate();
            _area.AxisX.Maximum = now;

            if (_tickCount % 5 == 0) label1_Click_1(null, EventArgs.Empty);

            var ds = _disk.Read();
            int dpi = _diskSeries.Points.AddXY(now, ds.Percent);

            string topInfo = "";
            for (int i = 0; i < diskLoads.Count && i < 3; i++)
            {
                var t = diskLoads[i];
                string pname = snap.TryGetValue(t.pid, out var sv) ? sv.name : "?";
                if (pname.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    pname = pname.Substring(0, pname.Length - 4);
                topInfo += $"\n{i + 1}. {pname} (PID {t.pid}) — {t.mbps:0.00} МБ/с";
            }

            _diskSeries.Points[dpi].Tag =
                $"Чтение: {ds.ReadMbPerSec:0.00} МБ/с\nЗапись: {ds.WriteMbPerSec:0.00} МБ/с" +
                (topInfo != "" ? "\nТоп процессов:" + topInfo : "\nАктивных процессов не было");

            while (_diskSeries.Points.Count > WindowSeconds) _diskSeries.Points.RemoveAt(0);
            _diskArea.AxisX.Minimum = nowDt.AddSeconds(-WindowSeconds).ToOADate();
            _diskArea.AxisX.Maximum = now;

            // ОЗУ
            var ram = GetRam();
            if (_ramSeries != null && _ramArea != null)
            {
                double freeGb = ram.totalGb - ram.usedGb;
                string tag = ram.totalGb > 0
                    ? $"Занято: {ram.usedGb:0.0} ГБ\nСвободно: {freeGb:0.0} ГБ\nВсего: {ram.totalGb:0.0} ГБ"
                    : "";
                int rpi = _ramSeries.Points.AddXY(now, ram.percent);
                _ramSeries.Points[rpi].Tag = tag;
                while (_ramSeries.Points.Count > WindowSeconds) _ramSeries.Points.RemoveAt(0);
                _ramArea.AxisX.Minimum = nowDt.AddSeconds(-WindowSeconds).ToOADate();
                _ramArea.AxisX.Maximum = now;
            }

            lblTimeStart.Text = nowDt.AddSeconds(-WindowSeconds).ToString("HH:mm:ss");
            lblTimeMid.Text = nowDt.AddSeconds(-WindowSeconds / 2).ToString("HH:mm:ss");
            lblTimeEnd.Text = nowDt.ToString("HH:mm:ss");

            float? temp = GetCpuTemperature();
            lblCpuTemp.Text = temp.HasValue ? $"CPU: {temp.Value:F0} °C" : "CPU: —";
            float? g = GetGPUTemperature(out string gn, out bool gp);
            if (g.HasValue) GPUtemp.Text = $"GPU: {g.Value:F0} °C";
            else if (!gp) GPUtemp.Text = "GPU: — (не обнаружена)";
            else GPUtemp.Text = $"GPU: — ({gn}: нет датчика °C)";
        }

        private void Chart_MouseLeave(object? sender, EventArgs e)
        {
            if (sender is Chart c) _chartTip.Hide(c);
        }

        private void Chart_MouseMove(object? sender, MouseEventArgs e)
        {
            try
            {
                if (sender is not Chart chart) return;
                bool isCpu = chart == chartMain;
                bool isRam = chart.Name == "chartRam";
                Series? series = isCpu ? _series : (isRam ? _ramSeries : _diskSeries);
                if (series == null || series.Points.Count == 0) { _chartTip.Hide(chart); return; }

                var ca = chart.ChartAreas[0];
                var pos = ca.Position;
                var ip = ca.InnerPlotPosition;
                float areaX = chart.Width * pos.X / 100f;
                float areaW = chart.Width * pos.Width / 100f;
                float plotX = areaX + areaW * ip.X / 100f;
                float plotW = areaW * ip.Width / 100f;
                if (plotW <= 0) { _chartTip.Hide(chart); return; }

                float frac = (e.X - plotX) / plotW;
                if (frac < 0 || frac > 1) { _chartTip.Hide(chart); return; }
                double xVal = ca.AxisX.Minimum + frac * (ca.AxisX.Maximum - ca.AxisX.Minimum);

                if (xVal < series.Points[0].XValue || xVal > series.Points[series.Points.Count - 1].XValue)
                { _chartTip.Hide(chart); return; }

                DataPoint? nearest = null; double best = double.MaxValue;
                foreach (var p in series.Points)
                {
                    double d = Math.Abs(p.XValue - xVal);
                    if (d < best) { best = d; nearest = p; }
                }
                if (nearest == null) { _chartTip.Hide(chart); return; }

                // Y-порог только для CPU; диск/RAM — достаточно попадания по X
                if (isCpu)
                {
                    float areaY = chart.Height * pos.Y / 100f;
                    float areaH = chart.Height * pos.Height / 100f;
                    float plotY = areaY + areaH * ip.Y / 100f;
                    float plotH = areaH * ip.Height / 100f;
                    double yMin = ca.AxisY.Minimum, yMax = ca.AxisY.Maximum;
                    if (yMax > yMin)
                    {
                        double yPix = plotY + plotH * (1 - (nearest.YValues[0] - yMin) / (yMax - yMin));
                        if (Math.Abs(e.Y - yPix) > HoverRadiusPx) { _chartTip.Hide(chart); return; }
                    }
                }

                string label = isCpu ? "CPU" : (isRam ? "RAM" : "Disk");
                string extra = "";
                if (isCpu)
                {
                    int topPid = nearest.Tag is int t ? t : -1;
                    extra = "\n" + (topPid > 0 ? ProcessInspector.Describe(topPid) : "в этот момент не было активного процесса");
                }
                else if (nearest.Tag is string rt && rt != "")
                {
                    extra = "\n" + rt;
                }

                _chartTip.Show(
                    $"{DateTime.FromOADate(nearest.XValue):HH:mm:ss}   {label} {nearest.YValues[0]:0.0}%{extra}",
                    chart, e.X + 14, e.Y + 14);
            }
            catch { if (sender is Chart c) _chartTip.Hide(c); }
        }

        private void label1_Click_1(object? sender, EventArgs e)
        {
            if (_lblDrives == null) return;
            var drives = DiskConfig.ReadDrives();
            _lblDrives.Text = drives.Count == 0
                ? "Дисков не найдено (все !IsReady)"
                : string.Join(Environment.NewLine,
                    drives.Select(d => $"{d.Name} {d.FreeGb:0.#}/{d.TotalGb:0.#} ГБ ({d.UsedPercent:0}%)"));
        }
    }
}