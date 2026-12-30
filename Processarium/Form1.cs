using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Processarium
{
    public partial class Processarium : Form
    {
        private Dictionary<int, TimeSpan> previousCpu = new Dictionary<int, TimeSpan>();
        private Dictionary<int, ulong> previousDiskBytes = new Dictionary<int, ulong>();
        private Dictionary<int, string> previousProcessNames = new Dictionary<int, string>();
        private Dictionary<int, ProcessData> _bgLastProcesses = new Dictionary<int, ProcessData>();
        private DateTime previousSampleTime = DateTime.MinValue;

        private readonly System.Windows.Forms.Timer cpuTimer = new System.Windows.Forms.Timer();

        private PerformanceCounter? totalCpuCounter;
        private PerformanceCounter? totalDiskCritical;

        private PerformanceCounterCategory? gpuCategory;
        private readonly Dictionary<string, CounterSample> _prevGpuSamples =
            new Dictionary<string, CounterSample>(StringComparer.OrdinalIgnoreCase);

        private readonly object _sampleLock = new object();
        private IntPtr _spiBuffer = IntPtr.Zero;
        private uint _spiBufferSize = 0;
        private bool _isUpdating;
        private bool _isClosing;

        private const double processCritical = 20.0;
        private const float totalCpuCritical = 80.0f;
        private const string processNoteName = "notepad";

        private int _selectedPid = -1;
        private string _selectedProcessName = "";

        private readonly HashSet<int> collapsedPids = new HashSet<int>();

        private Dictionary<int, double> _subtreeCpu = new Dictionary<int, double>();

        // семья выбранного процесса: он + потомки + родители
        private readonly HashSet<int> _familyPids = new HashSet<int>();
        private int _familyHighlightedPid = -1;
        private static readonly Color FamilyBack = Color.FromArgb(120, 175, 255);     // насыщенный синий
        private static readonly Color FamilySelBack = Color.FromArgb(95, 155, 245);   // синий даже при выделении

        private Dictionary<int, ProcessData> lastProcesses = new Dictionary<int, ProcessData>();
        private List<int> displayOrder = new List<int>();

        private string? _sortColumn;
        private bool _sortAscending;

        private int warmupPasses = 0;

        private readonly Dictionary<string, Image?> iconCache = new Dictionary<string, Image?>(StringComparer.OrdinalIgnoreCase);

        private Font boldFont = null!;

        private ProcessOver? _processOverForm;
        private Network? _net;
        private NetworkScanner? _netScanner;

        public IReadOnlyDictionary<int, double> LastNetByPid { get; private set; } = new Dictionary<int, double>();
        public IReadOnlyDictionary<int, List<Network.Endpoint>> LastNetEndpoints { get; private set; } = new Dictionary<int, List<Network.Endpoint>>();

        private static readonly Color SelBack = Color.FromArgb(205, 230, 255);

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_BASIC_INFORMATION
        {
            public IntPtr Reserved1;
            public IntPtr PebBaseAddress;
            public IntPtr Reserved2_0;
            public IntPtr Reserved2_1;
            public IntPtr UniqueProcessId;
            public IntPtr InheritedFromUniqueProcessId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct UNICODE_STRING
        {
            public ushort Length;
            public ushort MaximumLength;
            public IntPtr Buffer;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_PROCESS_INFORMATION
        {
            public uint NextEntryOffset;
            public uint NumberOfThreads;
            public long WorkingSetPrivateSize;
            public uint HardFaultCount;
            public uint NumberOfThreadsHighWatermark;
            public ulong CycleTime;
            public long CreateTime;
            public long UserTime;
            public long KernelTime;
            public UNICODE_STRING ImageName;
            public int BasePriority;
            public IntPtr UniqueProcessId;
            public IntPtr InheritedFromUniqueProcessId;
            public uint HandleCount;
            public uint SessionId;
            public IntPtr UniqueProcessKey;
            public IntPtr PeakVirtualSize;
            public IntPtr VirtualSize;
            public uint PageFaultCount;
            public IntPtr PeakWorkingSetSize;
            public IntPtr WorkingSetSize;
            public IntPtr QuotaPeakPagedPoolUsage;
            public IntPtr QuotaPagedPoolUsage;
            public IntPtr QuotaPeakNonPagedPoolUsage;
            public IntPtr QuotaNonPagedPoolUsage;
            public IntPtr PagefileUsage;
            public IntPtr PeakPagefileUsage;
            public IntPtr PrivatePageCount;
            public long ReadOperationCount;
            public long WriteOperationCount;
            public long OtherOperationCount;
            public long ReadTransferCount;
            public long WriteTransferCount;
            public long OtherTransferCount;
        }

        private readonly struct RawProcessEntry
        {
            public int Pid { get; init; }
            public int ParentPid { get; init; }
            public string Name { get; init; }
            public long CpuTicks { get; init; }
            public long PrivateWorkingSet { get; init; }
            public ulong DiskBytes { get; init; }
        }

        private sealed class TickSnapshot
        {
            public Dictionary<int, ProcessData> Processes { get; init; } = null!;
            public List<int> DeadPids { get; init; } = null!;
            public Dictionary<string, Image?> NewIcons { get; init; } = null!;
            public float TotalCpu { get; init; }
            public float TotalDisk { get; init; }
            public double GpuTotal { get; init; }
            public bool HasGpu { get; init; }
            public double NetTotal { get; init; }
            public bool NetRunning { get; init; }
            public Dictionary<int, double> NetByPid { get; init; } = null!;
            public Dictionary<int, List<Network.Endpoint>> Endpoints { get; init; } = null!;
            public (ulong used, ulong total, uint percent) Ram { get; init; }
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int infoClass, IntPtr buffer, uint length, out uint returnLength);

        private List<RawProcessEntry> ReadProcessSnapshot()
        {
            var result = new List<RawProcessEntry>(256);

            if (_spiBuffer == IntPtr.Zero)
            {
                _spiBufferSize = 1024 * 1024;
                _spiBuffer = Marshal.AllocHGlobal((int)_spiBufferSize);
            }

            int status;
            while (true)
            {
                status = NtQuerySystemInformation(5, _spiBuffer, _spiBufferSize, out uint returnLength);
                if (status == unchecked((int)0xC0000004))
                {
                    Marshal.FreeHGlobal(_spiBuffer);
                    _spiBufferSize = Math.Max(_spiBufferSize * 2, returnLength + 65536);
                    _spiBuffer = Marshal.AllocHGlobal((int)_spiBufferSize);
                    continue;
                }
                break;
            }

            if (status != 0) return result;

            IntPtr cur = _spiBuffer;
            while (true)
            {
                var spi = Marshal.PtrToStructure<SYSTEM_PROCESS_INFORMATION>(cur);
                int pid = spi.UniqueProcessId.ToInt32();
                string name;
                if (pid == 0) name = "Idle";
                else if (spi.ImageName.Buffer != IntPtr.Zero && spi.ImageName.Length > 0)
                {
                    name = Marshal.PtrToStringUni(spi.ImageName.Buffer, spi.ImageName.Length / 2) ?? "";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        name = name.Substring(0, name.Length - 4);
                }
                else name = "Имя недоступно";

                ulong diskBytes = unchecked((ulong)spi.ReadTransferCount + (ulong)spi.WriteTransferCount);
                result.Add(new RawProcessEntry
                {
                    Pid = pid,
                    ParentPid = spi.InheritedFromUniqueProcessId.ToInt32(),
                    Name = name,
                    CpuTicks = spi.KernelTime + spi.UserTime,
                    PrivateWorkingSet = spi.WorkingSetPrivateSize,
                    DiskBytes = diskBytes
                });

                if (spi.NextEntryOffset == 0) break;
                cur = IntPtr.Add(cur, (int)spi.NextEntryOffset);
            }

            return result;
        }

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
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SHObjectProperties(IntPtr hwnd, uint dwType, string pszObject, string? pszPage);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private const int WM_SETREDRAW = 0x000B;

        private sealed class RowMetrics
        {
            public double CpuPercent { get; init; }
            public double DiskMbPerSecond { get; init; }
            public bool HasChildren { get; init; }
            public int Pid { get; init; }
        }

        private sealed class GridRowData
        {
            public string Name { get; init; } = "";
            public int Pid { get; init; }
            public string CpuText { get; init; } = "";
            public string DiskText { get; init; } = "";
            public string MemoryText { get; init; } = "";
            public string GpuText { get; init; } = "";
            public string NetworkText { get; init; } = "";
            public bool Highlight { get; init; }
            public bool Bold { get; init; }
            public Image? Icon { get; init; }
            public RowMetrics Metrics { get; init; } = null!;
        }

        private sealed class ProcessData
        {
            public string Name { get; init; } = "";
            public string Path { get; init; } = "";
            public int ParentPid { get; init; } = -1;
            public double CpuPercent { get; init; }
            public double DiskMbPerSec { get; init; }
            public string CpuText { get; init; } = "—";
            public string DiskText { get; init; } = "0";
            public bool Measurable { get; init; }
            public long MemoryBytes { get; init; }
            public string MemoryText { get; init; } = "—";
            public double GpuPercent { get; init; }
            public string GpuText { get; init; } = "0";
            public double NetworkMbPerSec { get; init; }
            public string NetworkText { get; init; } = "0";
        }

        private static string GetProcessPath(int pid)
        {
            if (pid <= 4) return "";
            IntPtr handle = OpenProcess(0x1000, false, pid);
            if (handle == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                return QueryFullProcessImageName(handle, 0, sb, ref size) ? sb.ToString() : "";
            }
            finally { CloseHandle(handle); }
        }

        private static Image? ExtractIconBitmap(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                using Icon? icon = Icon.ExtractAssociatedIcon(path);
                return icon?.ToBitmap();
            }
            catch { return null; }
        }

        private Image? GetCachedIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            return iconCache.TryGetValue(path, out Image? cached) ? cached : null;
        }

        private static Color GetHeatColor(double cpu)
        {
            if (cpu < 0.05) return Color.FromArgb(250, 250, 250);
            if (cpu < 5) return Color.FromArgb(255, 255, 224);
            if (cpu < 20) return Color.FromArgb(255, 235, 170);
            if (cpu < 50) return Color.FromArgb(255, 210, 120);
            return Color.FromArgb(255, 170, 90);
        }

        private static (ulong used, ulong total, uint percent) GetRamUsage()
        {
            var m = new MEMORYSTATUSEX();
            m.dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>();
            if (!GlobalMemoryStatusEx(ref m)) return (0, 0, 0);
            ulong used = m.ullTotalPhys - m.ullAvailPhys;
            return (used, m.ullTotalPhys, m.dwMemoryLoad);
        }

        private static int ParsePidFromGpuInstance(string instance)
        {
            const string prefix = "pid_";
            if (!instance.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return -1;
            int end = instance.IndexOf('_', prefix.Length);
            if (end < 0) end = instance.Length;
            string digits = instance.Substring(prefix.Length, end - prefix.Length);
            return int.TryParse(digits, out int pid) ? pid : -1;
        }

        private (Dictionary<int, double> byPid, double total) ReadGpuUsage()
        {
            var result = new Dictionary<int, double>();
            var engineTotals = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (gpuCategory == null) return (result, 0);

            try
            {
                var data = gpuCategory.ReadCategory();
                if (!data.Contains("Utilization Percentage")) return (result, 0);

                var collection = data["Utilization Percentage"];
                var alive = new HashSet<string>(collection.Count, StringComparer.OrdinalIgnoreCase);

                foreach (InstanceData inst in collection.Values)
                {
                    string name = inst.InstanceName;
                    alive.Add(name);
                    CounterSample cur = inst.Sample;

                    if (_prevGpuSamples.TryGetValue(name, out CounterSample prev) &&
                        cur.TimeStamp100nSec > prev.TimeStamp100nSec)
                    {
                        float v;
                        try { v = CounterSample.Calculate(prev, cur); }
                        catch { v = 0f; }

                        if (v > 0f && !float.IsNaN(v) && !float.IsInfinity(v))
                        {
                            int pid = ParsePidFromGpuInstance(name);
                            if (pid >= 0)
                            {
                                result.TryGetValue(pid, out double sum);
                                result[pid] = sum + v;
                            }
                            string eng = "other";
                            int ei = name.LastIndexOf("_engtype_", StringComparison.OrdinalIgnoreCase);
                            if (ei >= 0) eng = name.Substring(ei + "_engtype_".Length);
                            engineTotals.TryGetValue(eng, out double es);
                            engineTotals[eng] = es + v;
                        }
                    }
                    _prevGpuSamples[name] = cur;
                }

                if (_prevGpuSamples.Count > alive.Count)
                {
                    List<string>? dead = null;
                    foreach (string key in _prevGpuSamples.Keys)
                        if (!alive.Contains(key)) (dead ??= new List<string>()).Add(key);
                    if (dead != null) foreach (string key in dead) _prevGpuSamples.Remove(key);
                }
            }
            catch { }

            double total = 0;
            foreach (double v in engineTotals.Values) if (v > total) total = v;
            return (result, Math.Min(100, total));
        }
        //  это функция для выделения семьи процессов
        private void HighlightFamily(int pid)
        {
            _familyPids.Clear();
            if (!lastProcesses.ContainsKey(pid)) return;

            int cur = pid;
            var guard = new HashSet<int>();
            while (cur >= 0 && lastProcesses.TryGetValue(cur, out var d) && guard.Add(cur))
            {
                _familyPids.Add(cur);
                int p = d.ParentPid;
                if (p < 0 || p == cur || !lastProcesses.ContainsKey(p)) break;
                cur = p;
            }

            var children = new Dictionary<int, List<int>>();
            foreach (var kv in lastProcesses)
            {
                int p = kv.Value.ParentPid;
                if (p >= 0 && p != kv.Key && lastProcesses.ContainsKey(p))
                {
                    if (!children.TryGetValue(p, out var l)) { l = new List<int>(); children[p] = l; }
                    l.Add(kv.Key);
                }
            }
            var stack = new Stack<int>();
            stack.Push(pid);
            var seen = new HashSet<int>();
            while (stack.Count > 0)
            {
                int n = stack.Pop();
                if (!seen.Add(n)) continue;
                _familyPids.Add(n);
                if (children.TryGetValue(n, out var kids))
                    foreach (int k in kids) stack.Push(k);
            }
        }

        private void ClearFamily()
        {
            _familyPids.Clear();
            _familyHighlightedPid = -1;
        }

        private void TreeHighlightMenuItem_Click(object? sender, EventArgs e)
        {
            if (_selectedPid <= 0) return;

            if (_familyHighlightedPid == _selectedPid && _familyPids.Count > 0)
            {
                ClearFamily();
            }
            else
            {
                HighlightFamily(_selectedPid);
                _familyHighlightedPid = _selectedPid;
            }

            RefreshRows(false);

            processGrid.ClearSelection();
            foreach (DataGridViewRow r in processGrid.Rows)
                if (r.Tag is RowMetrics rm && rm.Pid == _selectedPid) { r.Selected = true; break; }
        }

        public Processarium()
        {
            InitializeComponent();
            this.DoubleBuffered = true;
            processGrid.GetType()
                .GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(processGrid, true, null);

            boldFont = new Font(processGrid.Font, FontStyle.Bold);

            cpuTimer.Interval = 1000;
            cpuTimer.Tick += CpuTimer_Tick;
            processGrid.CellMouseDown += processGrid_CellMouseDown;
            processGrid.ColumnHeaderMouseClick += ProcessGrid_ColumnHeaderMouseClick;

            for (int i = processContextMenu.Items.Count - 1; i >= 0; i--)
            {
                string t = processContextMenu.Items[i].Text;
                if (t.Equals("копировать", StringComparison.OrdinalIgnoreCase) ||
                    t.IndexOf("Поиск", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.Equals("Сетевой сканер", StringComparison.OrdinalIgnoreCase))
                    processContextMenu.Items.RemoveAt(i);
            }
            var miCopy = new ToolStripMenuItem("копировать");
            miCopy.Click += CopyMenuItem_Click;
            var miSearch = new ToolStripMenuItem("Поиск в интернете");
            miSearch.Click += ПоискВИнтернетеToolStripMenuItem_Click;
            var miScan = new ToolStripMenuItem("Сетевой сканер");
            miScan.Click += MiNetworkScanner_Click;
            processContextMenu.Items.Add(miCopy);
            processContextMenu.Items.Add(miSearch);
            processContextMenu.Items.Add(miScan);

            foreach (ToolStripItem it in processContextMenu.Items)
            {
                if (it.Text.Contains("подцветка", StringComparison.OrdinalIgnoreCase) ||
                    it.Text.Contains("подсветка", StringComparison.OrdinalIgnoreCase))
                    it.Click += TreeHighlightMenuItem_Click;
            }
        }

        private async void Form1_Load(object sender, EventArgs e)
        {
            processGrid.Columns.Clear();

            var iconColumn = new DataGridViewImageColumn
            {
                Name = "Icon",
                HeaderText = "",
                ToolTipText = "",
                Width = 28,
                ImageLayout = DataGridViewImageCellLayout.Zoom
            };
            iconColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
            processGrid.Columns.Add(iconColumn);

            processGrid.Columns.Add("ProcessName", "Процесс");
            processGrid.Columns.Add("Id", "PID");
            processGrid.Columns.Add("CPU", "CPU");
            processGrid.Columns.Add("Disk", "Диск (МБ/с)");
            processGrid.Columns.Add("Memory", "Память (МБ)");
            processGrid.Columns.Add("GPU", "GPU");
            processGrid.Columns.Add("Network", "Сеть (МБ/с)");

            processGrid.Columns["CPU"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Disk"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["ProcessName"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Id"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Memory"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["GPU"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Network"].SortMode = DataGridViewColumnSortMode.Programmatic;

            processGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            processGrid.ScrollBars = ScrollBars.Vertical;

            processGrid.Columns["Icon"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            processGrid.Columns["Icon"].Width = 28;
            processGrid.Columns["Icon"].MinimumWidth = 28;

            processGrid.Columns["ProcessName"].AutoSizeMode = DataGridViewAutoSizeColumnMode.DisplayedCells;
            processGrid.Columns["ProcessName"].MinimumWidth = 100;

            processGrid.Columns["Id"].FillWeight = 8;
            processGrid.Columns["CPU"].FillWeight = 12;
            processGrid.Columns["Disk"].FillWeight = 14;
            processGrid.Columns["Memory"].FillWeight = 20;
            processGrid.Columns["GPU"].FillWeight = 12;
            processGrid.Columns["Network"].FillWeight = 12;
            foreach (DataGridViewColumn c in processGrid.Columns)
                if (c.Name != "Icon" && c.Name != "ProcessName") c.MinimumWidth = 60;

            processGrid.Columns["ProcessName"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            processGrid.Columns["ProcessName"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (var name in new[] { "Id", "CPU", "Disk", "Memory", "GPU", "Network" })
            {
                processGrid.Columns[name].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                processGrid.Columns[name].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                processGrid.Columns[name].DefaultCellStyle.Padding = new Padding(6, 0, 8, 0);
                processGrid.Columns[name].HeaderCell.Style.Padding = new Padding(6, 0, 8, 0);
            }

            processGrid.AllowUserToAddRows = false;
            processGrid.ReadOnly = true;
            processGrid.RowTemplate.Height = 24;
            processGrid.ShowCellToolTips = false;
            processGrid.RowHeadersVisible = false;

            processGrid.DefaultCellStyle.SelectionBackColor = SelBack;
            processGrid.DefaultCellStyle.SelectionForeColor = SystemColors.ControlText;

            _ = Task.Run(() =>
            {
                var net = new Network();
                lock (_sampleLock)
                {
                    if (_isClosing) { net.Dispose(); return; }
                    _net = net;

                    try
                    {
                        totalCpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                        totalCpuCounter.NextValue();
                    }
                    catch { totalCpuCounter = null; }

                    try
                    {
                        totalDiskCritical = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total");
                        totalDiskCritical.NextValue();
                    }
                    catch { totalDiskCritical = null; }

                    try
                    {
                        if (PerformanceCounterCategory.Exists("GPU Engine"))
                            gpuCategory = new PerformanceCounterCategory("GPU Engine");
                    }
                    catch { gpuCategory = null; }
                }
            });

            if (_isClosing || IsDisposed) return;
            _ = UpdateCpuAsync(true);
            cpuTimer.Interval = 500;
            cpuTimer.Start();
        }

        private void CpuTimer_Tick(object? sender, EventArgs e)
        {
            cpuTimer.Interval = 1000;
            _ = UpdateCpuAsync(true);
        }

        private void button1_Click(object sender, EventArgs e) => _ = UpdateCpuAsync(true);

        private static string FormatCpuValue(double percent, bool hasLoad)
        {
            if (hasLoad && percent < 0.005) return "0.01%";
            return percent.ToString("0.00") + "%";
        }

        private static string FormatDiskValue(double mbPerSecond, bool hasLoad)
        {
            if (hasLoad && mbPerSecond < 0.005) return "0.01 МБ/с";
            return mbPerSecond.ToString("0.00") + " МБ/с";
        }

        private static string FormatMemoryValue(long bytes)
        {
            double mb = bytes / 1024.0 / 1024.0;
            return mb.ToString("0.00") + " МБ";
        }

        private static void ApplyHeaderStyle(DataGridViewColumn col, bool alert)
        {
            Color fore = alert ? Color.Red : SystemColors.ControlText;
            Color back = alert ? Color.LightYellow : SystemColors.Control;
            if (col.HeaderCell.Style.ForeColor != fore) col.HeaderCell.Style.ForeColor = fore;
            if (col.HeaderCell.Style.BackColor != back) col.HeaderCell.Style.BackColor = back;
        }

        private async Task UpdateCpuAsync(bool updateHeaders)
        {
            if (_isClosing || IsDisposed || _isUpdating || processGrid.Columns.Count == 0) return;
            _isUpdating = true;

            try
            {
                var knownIconPaths = new HashSet<string>(iconCache.Keys, StringComparer.OrdinalIgnoreCase);

                TickSnapshot? snapshot = await Task.Run(() =>
                {
                    lock (_sampleLock)
                    {
                        if (_isClosing) return null;

                        float totalCpu = 0f, totalDisk = 0f;
                        if (totalCpuCounter != null) { try { totalCpu = totalCpuCounter.NextValue(); } catch { } }
                        if (totalDiskCritical != null) { try { totalDisk = totalDiskCritical.NextValue(); } catch { } }
                        var ram = GetRamUsage();

                        DateTime now = DateTime.UtcNow;
                        double intervalMs = previousSampleTime == DateTime.MinValue
                            ? 0 : (now - previousSampleTime).TotalMilliseconds;

                        var rawProcesses = ReadProcessSnapshot();
                        var (gpuByPid, gpuTotal) = ReadGpuUsage();
                        var net = _net;
                        bool netRunning = net != null && net.IsRunning;
                        var (netByPid, netTotal) = netRunning ? net!.ReadRates() : (new Dictionary<int, double>(), 0.0);
                        var endpoints = netRunning ? net!.SnapshotEndpoints() : new Dictionary<int, List<Network.Endpoint>>();

                        var currentPids = new Dictionary<int, ProcessData>(rawProcesses.Count);
                        var newIcons = new Dictionary<string, Image?>(StringComparer.OrdinalIgnoreCase);

                        foreach (var proc in rawProcesses)
                        {
                            int pid = proc.Pid;
                            string name = proc.Name;

                            bool sameAsBefore = !previousProcessNames.TryGetValue(pid, out string? oldName) ||
                                                string.Equals(oldName, name, StringComparison.OrdinalIgnoreCase);

                            string path;
                            if (sameAsBefore && _bgLastProcesses.TryGetValue(pid, out ProcessData? prevData)) path = prevData.Path;
                            else path = GetProcessPath(pid);

                            if (!string.IsNullOrEmpty(path) && !knownIconPaths.Contains(path) && !newIcons.ContainsKey(path))
                                newIcons[path] = ExtractIconBitmap(path);

                            double percent = 0.0, mbPerSecond = 0.0;
                            bool hasCpuLoad = false, hasDiskLoad = false;
                            string cpuValue = "0", diskValue = "0";
                            TimeSpan cpuTime = TimeSpan.FromTicks(proc.CpuTicks);
                            ulong currentDiskBytes = proc.DiskBytes;
                            long memoryBytes = proc.PrivateWorkingSet;

                            if (pid != 0)
                            {
                                if (intervalMs > 0 && sameAsBefore && previousCpu.TryGetValue(pid, out TimeSpan oldCpu))
                                {
                                    long deltaTicks = (cpuTime - oldCpu).Ticks;
                                    if (deltaTicks > 0)
                                    {
                                        hasCpuLoad = true;
                                        percent = (cpuTime - oldCpu).TotalMilliseconds / intervalMs / Environment.ProcessorCount * 100.0;
                                        percent = Math.Max(0, percent);
                                    }
                                    cpuValue = FormatCpuValue(percent, hasCpuLoad);
                                }

                                if (intervalMs > 0 && sameAsBefore && previousDiskBytes.TryGetValue(pid, out ulong oldDisk))
                                {
                                    ulong diff = currentDiskBytes >= oldDisk ? currentDiskBytes - oldDisk : 0;
                                    if (diff > 0)
                                    {
                                        hasDiskLoad = true;
                                        mbPerSecond = diff / 1024.0 / 1024.0 / (intervalMs / 1000.0);
                                        mbPerSecond = Math.Max(0, mbPerSecond);
                                    }
                                    diskValue = FormatDiskValue(mbPerSecond, hasDiskLoad);
                                }
                            }

                            double gpuPercent = 0;
                            string gpuValue = "0";
                            if (gpuByPid.TryGetValue(pid, out double g))
                            {
                                gpuPercent = Math.Min(100, g);
                                gpuValue = gpuPercent.ToString("0.0") + "%";
                            }

                            double netMb = netByPid.TryGetValue(pid, out double nm) ? nm : 0;
                            string netText = netMb > 0 ? netMb.ToString("0.00") + " МБ/с" : "0";

                            bool measurable =
                                !string.Equals(cpuValue, "—", StringComparison.Ordinal) ||
                                !string.Equals(diskValue, "0", StringComparison.Ordinal) ||
                                gpuPercent > 0 || netMb > 0;

                            currentPids[pid] = new ProcessData
                            {
                                Name = name,
                                Path = path,
                                ParentPid = proc.ParentPid,
                                CpuPercent = percent,
                                DiskMbPerSec = mbPerSecond,
                                CpuText = cpuValue,
                                DiskText = diskValue,
                                Measurable = measurable,
                                MemoryBytes = memoryBytes,
                                MemoryText = memoryBytes > 0 ? FormatMemoryValue(memoryBytes) : "—",
                                GpuPercent = gpuPercent,
                                GpuText = gpuValue,
                                NetworkMbPerSec = netMb,
                                NetworkText = netText
                            };

                            previousProcessNames[pid] = name;
                            if (pid != 0 && cpuTime > TimeSpan.Zero) previousCpu[pid] = cpuTime; else previousCpu.Remove(pid);
                            if (pid != 0 && currentDiskBytes > 0) previousDiskBytes[pid] = currentDiskBytes; else previousDiskBytes.Remove(pid);
                        }

                        var deadPids = new List<int>();
                        foreach (int oldPid in previousProcessNames.Keys)
                            if (!currentPids.ContainsKey(oldPid)) deadPids.Add(oldPid);
                        foreach (int oldPid in deadPids)
                        {
                            previousProcessNames.Remove(oldPid);
                            previousCpu.Remove(oldPid);
                            previousDiskBytes.Remove(oldPid);
                        }

                        _bgLastProcesses = currentPids;
                        previousSampleTime = now;

                        return new TickSnapshot
                        {
                            Processes = currentPids,
                            DeadPids = deadPids,
                            NewIcons = newIcons,
                            TotalCpu = totalCpu,
                            TotalDisk = totalDisk,
                            GpuTotal = gpuTotal,
                            HasGpu = gpuCategory != null,
                            NetTotal = netTotal,
                            NetRunning = netRunning,
                            NetByPid = netByPid,
                            Endpoints = endpoints,
                            Ram = ram
                        };
                    }
                });

                if (snapshot == null) return;

                if (_isClosing || IsDisposed)
                {
                    foreach (Image? icon in snapshot.NewIcons.Values) icon?.Dispose();
                    return;
                }

                foreach (var kv in snapshot.NewIcons) iconCache[kv.Key] = kv.Value;
                foreach (int deadPid in snapshot.DeadPids) collapsedPids.Remove(deadPid);

                if (updateHeaders)
                {
                    var cpuCol = processGrid.Columns["CPU"];
                    var diskCol = processGrid.Columns["Disk"];
                    var memCol = processGrid.Columns["Memory"];
                    var gpuCol = processGrid.Columns["GPU"];
                    var netCol = processGrid.Columns["Network"];

                    cpuCol.HeaderText = $"ЦП: {snapshot.TotalCpu:0.0}%";
                    ApplyHeaderStyle(cpuCol, snapshot.TotalCpu >= totalCpuCritical);

                    diskCol.HeaderText = $"Диск: {snapshot.TotalDisk:0.0}%";
                    ApplyHeaderStyle(diskCol, snapshot.TotalDisk >= 80.0f);

                    if (snapshot.Ram.total > 0)
                    {
                        double usedGb = snapshot.Ram.used / 1024.0 / 1024.0 / 1024.0;
                        double totalGb = snapshot.Ram.total / 1024.0 / 1024.0 / 1024.0;
                        memCol.HeaderText = $"ОЗУ: {snapshot.Ram.percent}% ({usedGb:0.0}/{totalGb:0.0} ГБ)";
                        ApplyHeaderStyle(memCol, snapshot.Ram.percent >= 85);
                    }

                    if (snapshot.HasGpu)
                    {
                        gpuCol.HeaderText = $"GPU: {snapshot.GpuTotal:0.0}%";
                        ApplyHeaderStyle(gpuCol, snapshot.GpuTotal >= 80);
                    }

                    netCol.HeaderText = snapshot.NetRunning
                        ? $"Сеть: {snapshot.NetTotal:0.0} МБ/с"
                        : "Сеть: — (нужен админ)";
                }

                lastProcesses = snapshot.Processes;
                LastNetByPid = snapshot.NetByPid;
                LastNetEndpoints = snapshot.Endpoints;

                warmupPasses++;
                RefreshRows(warmupPasses <= 2);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Processarium: update error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _isUpdating = false;
            }
        }

        private List<int> MySort(List<int> pids)
        {
            var list = pids.ToList();
            string? col = _sortColumn;
            bool asc = _sortAscending;

            list.Sort((a, b) =>
            {
                int r = col switch
                {
                    "ProcessName" => string.Compare(lastProcesses[a].Name, lastProcesses[b].Name, StringComparison.OrdinalIgnoreCase),
                    "Id" => a.CompareTo(b),
                    "CPU" => lastProcesses[a].CpuPercent.CompareTo(lastProcesses[b].CpuPercent),
                    "Disk" => lastProcesses[a].DiskMbPerSec.CompareTo(lastProcesses[b].DiskMbPerSec),
                    "Memory" => lastProcesses[a].MemoryBytes.CompareTo(lastProcesses[b].MemoryBytes),
                    "GPU" => lastProcesses[a].GpuPercent.CompareTo(lastProcesses[b].GpuPercent),
                    "Network" => lastProcesses[a].NetworkMbPerSec.CompareTo(lastProcesses[b].NetworkMbPerSec),
                    _ => 0
                };
                if (r == 0) r = a.CompareTo(b);
                return asc ? r : -r;
            });
            return list;
        }

        private void UpdateSortGlyphs()
        {
            foreach (DataGridViewColumn c in processGrid.Columns)
            {
                if (c.SortMode != DataGridViewColumnSortMode.Programmatic) continue;
                c.HeaderCell.SortGlyphDirection = c.Name == _sortColumn
                    ? (_sortAscending ? SortOrder.Ascending : SortOrder.Descending)
                    : SortOrder.None;
            }
        }

        private void RefreshRows(bool forceRebuild)
        {
            if (processGrid.Columns.Count == 0) return;

            var children = new Dictionary<int, List<int>>();
            var roots = new List<int>();

            foreach (var kvp in lastProcesses)
            {
                int pid = kvp.Key;
                int parent = kvp.Value.ParentPid;
                if (parent >= 0 && parent != pid && lastProcesses.ContainsKey(parent))
                {
                    if (!children.TryGetValue(parent, out List<int>? list)) { list = new List<int>(); children[parent] = list; }
                    list.Add(pid);
                }
                else roots.Add(pid);
            }

            var visitState = new Dictionary<int, int>(lastProcesses.Count);
            foreach (int startPid in lastProcesses.Keys)
            {
                if (visitState.ContainsKey(startPid)) continue;
                var path = new List<int>();
                int current = startPid;
                while (current >= 0 && lastProcesses.TryGetValue(current, out var info))
                {
                    if (visitState.TryGetValue(current, out int st))
                    {
                        if (st == 1)
                        {
                            int pp = info.ParentPid;
                            if (children.TryGetValue(pp, out var list)) list.Remove(current);
                            roots.Add(current);
                        }
                        break;
                    }
                    visitState[current] = 1;
                    path.Add(current);
                    int parent = info.ParentPid;
                    if (parent < 0 || parent == current || !lastProcesses.ContainsKey(parent)) break;
                    current = parent;
                }
                foreach (int node in path) visitState[node] = 2;
            }

            _subtreeCpu = new Dictionary<int, double>(lastProcesses.Count);
            double CalcSubtree(int pid)
            {
                double sum = lastProcesses.TryGetValue(pid, out var pd0) ? pd0.CpuPercent : 0;
                if (children.TryGetValue(pid, out var kids0))
                    foreach (int k in kids0) sum += CalcSubtree(k);
                _subtreeCpu[pid] = sum;
                return sum;
            }
            foreach (int root in roots.Distinct().ToList()) CalcSubtree(root);

            var desired = new List<GridRowData>(lastProcesses.Count);

            if (_sortColumn != null)
            {
                foreach (int pid in MySort(lastProcesses.Keys.ToList()))
                {
                    var d = lastProcesses[pid];
                    bool hasChildren = children.TryGetValue(pid, out var kk) && kk.Count > 0;
                    string arrow = hasChildren ? (collapsedPids.Contains(pid) ? "► " : "▼ ") : "   ";
                    desired.Add(MakeRow(pid, d, arrow + d.Name, hasChildren));
                }
                displayOrder = desired.Select(x => x.Pid).ToList();
            }
            else
            {
                // ветки ├─ └─ │ рисуются ТОЛЬКО у строк семьи выбранного процесса;
                // все остальные строки — обычные отступы, без веток
                void AddNode(int pid, string prefix, bool isLast, bool isRoot, int depth)
                {
                    var data = lastProcesses[pid];
                    bool hasChildren = children.TryGetValue(pid, out List<int>? kids) && kids.Count > 0;
                    bool expanded = hasChildren && !collapsedPids.Contains(pid);
                    string arrow = hasChildren ? (expanded ? "▼ " : "► ") : "   ";

                    string display;
                    if (_familyPids.Contains(pid))
                    {
                        string branch = isRoot ? "" : prefix + (isLast ? "└─ " : "├─ ");
                        display = branch + arrow + data.Name;
                    }
                    else
                    {
                        display = new string(' ', depth * 4) + arrow + data.Name;
                    }

                    desired.Add(MakeRow(pid, data, display, hasChildren));
                    if (expanded && kids != null)
                    {
                        var sorted = MySort(kids);
                        string childPrefix = isRoot ? "" : prefix + (isLast ? "    " : "│   ");
                        for (int i = 0; i < sorted.Count; i++)
                            AddNode(sorted[i], childPrefix, i == sorted.Count - 1, false, depth + 1);
                    }
                }
                foreach (int root in MySort(roots.Distinct().ToList())) AddNode(root, "", true, true, 0);
                displayOrder = desired.Select(d => d.Pid).ToList();
            }

            var existingRows = new Dictionary<int, DataGridViewRow>(processGrid.Rows.Count);
            var currentPidsOrder = new List<int>(processGrid.Rows.Count);
            bool structureMatches = true;
            foreach (DataGridViewRow row in processGrid.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Tag is RowMetrics m)
                {
                    currentPidsOrder.Add(m.Pid);
                    if (!existingRows.TryAdd(m.Pid, row)) structureMatches = false;
                }
                else structureMatches = false;
            }
            if (currentPidsOrder.Count != desired.Count) structureMatches = false;

            bool sameOrder = structureMatches;
            if (sameOrder)
                for (int i = 0; i < desired.Count; i++)
                    if (currentPidsOrder[i] != desired[i].Pid) { sameOrder = false; break; }

            if (sameOrder)
            {
                foreach (var spec in desired) ApplyRow(existingRows[spec.Pid], spec);
                return;
            }

            int firstDisplayedRow = processGrid.FirstDisplayedScrollingRowIndex;
            SendMessage(processGrid.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            processGrid.SuspendLayout();
            try
            {
                processGrid.Rows.Clear();
                var rows = new DataGridViewRow[desired.Count];
                for (int i = 0; i < desired.Count; i++)
                {
                    var spec = desired[i];
                    var row = new DataGridViewRow();
                    row.CreateCells(processGrid, spec.Icon, spec.Name, spec.Pid, spec.CpuText, spec.DiskText, spec.MemoryText, spec.GpuText, spec.NetworkText);
                    ApplyRowStyle(row, spec);
                    row.Tag = spec.Metrics;
                    rows[i] = row;
                }
                if (rows.Length > 0) processGrid.Rows.AddRange(rows);

                if (firstDisplayedRow >= 0 && processGrid.Rows.Count > 0)
                {
                    int targetIndex = Math.Min(firstDisplayedRow, processGrid.Rows.Count - 1);
                    if (processGrid.Rows[targetIndex].Visible)
                        processGrid.FirstDisplayedScrollingRowIndex = targetIndex;
                }
            }
            finally
            {
                processGrid.ResumeLayout(false);
                SendMessage(processGrid.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                processGrid.Invalidate();
            }
        }

        private GridRowData MakeRow(int pid, ProcessData data, string displayName, bool hasChildren)
        {
            double heatCpu = data.CpuPercent;
            if (hasChildren && _subtreeCpu.TryGetValue(pid, out double sub))
                heatCpu = Math.Max(heatCpu, sub);

            return new GridRowData
            {
                Name = displayName,
                Pid = pid,
                CpuText = data.CpuText,
                DiskText = data.DiskText,
                MemoryText = data.MemoryText,
                GpuText = data.GpuText,
                NetworkText = data.NetworkText,
                Highlight = string.Equals(data.Name, processNoteName, StringComparison.OrdinalIgnoreCase)
                            && data.CpuPercent >= processCritical,
                Bold = heatCpu >= 5.0 || data.DiskMbPerSec >= 1.0,
                Icon = GetCachedIcon(data.Path),
                Metrics = new RowMetrics
                {
                    CpuPercent = heatCpu,
                    DiskMbPerSecond = data.DiskMbPerSec,
                    HasChildren = hasChildren,
                    Pid = pid
                }
            };
        }

        private void ApplyRowStyle(DataGridViewRow row, GridRowData spec)
        {
            bool family = _familyPids.Contains(spec.Pid);
            Color back = spec.Highlight ? Color.Red : (family ? FamilyBack : GetHeatColor(spec.Metrics.CpuPercent));
            Color fore = spec.Highlight ? Color.White : SystemColors.ControlText;
            // у семьи выделение тоже синее — чтобы выбранный ПКМ процесс не терял цвет
            Color selBack = spec.Highlight ? Color.Red : (family ? FamilySelBack : SelBack);
            Font? targetFont = spec.Bold ? boldFont : null;

            row.DefaultCellStyle.BackColor = back;
            row.DefaultCellStyle.ForeColor = fore;
            row.DefaultCellStyle.SelectionBackColor = selBack;
            row.DefaultCellStyle.SelectionForeColor = fore;
            row.DefaultCellStyle.Font = targetFont;
        }

        private void ApplyRow(DataGridViewRow row, GridRowData spec)
        {
            if (!ReferenceEquals(row.Cells["Icon"].Value, spec.Icon)) row.Cells["Icon"].Value = spec.Icon;
            if (!string.Equals(row.Cells["ProcessName"].Value as string, spec.Name, StringComparison.Ordinal)) row.Cells["ProcessName"].Value = spec.Name;
            if (!string.Equals(row.Cells["CPU"].Value as string, spec.CpuText, StringComparison.Ordinal)) row.Cells["CPU"].Value = spec.CpuText;
            if (!string.Equals(row.Cells["Disk"].Value as string, spec.DiskText, StringComparison.Ordinal)) row.Cells["Disk"].Value = spec.DiskText;
            if (!string.Equals(row.Cells["Memory"].Value as string, spec.MemoryText, StringComparison.Ordinal)) row.Cells["Memory"].Value = spec.MemoryText;
            if (!string.Equals(row.Cells["GPU"].Value as string, spec.GpuText, StringComparison.Ordinal)) row.Cells["GPU"].Value = spec.GpuText;
            if (!string.Equals(row.Cells["Network"].Value as string, spec.NetworkText, StringComparison.Ordinal)) row.Cells["Network"].Value = spec.NetworkText;

            ApplyRowStyle(row, spec);
            row.Tag = spec.Metrics;
        }

        private void ProcessGrid_ColumnHeaderMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex != -1) return;
            var col = processGrid.Columns[e.ColumnIndex];
            if (col.SortMode != DataGridViewColumnSortMode.Programmatic) return;

            if (_sortColumn == col.Name) _sortAscending = !_sortAscending;
            else { _sortColumn = col.Name; _sortAscending = col.Name == "ProcessName"; }

            UpdateSortGlyphs();
            RefreshRows(true);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _isClosing = true;
            cpuTimer.Stop();
            cpuTimer.Dispose();

            Network? netToDispose;
            lock (_sampleLock)
            {
                totalCpuCounter?.Dispose(); totalCpuCounter = null;
                totalDiskCritical?.Dispose(); totalDiskCritical = null;
                _prevGpuSamples.Clear();
                if (_spiBuffer != IntPtr.Zero) { Marshal.FreeHGlobal(_spiBuffer); _spiBuffer = IntPtr.Zero; _spiBufferSize = 0; }
                netToDispose = _net; _net = null;
            }

            netToDispose?.Dispose();
            boldFont?.Dispose();
            foreach (Image? icon in iconCache.Values) icon?.Dispose();
            iconCache.Clear();
            _processOverForm?.Close();
            _netScanner?.Close();
            base.OnFormClosed(e);
        }

        private void processGrid_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (_sortColumn == null &&
                e.Button == MouseButtons.Left &&
                e.RowIndex >= 0 && e.RowIndex < processGrid.Rows.Count &&
                e.ColumnIndex >= 0 &&
                e.ColumnIndex == processGrid.Columns["ProcessName"].Index)
            {
                var clickedRow = processGrid.Rows[e.RowIndex];
                if (!clickedRow.IsNewRow && clickedRow.Tag is RowMetrics clickedMetrics && clickedMetrics.HasChildren)
                {
                    if (!collapsedPids.Add(clickedMetrics.Pid)) collapsedPids.Remove(clickedMetrics.Pid);
                    ClearFamily();
                    RefreshRows(false);
                    return;
                }
            }

            if (e.Button == MouseButtons.Left)
            {
                if (_familyPids.Count > 0) { ClearFamily(); RefreshRows(false); }
                return;
            }

            if (e.Button != MouseButtons.Right) return;
            if (e.RowIndex < 0 || e.RowIndex >= processGrid.Rows.Count) return;
            var row = processGrid.Rows[e.RowIndex];
            if (row.IsNewRow) return;
            if (!int.TryParse(Convert.ToString(row.Cells["Id"].Value), out int pid)) return;

            _selectedPid = pid;
            _selectedProcessName = lastProcesses.TryGetValue(pid, out var pd)
                ? pd.Name
                : (Convert.ToString(row.Cells["ProcessName"].Value) ?? "");

            processGrid.ClearSelection();
            row.Selected = true;
            processContextMenu.Show(Cursor.Position);
        }

        private void processContextMenu_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            try { using var proc = Process.GetProcessById(_selectedPid); }
            catch
            {
                e.Cancel = true;
                MessageBox.Show("Процесс уже завершён.", "Processarium", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private string ResolveSelectedProcessPath()
        {
            if (lastProcesses.TryGetValue(_selectedPid, out ProcessData? cached) && !string.IsNullOrEmpty(cached.Path))
                return cached.Path;
            using var proc = Process.GetProcessById(_selectedPid);
            return proc.MainModule?.FileName ?? "";
        }

        private void miOpenLocation_Click(object sender, EventArgs e)
        {
            try
            {
                string path = ResolveSelectedProcessPath();
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    MessageBox.Show("Не удалось определить путь к файлу.\nПроцесс может быть системным или доступ запрещён.",
                        "Processarium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                Process.Start("explorer.exe", $"/select,\"{path}\"");
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 5)
            {
                MessageBox.Show("Доступ запрещён.", "Ошибка доступа", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException)
            {
                MessageBox.Show("Процесс уже завершён.", "Processarium", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void miKillProcess_Click(object sender, EventArgs e)
        {
            var result = MessageBox.Show(
                $"Вы уверены, что хотите завершить процесс \"{_selectedProcessName}\" (PID {_selectedPid})?\n\nЭто может привести к потере несохранённых данных.",
                "Подтверждение завершения", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes) return;
            try
            {
                using var proc = Process.GetProcessById(_selectedPid);
                proc.Kill();
                MessageBox.Show($"Процесс \"{_selectedProcessName}\" успешно завершён.", "Processarium", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 5)
            {
                MessageBox.Show("Недостаточно прав для завершения процесса.", "Ошибка доступа", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException) { }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void miProperties_Click(object sender, EventArgs e)
        {
            try
            {
                string path = ResolveSelectedProcessPath();
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    MessageBox.Show("Не удалось определить путь к файлу.", "Processarium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SHObjectProperties(this.Handle, 2, path, null);
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 5)
            {
                MessageBox.Show("Доступ запрещён.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException) { }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CopyMenuItem_Click(object? sender, EventArgs e)
        {
            if (_selectedPid <= 0) return;
            try
            {
                string text = ProcessInspector.Describe(_selectedPid);
                if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка копирования", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ПоискВИнтернетеToolStripMenuItem_Click(object? sender, EventArgs e)
        {
            if (_selectedPid <= 0 || string.IsNullOrEmpty(_selectedProcessName)) return;
            try
            {
                var f = new AiSearch(_selectedProcessName);
                f.Show();
            }
            catch
            {
                string q = Uri.EscapeDataString(_selectedProcessName + " process windows");
                try { Process.Start(new ProcessStartInfo("https://duckduckgo.com/?q=" + q) { UseShellExecute = true }); } catch { }
            }
        }

        private void MiNetworkScanner_Click(object? sender, EventArgs e)
        {
            if (_netScanner == null || _netScanner.IsDisposed)
            {
                _netScanner = new NetworkScanner(() => LastNetByPid, _selectedPid, _selectedProcessName, () => LastNetEndpoints);
                _netScanner.FormClosed += (s, a) => _netScanner = null;
                _netScanner.Show();
            }
            else _netScanner.Activate();
        }

        private void button1_Click_1(object sender, EventArgs e)
        {
            if (_processOverForm == null || _processOverForm.IsDisposed)
            {
                _processOverForm = new ProcessOver();
                _processOverForm.FormClosed += (s, args) => _processOverForm = null;
                _processOverForm.Show();
            }
            else
            {
                if (_processOverForm.WindowState == FormWindowState.Minimized)
                    _processOverForm.WindowState = FormWindowState.Normal;
                _processOverForm.Activate();
                _processOverForm.BringToFront();
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (_netScanner == null || _netScanner.IsDisposed)
            {
                _netScanner = new NetworkScanner(
                    () => LastNetByPid,
                    _selectedPid > 0 ? _selectedPid : null,
                    _selectedProcessName,
                    () => LastNetEndpoints);
                _netScanner.FormClosed += (s, a) => _netScanner = null;
                _netScanner.Show();
            }
            else
            {
                if (_netScanner.WindowState == FormWindowState.Minimized)
                    _netScanner.WindowState = FormWindowState.Normal;
                _netScanner.Activate();
                _netScanner.BringToFront();
            }
        }
    }
}