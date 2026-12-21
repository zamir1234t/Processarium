using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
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
        private readonly object _hwLock = new object();
        private bool _isTickBusy;
        private bool _isDrivesBusy;
        private bool _closing;

        // диск: отдельный модуль + свой график
        private DiskConfig? _disk;
        private Chart? _diskChart;
        private Series? _diskSeries;
        private ChartArea? _diskArea;
        private Font? _diskTitleFont;
        private Label? _lblDrives;
        private int _tickCount;

        private sealed class HardwareSnapshot
        {
            public float CpuPercent { get; init; }
            public DiskConfig.Sample DiskSample { get; init; }
            public float? CpuTemp { get; init; }
            public float? GpuTemp { get; init; }
            public string GpuName { get; init; } = "";
            public bool GpuPresent { get; init; }
            public List<DiskConfig.DriveSample>? Drives { get; init; }
        }

        public ProcessOver()
        {
            InitializeComponent();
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

            // тяжёлое открытие железа — в фоне, форма уже видна
            // Оптимизация: убран неиспользуемый IsMotherboardEnabled (датчики материнской платы нигде не читаются)
            Exception? initError = null;
            await Task.Run(() =>
            {
                try
                {
                    var computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
                    computer.Open();
                    lock (_hwLock)
                    {
                        if (_closing)
                        {
                            try { computer.Close(); } catch { }
                            return;
                        }
                        _computer = computer;
                    }
                }
                catch (Exception ex)
                {
                    initError = ex;
                    lock (_hwLock) { _computer = null; }
                }
            });

            if (_closing || IsDisposed) return;

            if (initError != null)
                MessageBox.Show("Failed to initialize hardware monitor: " + initError.Message);

            // --- биндинг (то, что раньше было в Load после открытия) ---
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
            _ = RefreshDrivesAsync();

            double now = DateTime.Now.ToOADate();
            _area.AxisX.Minimum = DateTime.Now.AddSeconds(-WindowSeconds).ToOADate();
            _area.AxisX.Maximum = now;
            if (_diskArea != null)
            {
                _diskArea.AxisX.Minimum = _area.AxisX.Minimum;
                _diskArea.AxisX.Maximum = now;
            }

            timerLive.Tick += TimerLive_Tick;
            timerLive.Start();
        }

        // если chartDisk есть в дизайнере — берём его; если нет — создаём в правой ячейке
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
            if (_diskChart.Titles.Count == 0)
            {
                _diskTitleFont = new Font("Segoe UI", 8F);
                var title = new Title("")
                {
                    Docking = Docking.Top,
                    ForeColor = Color.FromArgb(60, 60, 60),
                    Font = _diskTitleFont
                };
                _diskChart.Titles.Add(title);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _closing = true;
            timerLive.Stop();
            lock (_hwLock)
            {
                _total?.Dispose();
                _total = null;
                _disk?.Dispose();
                _disk = null;
                try { _computer?.Close(); } catch { }
                _computer = null;
            }
            _diskTitleFont?.Dispose();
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

        // Оптимизация: весь опрос счётчиков, датчиков LibreHardwareMonitor (hw.Update) и DriveInfo
        // вынесен в фоновый поток, чтобы UI-поток формы не подвисал на каждом тике.
        private async void TimerLive_Tick(object? sender, EventArgs e)
        {
            if (_closing || IsDisposed || _isTickBusy) return;
            _isTickBusy = true;
            _tickCount++;
            bool refreshDrives = _tickCount % 5 == 0;

            try
            {
                var snap = await Task.Run(() =>
                {
                    lock (_hwLock)
                    {
                        if (_closing) return null;

                        float cpuVal = 0f;
                        if (_total != null) { try { cpuVal = _total.NextValue(); } catch { } }

                        DiskConfig.Sample diskSample = default;
                        if (_disk != null) { try { diskSample = _disk.Read(); } catch { } }

                        float? cpuTemp = null;
                        float? gpuTemp = null;
                        string gpuName = "";
                        bool gpuPresent = false;
                        try
                        {
                            cpuTemp = GetCpuTemperature();
                            gpuTemp = GetGPUTemperature(out gpuName, out gpuPresent);
                        }
                        catch { }

                        List<DiskConfig.DriveSample>? drives = null;
                        if (refreshDrives)
                        {
                            try { drives = DiskConfig.ReadDrives(); } catch { }
                        }

                        return new HardwareSnapshot
                        {
                            CpuPercent = cpuVal,
                            DiskSample = diskSample,
                            CpuTemp = cpuTemp,
                            GpuTemp = gpuTemp,
                            GpuName = gpuName,
                            GpuPresent = gpuPresent,
                            Drives = drives
                        };
                    }
                });

                if (snap == null || _closing || IsDisposed) return;

                DateTime nowDt = DateTime.Now;
                double now = nowDt.ToOADate();
                double minTime = nowDt.AddSeconds(-WindowSeconds).ToOADate();

                _series.Points.AddXY(now, snap.CpuPercent);
                while (_series.Points.Count > WindowSeconds) _series.Points.RemoveAt(0);
                _area.AxisX.Minimum = minTime;
                _area.AxisX.Maximum = now;

                if (_diskSeries != null && _diskArea != null)
                {
                    _diskSeries.Points.AddXY(now, snap.DiskSample.Percent);
                    while (_diskSeries.Points.Count > WindowSeconds) _diskSeries.Points.RemoveAt(0);
                    _diskArea.AxisX.Minimum = minTime;
                    _diskArea.AxisX.Maximum = now;
                }

                if (snap.Drives != null)
                    ApplyDrives(snap.Drives);

                lblTimeStart.Text = nowDt.AddSeconds(-WindowSeconds).ToString("HH:mm:ss");
                lblTimeMid.Text = nowDt.AddSeconds(-WindowSeconds / 2).ToString("HH:mm:ss");
                lblTimeEnd.Text = nowDt.ToString("HH:mm:ss");

                lblCpuTemp.Text = snap.CpuTemp.HasValue ? $"CPU: {snap.CpuTemp.Value:F0} °C" : "CPU: —";
                if (snap.GpuTemp.HasValue) GPUtemp.Text = $"GPU: {snap.GpuTemp.Value:F0} °C";
                else if (!snap.GpuPresent) GPUtemp.Text = "GPU: — (не обнаружена)";
                else GPUtemp.Text = $"GPU: — ({snap.GpuName}: нет датчика °C)";
            }
            finally
            {
                _isTickBusy = false;
            }
        }

        private void ApplyDrives(List<DiskConfig.DriveSample> drives)
        {
            if (_lblDrives == null) return;
            _lblDrives.Text = drives.Count == 0
                ? "Дисков не найдено (все !IsReady)"
                : string.Join(Environment.NewLine,
                    drives.Select(d => $"{d.Name} {d.FreeGb:0.#}/{d.TotalGb:0.#} ГБ ({d.UsedPercent:0}%)"));
        }

        private async Task RefreshDrivesAsync()
        {
            if (_closing || IsDisposed || _isDrivesBusy || _lblDrives == null) return;
            _isDrivesBusy = true;
            try
            {
                List<DiskConfig.DriveSample> drives = await Task.Run(() =>
                {
                    try { return DiskConfig.ReadDrives(); }
                    catch { return new List<DiskConfig.DriveSample>(); }
                });
                if (!_closing && !IsDisposed) ApplyDrives(drives);
            }
            finally
            {
                _isDrivesBusy = false;
            }
        }

        private void label1_Click(object sender, EventArgs e)
        {
            _ = RefreshDrivesAsync();
        }
    }
}