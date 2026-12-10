using System;
using System.Diagnostics;
using System.Linq;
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

        private void ProcessOver_Load(object sender, EventArgs e)
        {
            if (DesignMode) return;
            if (_bound) return;
            _bound = true;

            try
            {
                _computer = new Computer { IsCpuEnabled = true, IsMotherboardEnabled = true, IsGpuEnabled = true };
                _computer.Open();
            }
            catch { _computer = null; }

            _area = chartMain.ChartAreas["chartAreaMain"];
            _series = chartMain.Series["seriesTotal"];

            try
            {
                _total = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _total.NextValue();
            }
            catch { _total = null; }

            lblCoreCount.Text = "Logical processors: " + DetectCoreCount();

            double now = DateTime.Now.ToOADate();
            _area.AxisX.Minimum = DateTime.Now.AddSeconds(-WindowSeconds).ToOADate();
            _area.AxisX.Maximum = now;

            timerLive.Tick += TimerLive_Tick;
            timerLive.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timerLive.Stop();
            _total?.Dispose();
            _computer?.Close();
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
            DateTime nowDt = DateTime.Now;
            double now = nowDt.ToOADate();

            float v = 0f;
            if (_total != null) { try { v = _total.NextValue(); } catch { } }
            _series.Points.AddXY(now, v);
            while (_series.Points.Count > WindowSeconds) _series.Points.RemoveAt(0);

            _area.AxisX.Minimum = nowDt.AddSeconds(-WindowSeconds).ToOADate();
            _area.AxisX.Maximum = now;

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
    }
}