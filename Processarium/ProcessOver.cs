using System;
using System.Collections.Generic;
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
        private const int AvgWindow = 10;
        private const int MaxCores = 4;

        private readonly PerformanceCounter?[] _counters = new PerformanceCounter?[MaxCores];
        private readonly Queue<float>[] _history = new Queue<float>[MaxCores];
        private Series[] _actualSeries = null!;
        private Series[] _targetSeries = null!;
        private CheckBox[] _actualChecks = null!;
        private CheckBox[] _targetChecks = null!;
        private Panel[] _actualSwatches = null!;
        private Panel[] _targetSwatches = null!;
        private ChartArea _area = null!;
        private int _coreCount;
        private bool _bound;

        private Computer? _computer;
        //private Label lblTemp = null!;
        private Label GPUtempes = null;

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
        // отвечает за получение температуры GPU, если есть доступ к LibreHardwareMonitor
        private float? GetGPUTemperature(out string gpuName, out bool gpuPresent)
        {
            gpuName = "";
            gpuPresent = false;
            if (_computer == null) return null;

            float? fallback = null;
            foreach (var hw in _computer.Hardware)
            {
                if (hw.HardwareType != HardwareType.GpuAmd &&
                    hw.HardwareType != HardwareType.GpuNvidia &&
                    hw.HardwareType != HardwareType.GpuIntel) continue;

                gpuPresent = true;
                gpuName = hw.Name;
                hw.Update();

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
            catch(Exception ex)
            {
                MessageBox.Show(ex.ToString());
                _computer = null;
            }

            BindDesignerElements();
            timerLive.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timerLive.Stop();
            foreach (var c in _counters) c?.Dispose();
            _computer?.Close();
            base.OnFormClosed(e);
        }

        private void BindDesignerElements()
        {
            // дизайнер хранит area/series как локальные переменные, поэтому берём их ПО ИМЕНИ из chartMain
            _area = chartMain.ChartAreas["chartAreaMain"];
            _actualSeries = new[]
            {
                chartMain.Series["seriesActual0"],
                chartMain.Series["seriesActual1"],
                chartMain.Series["seriesActual2"],
                chartMain.Series["seriesActual3"]
            };
            _targetSeries = new[]
            {
                chartMain.Series["seriesTarget0"],
                chartMain.Series["seriesTarget1"],
                chartMain.Series["seriesTarget2"],
                chartMain.Series["seriesTarget3"]
            };

            _actualChecks = new[] { chkActual0, chkActual1, chkActual2, chkActual3 };
            _targetChecks = new[] { chkTarget0, chkTarget1, chkTarget2, chkTarget3 };
            _actualSwatches = new[] { pnlActual0, pnlActual1, pnlActual2, pnlActual3 };
            _targetSwatches = new[] { pnlTarget0, pnlTarget1, pnlTarget2, pnlTarget3 };

            //lblTemp = lblCpuTemp;
            GPUtempes = GPUtemp;

            _coreCount = DetectCoreCount();

            for (int i = 0; i < MaxCores; i++)
            {
                _history[i] = new Queue<float>();
                bool present = i < _coreCount;

                _actualChecks[i].Visible = present;
                _targetChecks[i].Visible = present;
                _actualSwatches[i].Visible = present;
                _targetSwatches[i].Visible = present;
                if (_actualSeries[i] != null) _actualSeries[i].Enabled = present;
                if (_targetSeries[i] != null) _targetSeries[i].Enabled = present;

                if (!present) continue;

                try
                {
                    var pc = new PerformanceCounter("Processor", "% Processor Time", i.ToString());
                    pc.NextValue();
                    _counters[i] = pc;
                }
                catch { _counters[i] = null; }

                int idx = i;
                _actualChecks[i].CheckedChanged += (s, e) => { if (_actualSeries[idx] != null) _actualSeries[idx].Enabled = _actualChecks[idx].Checked; };
                _targetChecks[i].CheckedChanged += (s, e) => { if (_targetSeries[idx] != null) _targetSeries[idx].Enabled = _targetChecks[idx].Checked; };
            }

            if (_area != null)
            {
                double now = DateTime.Now.ToOADate();
                _area.AxisX.Minimum = DateTime.Now.AddSeconds(-WindowSeconds).ToOADate();
                _area.AxisX.Maximum = now;
            }

            timerLive.Tick += TimerLive_Tick;
        }

        private static int DetectCoreCount()
        {
            try
            {
                var cat = new PerformanceCounterCategory("Processor");
                int n = cat.GetInstanceNames().Count(x => x != "_Total" && int.TryParse(x, out _));
                return Math.Max(1, Math.Min(MaxCores, n));
            }
            catch
            {
                return Math.Max(1, Math.Min(MaxCores, Environment.ProcessorCount));
            }
        }

        private void TimerLive_Tick(object? sender, EventArgs e)
        {
            DateTime nowDt = DateTime.Now;
            double now = nowDt.ToOADate();

            for (int i = 0; i < _coreCount; i++)
            {
                float v = 0.0f;
                if (_counters[i] != null) { try { v = _counters[i]!.NextValue(); } catch { } }

                var h = _history[i];
                h.Enqueue(v);
                while (h.Count > AvgWindow) h.Dequeue();
                float avg = 0; foreach (var x in h) avg += x; avg /= h.Count;

                if (_actualSeries[i] != null)
                {
                    _actualSeries[i].Points.AddXY(now, v);
                    while (_actualSeries[i].Points.Count > WindowSeconds) _actualSeries[i].Points.RemoveAt(0);
                }
                if (_targetSeries[i] != null)
                {
                    _targetSeries[i].Points.AddXY(now, avg);
                    while (_targetSeries[i].Points.Count > WindowSeconds) _targetSeries[i].Points.RemoveAt(0);
                }
            }

            if (_area != null)
            {
                _area.AxisX.Minimum = nowDt.AddSeconds(-WindowSeconds).ToOADate();
                _area.AxisX.Maximum = now;
            }

            lblTimeStart.Text = nowDt.AddSeconds(-WindowSeconds).ToString("HH:mm:ss");
            lblTimeMid.Text = nowDt.AddSeconds(-WindowSeconds / 2).ToString("HH:mm:ss");
            lblTimeEnd.Text = nowDt.ToString("HH:mm:ss");

            float? temp = GetCpuTemperature();
            lblCpuTemp.Text = temp.HasValue ? $"CPU: {temp.Value:F0} °C" : "CPU: —";

            float? gtemp = GetGPUTemperature(out string gname, out bool gpresent);
            if (gtemp.HasValue)
                GPUtempes.Text = $"GPU: {gtemp.Value:F0} °C";
            else if (!gpresent)
                GPUtempes.Text = "GPU: — (не обнаружена)";
            else
                GPUtempes.Text = $"GPU: — ({gname}: нет датчика °C)";
        }

        private void label1_Click(object sender, EventArgs e)
        {
        }
    }
}