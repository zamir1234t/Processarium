using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Processarium
{
    public partial class Processarium : Form
    {
        // прошлые замеры cpu по pid. процент = разница сейчас и на прошлом тике
        private Dictionary<int, TimeSpan> previousCpu =
            new Dictionary<int, TimeSpan>();

        // то же для диска: байты ввода-вывода на прошлом тике
        private Dictionary<int, ulong> previousDiskBytes =
            new Dictionary<int, ulong>();

        // имена прошлого тика. pid тот же а имя другое = pid переиспользовали
        private Dictionary<int, string> previousProcessNames =
            new Dictionary<int, string>();

        // когда был прошлый замер, чтобы знать интервал
        private DateTime previousSampleTime = DateTime.MinValue;

        private readonly System.Windows.Forms.Timer cpuTimer =
            new System.Windows.Forms.Timer();

        private PerformanceCounter totalCpuCounter = null!;
        private PerformanceCounter totalDiskCritical = null!;

        // поэтому создаём в try и везде проверяем на null. если её нет — колонка GPU будет с прочерками
        private PerformanceCounterCategory? gpuCategory;
        private readonly Dictionary<string, PerformanceCounter> gpuCounters =
            new Dictionary<string, PerformanceCounter>();
        private DateTime gpuLastRefresh = DateTime.MinValue;

        private const double processCritical = 20.0;
        private const float totalCpuCritical = 80.0f;
        private const string processNoteName = "notepad";

        private int _selectedPid = -1;
        private string _selectedProcessName = "";

        private readonly HashSet<int> collapsedPids = new HashSet<int>();

        private Dictionary<int, ProcessData> lastProcesses =
            new Dictionary<int, ProcessData>();

        // ПОРЯДОК строк сверху вниз. сам не меняется, только вставка новых и удаление мёртвых.
        // пересортировываем на первых двух проходах (прогрев) и когда юзер кликнул по заголовку
        private List<int> displayOrder = new List<int>();

        // выбранный столбец сортировки; null = сортировка по умолчанию (CPU+Disk+GPU)
        private string? _sortColumn;
        private bool _sortAscending;

        private int warmupPasses = 0;

        private readonly Dictionary<string, Image?> iconCache =
            new Dictionary<string, Image?>(StringComparer.OrdinalIgnoreCase);

        private Font boldFont = null!;

        // для всплывающей формы с графиком процесса, чтобы не создавать каждый раз новую
        private ProcessOver? _processOverForm;

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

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
        // реальный размер структуры PROCESS_BASIC_INFORMATION = 48 байт на x64, 24 байта на x86 в общем говоря память реальный его обьем 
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
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(
            int infoClass, IntPtr buffer, uint length, out uint returnLength);

        // pid -> частный рабочий набор в байтах
        private static Dictionary<int, long> ReadPrivateWorkingSets()
        {
            var result = new Dictionary<int, long>();
            uint size = 1024 * 1024;
            IntPtr buffer = IntPtr.Zero;
            int status;
            while (true)
            {
                buffer = Marshal.AllocHGlobal((int)size);
                status = NtQuerySystemInformation(5, buffer, size, out _);
                if (status == unchecked((int)0xC0000004))
                {
                    Marshal.FreeHGlobal(buffer);
                    buffer = IntPtr.Zero;
                    size *= 2;
                    continue;
                }
                break;
            }
            if (status != 0)
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                return result;
            }
            IntPtr cur = buffer;
            while (true)
            {
                var spi = Marshal.PtrToStructure<SYSTEM_PROCESS_INFORMATION>(cur);
                result[spi.UniqueProcessId.ToInt32()] = spi.WorkingSetPrivateSize;
                if (spi.NextEntryOffset == 0) break;
                cur = IntPtr.Add(cur, (int)spi.NextEntryOffset);
            }
            Marshal.FreeHGlobal(buffer);
            return result;
        }

        // сколько всего и сколько свободно ОЗУ на машине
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
        private static extern bool GetProcessIoCounters(
            IntPtr processHandle, out IoCounters counters);

        // право только спрашивать (0x1000) -> хватает для родителя и пути
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(
            uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(
            IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("ntdll.dll")]
        private static extern int NtQueryInformationProcess(
            IntPtr processHandle, int processInformationClass,
            ref PROCESS_BASIC_INFORMATION processInformation,
            int processInformationLength, out int returnLength);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SHObjectProperties(
            IntPtr hwnd, uint dwType, string pszObject, string? pszPage);

        // общая память машины: занято / всего / процент
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        // заморозка отрисовки на время пересборки -> нет прыжка вверх-вниз
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(
            IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private const int WM_SETREDRAW = 0x000B;

        private sealed class RowMetrics
        {
            public double CpuPercent { get; init; }
            public double DiskMbPerSecond { get; init; }
            public bool IsActive { get; init; }
            public bool HasChildren { get; init; }
            public int Pid { get; init; }
        }

        private sealed class GridRowData
        {
            public string Key { get; init; } = "";
            public string Name { get; init; } = "";
            public int Pid { get; init; }
            public string CpuText { get; init; } = "";
            public string DiskText { get; init; } = "";
            public string MemoryText { get; init; } = "";
            public string GpuText { get; init; } = "";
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
            public bool IsActive { get; init; }
            public bool Measurable { get; init; }
            public long MemoryBytes { get; init; }
            public string MemoryText { get; init; } = "—";
            // запоминаем отказ доступа к CPU, чтобы не ловить Win32Exception каждый тик
            public bool CpuAccessDenied { get; init; }
            public double GpuPercent { get; init; }
            public string GpuText { get; init; } = "0";
        }

        // объединили получение ParentPid и пути в один вызов OpenProcess(0x1000) + CloseHandle
        // вместо двух отдельных открытий хендла на каждый процесс.
        private static (int parentPid, string path) GetProcessParentAndPath(int pid)
        {
            IntPtr handle = OpenProcess(0x1000, false, pid);
            if (handle == IntPtr.Zero) return (-1, "");
            try
            {
                int parentPid = -1;
                var pbi = new PROCESS_BASIC_INFORMATION();
                if (NtQueryInformationProcess(
                        handle, 0, ref pbi,
                        Marshal.SizeOf<PROCESS_BASIC_INFORMATION>(), out _) == 0)
                {
                    parentPid = pbi.InheritedFromUniqueProcessId.ToInt32();
                }

                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                string path = QueryFullProcessImageName(handle, 0, sb, ref size)
                    ? sb.ToString() : "";

                return (parentPid, path);
            }
            finally { CloseHandle(handle); }
        }

        // иконка лежит внутри самого exe, вытаскиваем оттуда, кэшируем по пути
        private Image? GetIconForPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (iconCache.TryGetValue(path, out Image? cached)) return cached;
            Image? image = null;
            try
            {
                using Icon? icon = Icon.ExtractAssociatedIcon(path);
                if (icon != null) image = icon.ToBitmap();
            }
            catch { }
            iconCache[path] = image;
            return image;
        }

        // фон по нагрузке cpu: чем больше тем теплее. Empty = обычный белый
        private static Color GetHeatColor(double cpu)
        {
            if (cpu < 0.05) return Color.Empty;
            if (cpu < 5) return Color.FromArgb(255, 255, 224);
            if (cpu < 20) return Color.FromArgb(255, 235, 170);
            if (cpu < 50) return Color.FromArgb(255, 210, 120);
            return Color.FromArgb(255, 170, 90);
        }

        // общая ОЗУ машины: (занято байт, всего байт, процент). нули если не удалось
        private static (ulong used, ulong total, uint percent) GetRamUsage()
        {
            var m = new MEMORYSTATUSEX();
            m.dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>();
            if (!GlobalMemoryStatusEx(ref m))
                return (0, 0, 0);

            ulong used = m.ullTotalPhys - m.ullAvailPhys;
            return (used, m.ullTotalPhys, m.dwMemoryLoad);
        }

        // из имени экземпляра "pid_1234_luid_0x..._engtype_3D" достаём 1234
        private static int ParsePidFromGpuInstance(string instance)
        {
            const string prefix = "pid_";
            if (!instance.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return -1;
            int end = instance.IndexOf('_', prefix.Length);
            if (end < 0) end = instance.Length;
            string digits = instance.Substring(prefix.Length, end - prefix.Length);
            return int.TryParse(digits, out int pid) ? pid : -1;
        }

        // GPU Engine: читаем все экземпляры движков, суммируем по pid и по типу движка.
        private (Dictionary<int, double> byPid, double total) ReadGpuUsage()
        {
            var result = new Dictionary<int, double>();
            var engineTotals = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (gpuCategory == null) return (result, 0);

            try
            {
                if ((DateTime.UtcNow - gpuLastRefresh).TotalSeconds >= 2 || gpuCounters.Count == 0)
                {
                    gpuLastRefresh = DateTime.UtcNow;
                    string[] instances;
                    try { instances = gpuCategory.GetInstanceNames(); }
                    catch { return (result, 0); }

                    var alive = new HashSet<string>(instances);

                    // убираем счётчики умерших процессов
                    foreach (var key in gpuCounters.Keys.ToList())
                        if (!alive.Contains(key))
                        {
                            gpuCounters[key].Dispose();
                            gpuCounters.Remove(key);
                        }

                    // добавляем счётчики новых движков
                    foreach (string inst in instances)
                    {
                        if (gpuCounters.ContainsKey(inst)) continue;
                        try
                        {
                            var c = new PerformanceCounter("GPU Engine", "Utilization Percentage", inst, true);
                            c.NextValue(); // прогрев, первое значение мусор
                            gpuCounters[inst] = c;
                        }
                        catch { /* экземпляр мог исчезнуть пока создавали */ }
                    }
                }

                foreach (var kvp in gpuCounters)
                {
                    float v;
                    try { v = kvp.Value.NextValue(); }
                    catch { continue; }
                    if (v <= 0) continue;

                    // по процессу складываем все его движки
                    int pid = ParsePidFromGpuInstance(kvp.Key);
                    if (pid >= 0)
                    {
                        result.TryGetValue(pid, out double sum);
                        result[pid] = sum + v;
                    }

                    // по типу движка копим отдельно: общая загрузка = максимум по движкам,
                    // а не сумма (они работают параллельно, сумма завысила бы цифру)
                    string eng = "other";
                    int ei = kvp.Key.LastIndexOf("_engtype_", StringComparison.OrdinalIgnoreCase);
                    if (ei >= 0) eng = kvp.Key.Substring(ei + "_engtype_".Length);
                    engineTotals.TryGetValue(eng, out double es);
                    engineTotals[eng] = es + v;
                }
            }
            catch { /* категория могла отвалиться */ }

            double total = 0;
            foreach (double v in engineTotals.Values)
                if (v > total) total = v;

            return (result, Math.Min(100, total));
        }

        // видимость и глубина за один проход с кэшем на время RefreshRows
        private (bool visible, int depth) GetVisibilityAndDepth(
            int pid, Dictionary<int, (bool visible, int depth)> cache)
        {
            if (cache.TryGetValue(pid, out var cached)) return cached;
            if (!lastProcesses.TryGetValue(pid, out var data))
                return cache[pid] = (false, 0);

            int parent = data.ParentPid;
            if (parent < 0 || parent == pid || !lastProcesses.ContainsKey(parent))
                return cache[pid] = (true, 0);

            // защита от циклов при обходе: временно помечаем текущий узел
            cache[pid] = (true, 0);
            var (parentVisible, parentDepth) = GetVisibilityAndDepth(parent, cache);
            bool visible = parentVisible && !collapsedPids.Contains(parent);
            var result = (visible, parentDepth + 1);
            cache[pid] = result;
            return result;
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
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            processGrid.Columns.Clear();

            var iconColumn = new DataGridViewImageColumn
            {
                Name = "Icon",
                HeaderText = "",
                ToolTipText = "",          // убираем дежурную подсказку "Изображение"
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

            processGrid.Columns["CPU"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Disk"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["ProcessName"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Id"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Memory"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["GPU"].SortMode = DataGridViewColumnSortMode.Programmatic;

            // убираем пустую строку добавления NewRow и запрещаем редактирование ячеек
            processGrid.AllowUserToAddRows = false;
            processGrid.ReadOnly = true;
            processGrid.RowTemplate.Height = 24;
            processGrid.ShowCellToolTips = false;   // выключаем ВСЕ всплывающие подсказки таблицы
            processGrid.RowHeadersVisible = false; // убираем левый служебный столбец со стрелкой

            processGrid.DefaultCellStyle.SelectionBackColor = SystemColors.Window;
            processGrid.DefaultCellStyle.SelectionForeColor = SystemColors.WindowText;

            totalCpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            totalCpuCounter.NextValue();
            totalDiskCritical = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total");
            totalDiskCritical.NextValue();

            // GPU Engine может отсутствовать (старый драйвер / виртуалка) — не падаем
            try
            {
                if (PerformanceCounterCategory.Exists("GPU Engine"))
                    gpuCategory = new PerformanceCounterCategory("GPU Engine");
            }
            catch { gpuCategory = null; }

            // 1-й проход: данных ещё нет (интервал 0), просто создаст строки.
            // память при этом уже покажется, она мгновенная
            updateCpu();

            // 2-й проход через полсекунды -> реальные дельты и сортировка разложит
            // живые наверх, невидимых вниз. дальше таймер вернёт секунду и порядок заморозится
            cpuTimer.Interval = 500;
            cpuTimer.Start();
        }

        private void CpuTimer_Tick(object? sender, EventArgs e)
        {
            cpuTimer.Interval = 1000;

            float cpu = 0f, disk = 0f;
            if (totalCpuCounter != null) cpu = totalCpuCounter.NextValue();
            if (totalDiskCritical != null) disk = totalDiskCritical.NextValue();

            int cpuColIndex = processGrid.Columns["CPU"].Index;
            int diskColIndex = processGrid.Columns["Disk"].Index;
            processGrid.Columns[cpuColIndex].HeaderText = $"ЦП: {cpu:0.0}%";
            processGrid.Columns[diskColIndex].HeaderText = $"Диск: {disk:0.0}%";

            // цвет заголовка CPU зависит только от нагрузки CPU
            Color headerColor = SystemColors.ControlText;
            Color headerBg = SystemColors.Control;
            if (cpu >= totalCpuCritical) { headerColor = Color.Red; headerBg = Color.LightYellow; }
            processGrid.Columns[cpuColIndex].HeaderCell.Style.ForeColor = headerColor;
            processGrid.Columns[cpuColIndex].HeaderCell.Style.BackColor = headerBg;
            if (disk >= 80.0f)
            {
                processGrid.Columns[diskColIndex].HeaderCell.Style.ForeColor = Color.Red;
                processGrid.Columns[diskColIndex].HeaderCell.Style.BackColor = Color.LightYellow;
            }
            else
            {
                processGrid.Columns[diskColIndex].HeaderCell.Style.ForeColor = SystemColors.ControlText;
                processGrid.Columns[diskColIndex].HeaderCell.Style.BackColor = SystemColors.Control;
            }

            // общая ОЗУ в заголовке колонки памяти: процент и занято/всего в ГБ.
            // берём из GlobalMemoryStatusEx, а не суммой процессов (общие DLL считаются дважды)
            var ram = GetRamUsage();
            int memColIndex = processGrid.Columns["Memory"].Index;
            if (ram.total > 0)
            {
                double usedGb = ram.used / 1024.0 / 1024.0 / 1024.0;
                double totalGb = ram.total / 1024.0 / 1024.0 / 1024.0;
                processGrid.Columns[memColIndex].HeaderText =
                    $"ОЗУ: {ram.percent}% ({usedGb:0.0}/{totalGb:0.0} ГБ)";

                if (ram.percent >= 85)
                {
                    processGrid.Columns[memColIndex].HeaderCell.Style.ForeColor = Color.Red;
                    processGrid.Columns[memColIndex].HeaderCell.Style.BackColor = Color.LightYellow;
                }
                else
                {
                    processGrid.Columns[memColIndex].HeaderCell.Style.ForeColor = SystemColors.ControlText;
                    processGrid.Columns[memColIndex].HeaderCell.Style.BackColor = SystemColors.Control;
                }
            }

            updateCpu();
        }

        private void button1_Click(object sender, EventArgs e) => updateCpu();

        private void dataGridView1_CellContentClick(object? sender, DataGridViewCellEventArgs e) { }

        private static string SafeGetProcessName(Process process)
        {
            try { return process.ProcessName; }
            catch (System.ComponentModel.Win32Exception) { return "Имя недоступно"; }
            catch (InvalidOperationException) { return "Уже завершён"; }
        }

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

        // байты -> мегабайты. WorkingSet64 это физическая память (ОЗУ) процесса
        private static string FormatMemoryValue(long bytes)
        {
            double mb = bytes / 1024.0 / 1024.0;
            return mb.ToString("0.00") + " МБ";
        }

        private void showProcesses()
        {
            processGrid.Rows.Clear();
            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    int pid = process.Id;
                    string name = SafeGetProcessName(process);
                    processGrid.Rows.Add(null, name, pid, "—", "—", "—", "—");
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                finally { process.Dispose(); }
            }
        }

        private void updateCpu()
        {
            if (processGrid.Columns.Count == 0) return;

            DateTime now = DateTime.UtcNow;
            double intervalMs = previousSampleTime == DateTime.MinValue
                ? 0 : (now - previousSampleTime).TotalMilliseconds;
            // это время замера, чтобы на следующем тике знать интервал
            var privateWs = ReadPrivateWorkingSets();
            // GPU читаем один раз на тик для всех процессов сразу
            var (gpuByPid, gpuTotal) = ReadGpuUsage();

            // общий процент GPU в заголовке колонки, как у ЦП / Диска / ОЗУ
            int gpuColIndex = processGrid.Columns["GPU"].Index;
            if (gpuCategory != null)
            {
                processGrid.Columns[gpuColIndex].HeaderText = $"GPU: {gpuTotal:0.0}%";
                if (gpuTotal >= 80)
                {
                    processGrid.Columns[gpuColIndex].HeaderCell.Style.ForeColor = Color.Red;
                    processGrid.Columns[gpuColIndex].HeaderCell.Style.BackColor = Color.LightYellow;
                }
                else
                {
                    processGrid.Columns[gpuColIndex].HeaderCell.Style.ForeColor = SystemColors.ControlText;
                    processGrid.Columns[gpuColIndex].HeaderCell.Style.BackColor = SystemColors.Control;
                }
            }

            var currentPids = new Dictionary<int, ProcessData>();

            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    int pid = process.Id;
                    string name = SafeGetProcessName(process);

                    bool sameAsBefore = !previousProcessNames.TryGetValue(pid, out string? oldName) ||
                                        string.Equals(oldName, name, StringComparison.OrdinalIgnoreCase);

                    // ParentPid и Path не меняются пока жив PID -> берём из кэша,
                    // Win32 API дёргаем только для новых (или переиспользованных) процессов
                    int parentPid;
                    string path;
                    bool cpuAccessDenied = false;
                    if (sameAsBefore && lastProcesses.TryGetValue(pid, out ProcessData? prevData))
                    {
                        parentPid = prevData.ParentPid;
                        path = prevData.Path;
                        cpuAccessDenied = prevData.CpuAccessDenied;
                    }
                    else
                    {
                        (parentPid, path) = GetProcessParentAndPath(pid);
                    }

                    double percent = 0.0, mbPerSecond = 0.0;
                    bool hasCpuLoad = false, hasDiskLoad = false;
                    string cpuValue = "—", diskValue = "0";
                    TimeSpan cpuTime = TimeSpan.Zero;
                    ulong currentDiskBytes = 0;
                    long memoryBytes = 0;

                    // пропускаем защищённые процессы с прошлым отказом без генерации Win32Exception
                    if (!cpuAccessDenied)
                    {
                        try
                        {
                            cpuTime = process.TotalProcessorTime;
                            if (intervalMs > 0 && sameAsBefore &&
                                previousCpu.TryGetValue(pid, out TimeSpan oldCpu))
                            {
                                long deltaTicks = (cpuTime - oldCpu).Ticks;
                                if (deltaTicks > 0)
                                {
                                    hasCpuLoad = true;
                                    percent = (cpuTime - oldCpu).TotalMilliseconds
                                              / intervalMs / Environment.ProcessorCount * 100.0;
                                    percent = Math.Max(0, percent);
                                }
                                cpuValue = FormatCpuValue(percent, hasCpuLoad);
                            }
                        }
                        catch (System.ComponentModel.Win32Exception)
                        {
                            cpuAccessDenied = true;
                        }
                        catch { }
                    }

                    // диск: лёгкий хендл 0x1000 вместо process.Handle (тот просит полные права и кидает исключение)
                    IntPtr ioHandle = OpenProcess(0x1000, false, pid);
                    if (ioHandle != IntPtr.Zero)
                    {
                        try
                        {
                            if (GetProcessIoCounters(ioHandle, out IoCounters io))
                            {
                                currentDiskBytes = io.ReadTransferCount + io.WriteTransferCount;
                                if (intervalMs > 0 && sameAsBefore &&
                                    previousDiskBytes.TryGetValue(pid, out ulong oldDisk))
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
                        }
                        finally { CloseHandle(ioHandle); }
                    }

                    // память: мгновенное значение, дельта не нужна
                    try
                    {
                        memoryBytes = privateWs.TryGetValue(pid, out var pw) ? pw : 0;
                    }
                    catch { }

                    // GPU: сумма по движкам этого pid. обрезаем до 100 как диспетчер
                    double gpuPercent = 0;
                    string gpuValue = "0";
                    if (gpuByPid.TryGetValue(pid, out double g))
                    {
                        gpuPercent = Math.Min(100, g);
                        gpuValue = gpuPercent.ToString("0.0") + "%";
                    }

                    // ничего не прочитали (cpu прочерк, диск 0 без единиц, gpu ноль) -> невидимый
                    bool measurable =
                        !string.Equals(cpuValue, "—", StringComparison.Ordinal) ||
                        !string.Equals(diskValue, "0", StringComparison.Ordinal) ||
                        gpuPercent > 0;

                    currentPids[pid] = new ProcessData
                    {
                        Name = name,
                        Path = path,
                        ParentPid = parentPid,
                        CpuPercent = percent,
                        DiskMbPerSec = mbPerSecond,
                        CpuText = cpuValue,
                        DiskText = diskValue,
                        IsActive = hasCpuLoad || hasDiskLoad || gpuPercent > 0,
                        Measurable = measurable,
                        MemoryBytes = memoryBytes,
                        MemoryText = memoryBytes > 0 ? FormatMemoryValue(memoryBytes) : "—",
                        CpuAccessDenied = cpuAccessDenied,
                        GpuPercent = gpuPercent,
                        GpuText = gpuValue
                    };

                    previousProcessNames[pid] = name;
                    if (cpuTime > TimeSpan.Zero) previousCpu[pid] = cpuTime; else previousCpu.Remove(pid);
                    if (currentDiskBytes > 0) previousDiskBytes[pid] = currentDiskBytes; else previousDiskBytes.Remove(pid);
                }
                finally { process.Dispose(); }
            }

            var deadPids = new List<int>();
            foreach (int oldPid in previousProcessNames.Keys)
                if (!currentPids.ContainsKey(oldPid)) deadPids.Add(oldPid);
            foreach (int oldPid in deadPids)
            {
                previousProcessNames.Remove(oldPid);
                previousCpu.Remove(oldPid);
                previousDiskBytes.Remove(oldPid);
                collapsedPids.Remove(oldPid);
            }

            lastProcesses = currentPids;

            // 1-й и 2-й проход сортируем, с 3-го порядок заморожен
            warmupPasses++;
            bool doSort = warmupPasses <= 2;
            RefreshRows(doSort);

            previousSampleTime = now;
        }

        // компаратор pid-ов под текущий выбранный столбец и направление
        private Comparison<int> BuildComparison()
        {
            string? col = _sortColumn;
            bool asc = _sortAscending;

            return (a, b) =>
            {
                int r;
                if (col == null)
                {
                    // сортировка по умолчанию: CPU+Disk+GPU, потом видимость, потом имя
                    double sa = Math.Round(lastProcesses[a].CpuPercent, 1)
                              + Math.Round(lastProcesses[a].DiskMbPerSec, 2) * 10
                              + Math.Round(lastProcesses[a].GpuPercent, 1);
                    double sb = Math.Round(lastProcesses[b].CpuPercent, 1)
                              + Math.Round(lastProcesses[b].DiskMbPerSec, 2) * 10
                              + Math.Round(lastProcesses[b].GpuPercent, 1);
                    r = sb.CompareTo(sa);
                    if (r == 0) r = lastProcesses[b].Measurable.CompareTo(lastProcesses[a].Measurable);
                    if (r == 0) r = string.Compare(lastProcesses[a].Name, lastProcesses[b].Name, StringComparison.OrdinalIgnoreCase);
                }
                else if (col == "ProcessName")
                {
                    r = string.Compare(lastProcesses[a].Name, lastProcesses[b].Name, StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    double ka = col switch
                    {
                        "CPU" => lastProcesses[a].CpuPercent,
                        "Disk" => lastProcesses[a].DiskMbPerSec,
                        "Memory" => lastProcesses[a].MemoryBytes,
                        "GPU" => lastProcesses[a].GpuPercent,
                        "Id" => a,
                        _ => 0
                    };
                    double kb = col switch
                    {
                        "CPU" => lastProcesses[b].CpuPercent,
                        "Disk" => lastProcesses[b].DiskMbPerSec,
                        "Memory" => lastProcesses[b].MemoryBytes,
                        "GPU" => lastProcesses[b].GpuPercent,
                        "Id" => b,
                        _ => 0
                    };
                    r = ka.CompareTo(kb);
                }

                if (r == 0) return a.CompareTo(b); // стабильный tie-break по PID
                if (col == null) return r;
                return asc ? r : -r;
            };
        }

        // стрелка направления в заголовке выбранного столбца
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
                    if (!children.TryGetValue(parent, out List<int>? list))
                    { list = new List<int>(); children[parent] = list; }
                    list.Add(pid);
                }
                else roots.Add(pid);
            }

            // защита от циклов PID за один общий проход (1 = в пути, 2 = проверен)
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
                            // цикл: разрываем связь в одной точке, делая current корнем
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

            var desired = new List<GridRowData>(lastProcesses.Count);
            var visDepthCache = new Dictionary<int, (bool visible, int depth)>(lastProcesses.Count);

            if (forceRebuild)
            {
                // сортируем сиблинги и корни по ВЫБРАННОМУ столбцу (или по умолчанию)
                List<int> SortSiblings(List<int> pids)
                {
                    var list = pids.ToList();
                    list.Sort(BuildComparison());
                    return list;
                }

                void AddNode(int pid, int depth)
                {
                    // проверяем видимость и глубину, чтобы не рисовать невидимые узлы
                    var data = lastProcesses[pid];
                    bool hasChildren = children.TryGetValue(pid, out List<int>? kids) && kids.Count > 0;
                    bool expanded = hasChildren && !collapsedPids.Contains(pid);
                    string indent = new string(' ', depth * 4);
                    string arrow = hasChildren ? (expanded ? "▼ " : "► ") : "   ";
                    desired.Add(MakeRow(pid, data, indent + arrow + data.Name, hasChildren));
                    if (expanded && kids != null)
                        foreach (int child in SortSiblings(kids)) AddNode(child, depth + 0);
                }

                foreach (int root in SortSiblings(roots.Distinct().ToList())) AddNode(root, 10);
                displayOrder = desired.Select(d => d.Pid).ToList();
            }
            else
            {
                // порядок заморожен: убираем мёртвых, новых вставляем под родителя
                displayOrder.RemoveAll(p => !lastProcesses.ContainsKey(p));
                var orderSet = new HashSet<int>(displayOrder);
                var newPids = lastProcesses.Keys
                    .Where(p => !orderSet.Contains(p))
                    .OrderBy(p => GetVisibilityAndDepth(p, visDepthCache).depth)
                    .ToList();
                foreach (int np in newPids)
                {
                    int parent = lastProcesses[np].ParentPid;
                    int idx = displayOrder.IndexOf(parent);
                    if (idx >= 0) displayOrder.Insert(idx + 1, np); else displayOrder.Add(np);
                }

                foreach (int pid in displayOrder)
                {
                    if (!lastProcesses.ContainsKey(pid)) continue;
                    var (visible, depth) = GetVisibilityAndDepth(pid, visDepthCache);
                    if (!visible) continue;
                    var data = lastProcesses[pid];
                    bool hasChildren = children.TryGetValue(pid, out List<int>? kids) && kids.Count > 0;
                    bool expanded = hasChildren && !collapsedPids.Contains(pid);
                    string indent = new string(' ', depth * 4);
                    string arrow = hasChildren ? (expanded ? "▼ " : "► ") : "   ";
                    desired.Add(MakeRow(pid, data, indent + arrow + data.Name, hasChildren));
                }
            }

            // сравниваем строки по int Pid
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

            // состав И порядок совпадают -> обновляем на месте без пересборки
            if (sameOrder)
            {
                foreach (var spec in desired) ApplyRow(existingRows[spec.Pid], spec);
                return;
            }

            // сменилось -> пересборка в заморозке = один готовый кадр, без видимого прыжка
            int firstDisplayedRow = processGrid.FirstDisplayedScrollingRowIndex;
            SendMessage(processGrid.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                processGrid.Rows.Clear();
                foreach (var spec in desired)
                {
                    int idx = processGrid.Rows.Add(spec.Icon, spec.Name, spec.Pid, spec.CpuText, spec.DiskText, spec.MemoryText, spec.GpuText);
                    ApplyRow(processGrid.Rows[idx], spec);
                }
                if (firstDisplayedRow >= 0 && processGrid.Rows.Count > 0)
                {
                    int targetIndex = Math.Min(firstDisplayedRow, processGrid.Rows.Count - 1);
                    if (processGrid.Rows[targetIndex].Visible)
                        processGrid.FirstDisplayedScrollingRowIndex = targetIndex;
                }
            }
            finally
            {
                SendMessage(processGrid.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                processGrid.Invalidate();
            }
        }

        private GridRowData MakeRow(int pid, ProcessData data, string displayName, bool hasChildren)
        {
            return new GridRowData
            {
                Name = displayName,
                Pid = pid,
                CpuText = data.CpuText,
                DiskText = data.DiskText,
                MemoryText = data.MemoryText,
                GpuText = data.GpuText,
                Highlight = string.Equals(data.Name, processNoteName, StringComparison.OrdinalIgnoreCase)
                            && data.CpuPercent >= processCritical,
                Bold = data.CpuPercent >= 5.0 || data.DiskMbPerSec >= 1.0,
                Icon = GetIconForPath(data.Path),
                Metrics = new RowMetrics
                {
                    CpuPercent = data.CpuPercent,
                    DiskMbPerSecond = data.DiskMbPerSec,
                    IsActive = data.IsActive,
                    HasChildren = hasChildren,
                    Pid = pid
                }
            };
        }

        private void ApplyRow(DataGridViewRow row, GridRowData spec)
        {
            // записываем только то что реально изменилось, чтобы не перерисовывать все строки зря
            if (!ReferenceEquals(row.Cells["Icon"].Value, spec.Icon))
                row.Cells["Icon"].Value = spec.Icon;
            if (!string.Equals(row.Cells["ProcessName"].Value as string, spec.Name, StringComparison.Ordinal))
                row.Cells["ProcessName"].Value = spec.Name;
            if (!string.Equals(row.Cells["CPU"].Value as string, spec.CpuText, StringComparison.Ordinal))
                row.Cells["CPU"].Value = spec.CpuText;
            if (!string.Equals(row.Cells["Disk"].Value as string, spec.DiskText, StringComparison.Ordinal))
                row.Cells["Disk"].Value = spec.DiskText;
            if (!string.Equals(row.Cells["Memory"].Value as string, spec.MemoryText, StringComparison.Ordinal))
                row.Cells["Memory"].Value = spec.MemoryText;
            if (!string.Equals(row.Cells["GPU"].Value as string, spec.GpuText, StringComparison.Ordinal))
                row.Cells["GPU"].Value = spec.GpuText;

            Color back = spec.Highlight ? Color.Red : GetHeatColor(spec.Metrics.CpuPercent);
            Color fore = spec.Highlight ? Color.White : SystemColors.ControlText;
            Color selBack = back == Color.Empty ? SystemColors.Window : back;
            Font? targetFont = spec.Bold ? boldFont : null;

            if (row.DefaultCellStyle.BackColor != back)
                row.DefaultCellStyle.BackColor = back;
            if (row.DefaultCellStyle.ForeColor != fore)
                row.DefaultCellStyle.ForeColor = fore;
            if (row.DefaultCellStyle.SelectionBackColor != selBack)
                row.DefaultCellStyle.SelectionBackColor = selBack;
            if (row.DefaultCellStyle.SelectionForeColor != fore)
                row.DefaultCellStyle.SelectionForeColor = fore;
            if (!ReferenceEquals(row.DefaultCellStyle.Font, targetFont))
                row.DefaultCellStyle.Font = targetFont;

            row.Tag = spec.Metrics;
        }

        // клик по заголовку = сортировка по ВЫБРАННОМУ столбцу, повторный клик = реверс
        private void ProcessGrid_ColumnHeaderMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex != -1) return;
            var col = processGrid.Columns[e.ColumnIndex];
            if (col.SortMode != DataGridViewColumnSortMode.Programmatic) return;

            if (_sortColumn == col.Name)
            {
                _sortAscending = !_sortAscending;
            }
            else
            {
                _sortColumn = col.Name;
                _sortAscending = col.Name == "ProcessName"; // имя: А→Я, числа: больше→меньше
            }

            UpdateSortGlyphs();
            RefreshRows(true);
        }

        // это событие вызывается при закрытии формы, когда таймер ещё работает. нужно остановить таймер и освободить ресурсы
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            cpuTimer.Stop();
            cpuTimer.Dispose();
            totalCpuCounter?.Dispose();
            totalDiskCritical?.Dispose();
            boldFont?.Dispose();
            foreach (Image? icon in iconCache.Values) icon?.Dispose();
            foreach (var c in gpuCounters.Values) c.Dispose();
            gpuCounters.Clear();
            base.OnFormClosed(e);
        }

        private void processGrid_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
        {
            // левый по имени ветки = свернуть/развернуть, порядок НЕ трогаем (false)
            if (e.Button == MouseButtons.Left &&
                e.RowIndex >= 0 && e.RowIndex < processGrid.Rows.Count &&
                e.ColumnIndex >= 0 &&
                e.ColumnIndex == processGrid.Columns["ProcessName"].Index)
            {
                var clickedRow = processGrid.Rows[e.RowIndex];
                if (!clickedRow.IsNewRow &&
                    clickedRow.Tag is RowMetrics clickedMetrics &&
                    clickedMetrics.HasChildren)
                {
                    if (!collapsedPids.Add(clickedMetrics.Pid))
                        collapsedPids.Remove(clickedMetrics.Pid);
                    RefreshRows(false);
                    return;
                }
            }

            if (e.Button != MouseButtons.Right) return;
            if (e.RowIndex < 0 || e.RowIndex >= processGrid.Rows.Count) return;
            var row = processGrid.Rows[e.RowIndex];
            if (row.IsNewRow) return;
            if (!int.TryParse(Convert.ToString(row.Cells["Id"].Value), out int pid)) return;

            _selectedPid = pid;
            _selectedProcessName = Convert.ToString(row.Cells["ProcessName"].Value) ?? "";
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
                MessageBox.Show("Процесс уже завершён.", "Processarium",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        // сначала путь из кэша lastProcesses, и только если пусто — proc.MainModule (чаще падает с отказом)
        private string ResolveSelectedProcessPath()
        {
            if (lastProcesses.TryGetValue(_selectedPid, out ProcessData? cached) &&
                !string.IsNullOrEmpty(cached.Path))
            {
                return cached.Path;
            }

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
                    MessageBox.Show("Не удалось определить путь к файлу.\n" +
                        "Процесс может быть системным, 64-битным (при сборке x86) или доступ запрещён.",
                        "Processarium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                Process.Start("explorer.exe", $"/select,\"{path}\"");
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 5)
            {
                MessageBox.Show("Доступ запрещён. Попробуйте запустить Processarium от имени администратора.",
                    "Ошибка доступа", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException)
            {
                MessageBox.Show("Процесс уже завершён.", "Processarium",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void miKillProcess_Click(object sender, EventArgs e)
        {
            var result = MessageBox.Show(
                $"Вы уверены, что хотите завершить процесс \"{_selectedProcessName}\" (PID {_selectedPid})?\n\n" +
                "Это может привести к потере несохранённых данных.",
                "Подтверждение завершения", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes) return;
            try
            {
                using var proc = Process.GetProcessById(_selectedPid);
                proc.Kill();
                MessageBox.Show($"Процесс \"{_selectedProcessName}\" успешно завершён.",
                    "Processarium", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 5)
            {
                MessageBox.Show("Недостаточно прав для завершения процесса.\n" +
                    "Запустите Processarium от имени администратора.",
                    "Ошибка доступа", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException)
            {
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // 2 = SHOP_FILEPATH, свойства файла по пути
        private void miProperties_Click(object sender, EventArgs e)
        {
            try
            {
                string path = ResolveSelectedProcessPath();
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    MessageBox.Show("Не удалось определить путь к файлу.",
                        "Processarium", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SHObjectProperties(this.Handle, 2, path, null);
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 5)
            {
                MessageBox.Show("Доступ запрещён.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (InvalidOperationException)
            {
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void button1_Click_1(object sender, EventArgs e)
        {
            if(_processOverForm == null || _processOverForm.IsDisposed)
            {
                _processOverForm = new ProcessOver();
                _processOverForm.FormClosed += (s, args) => { _processOverForm = null; };
                _processOverForm.Show();
            }
            else
            {
                if(_processOverForm.WindowState == FormWindowState.Maximized)
                {
                    _processOverForm.WindowState = FormWindowState.Normal;
                    _processOverForm.Activate();
                    _processOverForm.BringToFront();
                }
            }
        }
    }
}