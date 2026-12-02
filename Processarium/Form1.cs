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

        private const double processCritical = 20.0;
        private const float totalCpuCritical = 80.0f;
        private const string processNoteName = "notepad";

        private int _selectedPid = -1;
        private string _selectedProcessName = "";

        private readonly HashSet<int> collapsedPids = new HashSet<int>();

        private Dictionary<int, ProcessData> lastProcesses =
            new Dictionary<int, ProcessData>();

        // ПОРЯДОК строк сверху вниз. сам не меняется, только вставка новых и удаление мёртвых.
        // пересортировываем его на первых двух проходах (прогрев) и когда юзер кликнул по заголовку
        private List<int> displayOrder = new List<int>();

        // счётчик проходов. 1-й и 2-й сортируют (на 2-м уже есть реальные дельты),
        // с 3-го порядок заморожен -> строки стоят, меняются только цифры
        private int warmupPasses = 0;

        private readonly Dictionary<string, Image?> iconCache =
            new Dictionary<string, Image?>(StringComparer.OrdinalIgnoreCase);

        private Font boldFont = null!;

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

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessIoCounters(
            IntPtr processHandle, out IoCounters counters);

        // право только спрашивать (0x1000) -> хватает для родителя и пути, админка не нужна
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
            // удалось ли вообще что-то прочитать (цифра вместо прочерка/нуля без единиц).
            // именно по этому полю невидимые процессы уезжают вниз списка
            public bool Measurable { get; init; }
        }

        private static int GetParentProcessId(int pid)
        {
            IntPtr handle = OpenProcess(0x1000, false, pid);
            if (handle == IntPtr.Zero) return -1;
            try
            {
                var pbi = new PROCESS_BASIC_INFORMATION();
                int status = NtQueryInformationProcess(
                    handle, 0, ref pbi,
                    Marshal.SizeOf<PROCESS_BASIC_INFORMATION>(), out _);
                if (status != 0) return -1;
                return pbi.InheritedFromUniqueProcessId.ToInt32();
            }
            finally { CloseHandle(handle); }
        }

        private static string GetProcessPath(int pid)
        {
            IntPtr handle = OpenProcess(0x1000, false, pid);
            if (handle == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                return QueryFullProcessImageName(handle, 0, sb, ref size)
                    ? sb.ToString() : "";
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
                using Icon icon = Icon.ExtractAssociatedIcon(path);
                if (icon != null) image = icon.ToBitmap();
            }
            catch { /* у некоторых системных файлов иконку не достать */ }
            iconCache[path] = image;
            return image;
        }

        // фон по нагрузке: чем больше cpu тем теплее. Empty = обычный белый
        private static Color GetHeatColor(double cpu)
        {
            if (cpu < 0.05) return Color.Empty;
            if (cpu < 5) return Color.FromArgb(255, 255, 224);
            if (cpu < 20) return Color.FromArgb(255, 235, 170);
            if (cpu < 50) return Color.FromArgb(255, 210, 120);
            return Color.FromArgb(255, 170, 90);
        }

        // виден ли процесс: все предки развёрнуты. хоть один свёрнут -> скрыт
        private bool IsVisible(int pid)
        {
            if (!lastProcesses.ContainsKey(pid)) return false;
            int cur = lastProcesses[pid].ParentPid;
            int guard = 0;
            while (cur >= 0 && lastProcesses.ContainsKey(cur) && guard++ < 1000)
            {
                if (collapsedPids.Contains(cur)) return false;
                cur = lastProcesses[cur].ParentPid;
            }
            return true;
        }

        private int GetDepth(int pid)
        {
            if (!lastProcesses.ContainsKey(pid)) return 0;
            int d = 0;
            int cur = lastProcesses[pid].ParentPid;
            int guard = 0;
            while (cur >= 0 && lastProcesses.ContainsKey(cur) && guard++ < 1000)
            {
                d++;
                cur = lastProcesses[cur].ParentPid;
            }
            return d;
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

            processGrid.Columns["CPU"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Disk"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["ProcessName"].SortMode = DataGridViewColumnSortMode.Programmatic;
            processGrid.Columns["Id"].SortMode = DataGridViewColumnSortMode.Programmatic;

            processGrid.RowTemplate.Height = 24;
            processGrid.ShowCellToolTips = false;   // выключаем ВСЕ всплывающие подсказки таблицы

            processGrid.DefaultCellStyle.SelectionBackColor = SystemColors.Window;
            processGrid.DefaultCellStyle.SelectionForeColor = SystemColors.WindowText;

            totalCpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            totalCpuCounter.NextValue();
            totalDiskCritical = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total");
            totalDiskCritical.NextValue();

            // 1-й проход: данных ещё нет (интервал 0), просто создаст строки
            updateCpu();

            // 2-й проход через полсекунды -> появятся реальные дельты и сортировка разложит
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

            Color headerColor = SystemColors.ControlText;
            Color headerBg = SystemColors.Control;
            if (cpu >= totalCpuCritical) { headerColor = Color.Red; headerBg = Color.LightYellow; }
            if (disk >= 80.0f) { headerColor = Color.Red; headerBg = Color.LightYellow; }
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

        private void showProcesses()
        {
            processGrid.Rows.Clear();
            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    int pid = process.Id;
                    string name = SafeGetProcessName(process);
                    processGrid.Rows.Add(null, name, pid, "—", "—");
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

            var currentPids = new Dictionary<int, ProcessData>();

            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    int pid = process.Id;
                    string name = SafeGetProcessName(process);
                    int parentPid = GetParentProcessId(pid);
                    string path = GetProcessPath(pid);

                    bool sameAsBefore = !previousProcessNames.TryGetValue(pid, out string? oldName) ||
                                        string.Equals(oldName, name, StringComparison.OrdinalIgnoreCase);

                    double percent = 0.0, mbPerSecond = 0.0;
                    bool hasCpuLoad = false, hasDiskLoad = false;
                    string cpuValue = "—", diskValue = "0";
                    TimeSpan cpuTime = TimeSpan.Zero;
                    ulong currentDiskBytes = 0;

                    try
                    {
                        process.Refresh();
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
                    catch { /* системные не отдают cpu */ }

                    try
                    {
                        IntPtr handle = IntPtr.Zero;
                        try { handle = process.Handle; } catch { }
                        if (handle != IntPtr.Zero && GetProcessIoCounters(handle, out IoCounters io))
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
                    catch { /* нет доступа к io */ }

                    // прочерк в cpu И "0" без единиц в диске = мы ничего не прочитали -> невидимый
                    bool measurable =
                        !string.Equals(cpuValue, "—", StringComparison.Ordinal) ||
                        !string.Equals(diskValue, "0", StringComparison.Ordinal);

                    currentPids[pid] = new ProcessData
                    {
                        Name = name,
                        Path = path,
                        ParentPid = parentPid,
                        CpuPercent = percent,
                        DiskMbPerSec = mbPerSecond,
                        CpuText = cpuValue,
                        DiskText = diskValue,
                        IsActive = hasCpuLoad || hasDiskLoad,
                        Measurable = measurable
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

            // 1-й и 2-й проход сортируем (на 2-м уже реальные дельты -> живые наверх,
            // невидимые вниз). с 3-го порядок заморожен: строки стоят, меняются только цифры
            warmupPasses++;
            bool doSort = warmupPasses <= 2;
            RefreshRows(doSort);

            previousSampleTime = now;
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

            // защита от циклов pid: вернулись в виденный -> делаем корневым
            foreach (int pid in lastProcesses.Keys.ToList())
            {
                var visited = new HashSet<int>();
                int current = pid; bool cycle = false; int guard = 0;
                while (guard++ < 1000)
                {
                    if (!visited.Add(current)) { cycle = true; break; }
                    int parent = lastProcesses[current].ParentPid;
                    if (parent < 0 || parent == current || !lastProcesses.ContainsKey(parent)) break;
                    current = parent;
                }
                if (cycle)
                {
                    roots.Add(pid);
                    int pp = lastProcesses[pid].ParentPid;
                    if (children.TryGetValue(pp, out List<int>? l)) l.Remove(pid);
                }
            }

            var desired = new List<GridRowData>();

            if (forceRebuild)
            {
                // ГЛАВНЫЙ КЛЮЧ - Measurable: невидимые (прочерк/0) всегда ниже измеримых.
                // дальше активность, округлённые цифры (мелкие колебания не двигают), имя, pid
                List<int> SortSiblings(List<int> pids) => pids
                    .OrderByDescending(p => lastProcesses[p].Measurable)
                    .ThenByDescending(p => lastProcesses[p].IsActive)
                    .ThenByDescending(p => Math.Round(lastProcesses[p].CpuPercent, 1))
                    .ThenByDescending(p => Math.Round(lastProcesses[p].DiskMbPerSec, 2))
                    .ThenBy(p => lastProcesses[p].Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(p => p)
                    .ToList();

                void AddNode(int pid, int depth)
                {
                    var data = lastProcesses[pid];
                    bool hasChildren = children.TryGetValue(pid, out List<int>? kids) && kids.Count > 0;
                    bool expanded = hasChildren && !collapsedPids.Contains(pid);
                    string indent = new string(' ', depth * 4);
                    string arrow = hasChildren ? (expanded ? "▼ " : "► ") : "   ";
                    desired.Add(MakeRow(pid, data, indent + arrow + data.Name, hasChildren));
                    if (expanded && kids != null)
                        foreach (int child in SortSiblings(kids)) AddNode(child, depth + 1);
                }

                foreach (int root in SortSiblings(roots.Distinct().ToList())) AddNode(root, 0);
                displayOrder = desired.Select(d => d.Pid).ToList();
            }
            else
            {
                // порядок заморожен: убираем мёртвых, новых вставляем под родителя
                displayOrder.RemoveAll(p => !lastProcesses.ContainsKey(p));
                var newPids = lastProcesses.Keys.Where(p => !displayOrder.Contains(p))
                    .OrderBy(p => GetDepth(p)).ToList();
                foreach (int np in newPids)
                {
                    int parent = lastProcesses[np].ParentPid;
                    int idx = displayOrder.IndexOf(parent);
                    if (idx >= 0) displayOrder.Insert(idx + 1, np); else displayOrder.Add(np);
                }

                foreach (int pid in displayOrder)
                {
                    if (!lastProcesses.ContainsKey(pid)) continue;
                    if (!IsVisible(pid)) continue;
                    var data = lastProcesses[pid];
                    int depth = GetDepth(pid);
                    bool hasChildren = children.TryGetValue(pid, out List<int>? kids) && kids.Count > 0;
                    bool expanded = hasChildren && !collapsedPids.Contains(pid);
                    string indent = new string(' ', depth * 4);
                    string arrow = hasChildren ? (expanded ? "▼ " : "► ") : "   ";
                    desired.Add(MakeRow(pid, data, indent + arrow + data.Name, hasChildren));
                }
            }

            var existingRows = new Dictionary<string, DataGridViewRow>();
            var currentKeys = new List<string>();
            bool structureMatches = true;
            foreach (DataGridViewRow row in processGrid.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Tag is RowMetrics m)
                {
                    string key = "P:" + m.Pid;
                    currentKeys.Add(key);
                    if (!existingRows.TryAdd(key, row)) structureMatches = false;
                }
                else structureMatches = false;
            }
            if (currentKeys.Count != desired.Count) structureMatches = false;
            if (structureMatches)
                foreach (var spec in desired)
                    if (!existingRows.ContainsKey(spec.Key)) { structureMatches = false; break; }

            bool sameOrder = structureMatches;
            if (sameOrder)
                for (int i = 0; i < desired.Count; i++)
                    if (currentKeys[i] != desired[i].Key) { sameOrder = false; break; }

            // состав и порядок те же -> только цифры на месте, строки не трогаем (это и есть покой)
            if (sameOrder || (structureMatches && !forceRebuild))
            {
                foreach (var spec in desired) ApplyRow(existingRows[spec.Key], spec);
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
                    int idx = processGrid.Rows.Add(spec.Icon, spec.Name, spec.Pid, spec.CpuText, spec.DiskText);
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
                Key = "P:" + pid,
                Name = displayName,
                Pid = pid,
                CpuText = data.CpuText,
                DiskText = data.DiskText,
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
            row.Cells["Icon"].Value = spec.Icon;
            row.Cells["ProcessName"].Value = spec.Name;
            row.Cells["CPU"].Value = spec.CpuText;
            row.Cells["Disk"].Value = spec.DiskText;

            Color back = spec.Highlight ? Color.Red : GetHeatColor(spec.Metrics.CpuPercent);
            Color fore = spec.Highlight ? Color.White : SystemColors.ControlText;

            row.DefaultCellStyle.BackColor = back;
            row.DefaultCellStyle.ForeColor = fore;
            row.DefaultCellStyle.SelectionBackColor = back == Color.Empty ? SystemColors.Window : back;
            row.DefaultCellStyle.SelectionForeColor = fore;
            row.DefaultCellStyle.Font = spec.Bold ? boldFont : null;
            row.Tag = spec.Metrics;
        }

        // клик по заголовку = ручной пересортировки (невидимые снова уедут вниз)
        private void ProcessGrid_ColumnHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex == -1) RefreshRows(true);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            cpuTimer.Stop();
            cpuTimer.Dispose();
            totalCpuCounter?.Dispose();
            totalDiskCritical?.Dispose();
            boldFont?.Dispose();
            foreach (Image? icon in iconCache.Values) icon?.Dispose();
            base.OnFormClosed(e);
        }

        private void processGrid_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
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

        private void miOpenLocation_Click(object sender, EventArgs e)
        {
            try
            {
                using var proc = Process.GetProcessById(_selectedPid);
                string path = proc.MainModule?.FileName ?? "";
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
                MessageBox.Show("Доступ запрещён",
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
                MessageBox.Show("Процесс уже завершён.", "Processarium",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void miProperties_Click(object sender, EventArgs e)
        {
            try
            {
                using var proc = Process.GetProcessById(_selectedPid);
                string path = proc.MainModule?.FileName ?? "";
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
                MessageBox.Show("Процесс уже завершён.", "Processarium",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}