using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Processarium
{
    public class NetworkScanner : Form
    {
        private readonly DataGridView _grid = new DataGridView { Dock = DockStyle.Fill };
        private readonly System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        private readonly CheckBox _chkExternal = new CheckBox { Text = "Только внешние", Checked = false, AutoSize = true, Dock = DockStyle.Right, Padding = new Padding(0, 8, 8, 0) };
        private readonly CheckBox _chkAllApps = new CheckBox { Text = "Все приложения", Checked = true, AutoSize = true, Dock = DockStyle.Right, Padding = new Padding(0, 8, 8, 0) };
        private readonly ComboBox _cmbProcess = new ComboBox { Dock = DockStyle.Right, Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _txtSearch = new TextBox { Dock = DockStyle.Right, Width = 180, PlaceholderText = "поиск (ip/хост/страна/путь)...", Margin = new Padding(0, 6, 8, 0) };
        private readonly Func<IReadOnlyDictionary<int, double>> _rates;
        private readonly Func<IReadOnlyDictionary<int, List<Network.Endpoint>>>? _endpoints;
        private readonly int? _focusPid;
        private bool _initialFocusApplied;
        private bool _closed;

        // контекстное меню копирования по ячейке
        private readonly ContextMenuStrip _cellMenu = new ContextMenuStrip();

        private readonly Dictionary<string, string> _dnsCache = new Dictionary<string, string>();
        private readonly Dictionary<string, GeoInfo> _geoCache = new Dictionary<string, GeoInfo>();
        private readonly HashSet<string> _dnsPending = new HashSet<string>();
        private readonly HashSet<string> _geoQueued = new HashSet<string>();
        private readonly ConcurrentQueue<string> _geoQueue = new ConcurrentQueue<string>();
        private readonly HashSet<string> _prevKeys = new HashSet<string>();
        private readonly Dictionary<int, string> _pathCache = new Dictionary<int, string>();
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        //private const int WM_SETREDRAW = 0x000B;

        private sealed class GeoInfo { public string Country = "", City = "", Isp = "", LatLon = ""; }
        private sealed class ProcItem { public int Pid; public string Label = ""; public override string ToString() => Label; }

        private sealed class Conn
        {
            public string Proto = "";
            public int Pid;
            public string Local = "", Remote = "", RemoteIp = "", RemoteHost = "", State = "";
            public long Sent; public long Recv;
            public string Key => $"{Proto}|{Pid}|{Local}|{Remote}";
        }

        public NetworkScanner(Func<IReadOnlyDictionary<int, double>> ratesProvider, int? focusPid = null, string focusName = "", Func<IReadOnlyDictionary<int, List<Network.Endpoint>>>? endpointsProvider = null)
        {
            _rates = ratesProvider;
            _endpoints = endpointsProvider;
            _focusPid = focusPid;
            Text = focusPid.HasValue ? $"Сетевой сканер — {focusName} (PID {focusPid})" : "Сетевой сканер — куда что уходит";
            Size = new Size(1400, 720);
            MinimumSize = new Size(900, 460);
            StartPosition = FormStartPosition.CenterScreen;

            _grid.ReadOnly = true;
            _grid.AllowUserToAddRows = false;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _grid.ScrollBars = ScrollBars.Both;
            _grid.BackgroundColor = Color.White;
            _grid.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _grid.ColumnHeadersHeight = 30;
            _grid.AllowUserToOrderColumns = false;

            AddCol("New", "New", 42);
            AddCol("Process", "Процесс", 130);
            AddCol("Path", "Путь", 200);
            AddCol("Pid", "PID", 56);
            AddCol("Proto", "Протокол", 58);
            AddCol("Local", "Локальный адрес", 150);
            AddCol("Remote", "Удалённый адрес", 160);
            AddCol("State", "Состояние", 92);
            AddCol("Sent", "↑ МБ", 70);
            AddCol("Recv", "↓ МБ", 70);
            AddCol("Host", "Имя сервера / сайт", 190);
            AddCol("Country", "Страна", 88);
            AddCol("City", "Город", 95);
            AddCol("Isp", "Провайдер", 140);
            AddCol("LatLon", "Координаты", 100);
            AddCol("Rate", "МБ/с", 62);
            AddCol("Site", "Сайт (https)", 190);
            _grid.CellDoubleClick += Grid_CellDoubleClick;
            _grid.ColumnHeaderMouseClick += (s, e) => SortByColumn(e.ColumnIndex);
            _grid.CellMouseDown += Grid_CellMouseDown;   // ПКМ — меню копирования
            _grid.KeyDown += Grid_KeyDown;               // Ctrl+C — копировать текущую ячейку

            var top = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = Color.White };
            var lbl = new Label
            {
                Dock = DockStyle.Fill,
                Text = "ETW = реально передавало (↑/↓ МБ). ПКМ по ячейке — копировать / подробный отчёт. Ctrl+C — текущая ячейка.",
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0)
            };
            top.Controls.Add(lbl);
            top.Controls.Add(_chkExternal);
            top.Controls.Add(_chkAllApps);
            top.Controls.Add(_cmbProcess);
            top.Controls.Add(_txtSearch);
            _chkExternal.CheckedChanged += (s, e) => ApplyView();
            _chkAllApps.CheckedChanged += (s, e) => ApplyView();
            _cmbProcess.SelectedIndexChanged += (s, e) => ApplyView();
            _txtSearch.TextChanged += (s, e) => ApplyView();

            Controls.Add(_grid);
            Controls.Add(top);

            _timer.Tick += (s, e) => RefreshTable();
            FormClosed += (s, e) => { _closed = true; _timer.Stop(); _timer.Dispose(); _cellMenu.Dispose(); };
            Load += (s, e) => { _timer.Start(); RefreshTable(); StartGeoPump(); };
        }

        private void AddCol(string name, string header, int width)
        {
            _grid.Columns.Add(name, header);
            _grid.Columns[name].Width = width;
            _grid.Columns[name].SortMode = DataGridViewColumnSortMode.Programmatic;
            if (name == "Sent" || name == "Recv" || name == "Rate" || name == "Pid")
                _grid.Columns[name].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        // копирование по ячейке

        private void Grid_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
            if (e.ColumnIndex < 0 || e.ColumnIndex >= _grid.Columns.Count) return;

            _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            BuildCellMenu(e.RowIndex, e.ColumnIndex);
            _cellMenu.Show(Cursor.Position);
        }

        private void BuildCellMenu(int rowIndex, int colIndex)
        {
            _cellMenu.Items.Clear();
            var row = _grid.Rows[rowIndex];

            // 1) первым — именно та ячейка, по которой кликнули
            string clickedVal = Convert.ToString(row.Cells[colIndex].Value) ?? "";
            string clickedHeader = _grid.Columns[colIndex].HeaderText;
            var miClicked = new ToolStripMenuItem($"Копировать {clickedHeader}: {Short(clickedVal)}");
            miClicked.Enabled = clickedVal != "";
            miClicked.Click += (s, e) => CopyText(clickedVal);
            _cellMenu.Items.Add(miClicked);
            _cellMenu.Items.Add(new ToolStripSeparator());

            // 2) каждое остальное поле строки — отдельным пунктом
            foreach (DataGridViewColumn col in _grid.Columns)
            {
                if (col.Index == colIndex) continue;
                string v = Convert.ToString(row.Cells[col.Index].Value) ?? "";
                if (v == "" || v == "0" || v == "—") continue;
                var mi = new ToolStripMenuItem($"{col.HeaderText}: {Short(v)}");
                string toCopy = v;
                mi.Click += (s, e) => CopyText(toCopy);
                _cellMenu.Items.Add(mi);
            }

            // 3) вся строка целиком
            _cellMenu.Items.Add(new ToolStripSeparator());
            var miRow = new ToolStripMenuItem("Копировать всю строку");
            miRow.Click += (s, e) =>
            {
                var parts = new List<string>();
                foreach (DataGridViewColumn col in _grid.Columns)
                {
                    string v = Convert.ToString(row.Cells[col.Index].Value) ?? "";
                    if (v != "") parts.Add($"{col.HeaderText}: {v}");
                }
                CopyText(string.Join(" | ", parts));
            };
            _cellMenu.Items.Add(miRow);

            // 4) подробный отчёт о процессе
            _cellMenu.Items.Add(new ToolStripSeparator());
            int reportPid = int.TryParse(Convert.ToString(row.Cells["Pid"].Value), out int rp) ? rp : -1;
            string reportProc = Convert.ToString(row.Cells["Process"].Value) ?? "?";
            var miReport = new ToolStripMenuItem($"Подробный отчёт о процессе ({reportProc})");
            miReport.Enabled = reportPid >= 0;
            miReport.Click += (s, e) => ShowDetailedReport(reportPid, reportProc);
            _cellMenu.Items.Add(miReport);
        }

        private static string Short(string s) => s.Length <= 42 ? s : s.Substring(0, 39) + "...";

        private static void CopyText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try { Clipboard.SetText(text); } catch { }
        }

        private void Grid_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.C && _grid.CurrentCell != null)
            {
                CopyText(Convert.ToString(_grid.CurrentCell.Value) ?? "");
                e.Handled = true;
            }
        }

        // подробный отчёт

        private static string Mb(long bytes) => (bytes / 1024.0 / 1024.0).ToString("0.00");

        private void ShowDetailedReport(int pid, string procName)
        {
            var conns = ReadConnections();
            var rates = _rates();

            // ETW: байты + короткие соединения этого процесса
            var epBytes = new Dictionary<string, (long sent, long recv)>();
            if (_endpoints != null)
            {
                foreach (var kv in _endpoints())
                {
                    if (kv.Key != pid) continue;
                    foreach (var ep in kv.Value)
                    {
                        string remote = $"{ep.RemoteIp}:{ep.RemotePort}";
                        epBytes[$"{kv.Key}|{ep.Proto}|{remote}"] = (ep.Sent, ep.Recv);
                        if (!conns.Any(c => c.Pid == pid && c.Proto == ep.Proto && c.Remote == remote))
                            conns.Add(new Conn { Proto = ep.Proto, Pid = pid, State = "ETW", Local = ep.LocalIp != "" ? $"{ep.LocalIp}:{ep.LocalPort}" : "", Remote = remote, RemoteIp = ep.RemoteIp });
                    }
                }
            }

            var mine = conns.Where(c => c.Pid == pid).ToList();
            foreach (var c in mine)
            {
                if (epBytes.TryGetValue($"{c.Pid}|{c.Proto}|{c.Remote}", out var b)) { c.Sent = b.sent; c.Recv = b.recv; }
                EnsureLookups(c.RemoteIp);
            }

            long totalSent = mine.Sum(c => c.Sent);
            long totalRecv = mine.Sum(c => c.Recv);
            int active = mine.Count(c => c.State == "Established" || c.State == "ETW");
            double rate = rates.TryGetValue(pid, out double r) ? r : 0;
            string path = GetPath(pid);

            // группировка: куда ушло (по адресатам) и по странам
            var byDest = new Dictionary<string, (long sent, long recv, int count, string country, string isp)>();
            var byCountry = new Dictionary<string, long>();
            foreach (var c in mine)
            {
                if (c.RemoteIp == "" || IsLocalIp(c.RemoteIp)) continue;
                string host; lock (_dnsCache) _dnsCache.TryGetValue(c.RemoteIp, out host!);
                host ??= "";
                string dest = host != "" ? host : c.RemoteIp;
                string country = "", isp = "";
                lock (_geoCache) if (_geoCache.TryGetValue(c.RemoteIp, out var g)) { country = g.Country; isp = g.Isp; }

                byDest.TryGetValue(dest, out var d);
                byDest[dest] = (d.sent + c.Sent, d.recv + c.Recv, d.count + 1,
                    country != "" ? country : (d.country ?? ""), isp != "" ? isp : (d.isp ?? ""));

                if (country != "")
                {
                    byCountry.TryGetValue(country, out long cb);
                    byCountry[country] = cb + c.Sent + c.Recv;
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("ОТЧЕТ СЕТЕВОЙ АКТИВНОСТИ ");
            sb.AppendLine($"Дата отчёта:      {DateTime.Now:dd.MM.yyyy HH:mm:ss}");
            sb.AppendLine($"Процесс:          {procName} (PID {pid})");
            sb.AppendLine($"Путь:             {(path != "" ? path : "недоступен (системный/защищённый)")}");
            sb.AppendLine($"Скорость сейчас:  {rate:0.00} МБ/с (суммарно по процессу)");
            sb.AppendLine();
            sb.AppendLine($"Всего отправлено: {Mb(totalSent)} МБ  ({totalSent:N0} байт)");
            sb.AppendLine($"Всего получено:   {Mb(totalRecv)} МБ  ({totalRecv:N0} байт)");
            sb.AppendLine($"Всего обмена:     {Mb(totalSent + totalRecv)} МБ");
            sb.AppendLine($"Соединений:       {mine.Count} (активных/недавних: {active})");
            sb.AppendLine();
            sb.AppendLine("Примечание: байты ↑/↓ — по данным ETW (окно ~30 с). 0 = счётчика нет");
            sb.AppendLine("(соединение видно только в таблице сокетов, трафик ещё не шёл).");
            sb.AppendLine();

            sb.AppendLine("КУДА УШЛО (по адресатам, по объёму)");
            if (byDest.Count == 0) sb.AppendLine("Внешних адресатов нет.");
            foreach (var kv in byDest.OrderByDescending(k => k.Value.sent + k.Value.recv))
            {
                var d = kv.Value;
                sb.AppendLine($"● {kv.Key}");
                sb.AppendLine($"    ↑ {Mb(d.sent)} МБ   ↓ {Mb(d.recv)} МБ   соединений: {d.count}");
                if (d.country != "" || d.isp != "")
                    sb.AppendLine($"    {d.country}{(d.isp != "" ? " | " + d.isp : "")}");
            }
            sb.AppendLine();

            sb.AppendLine(" ПО СТРАНАМ (весь обмен)");
            if (byCountry.Count == 0) sb.AppendLine("Данных о странах пока нет (гео ещё грузится или всё локально).");
            foreach (var kv in byCountry.OrderByDescending(k => k.Value))
                sb.AppendLine($"{kv.Key,-25} {Mb(kv.Value)} МБ");
            sb.AppendLine();

            sb.AppendLine(" ВСЕ СОЕДИНЕНИЯ ПРОЦЕССА ");
            if (mine.Count == 0) sb.AppendLine("Соединений нет.");
            foreach (var c in mine.OrderBy(c => c.Proto).ThenBy(c => c.Remote))
            {
                string host; lock (_dnsCache) _dnsCache.TryGetValue(c.RemoteIp, out host!);
                host ??= "";
                string country = "", city = "", isp = "";
                lock (_geoCache) if (_geoCache.TryGetValue(c.RemoteIp, out var g)) { country = g.Country; city = g.City; isp = g.Isp; }

                sb.AppendLine($"[{c.Proto}] {c.Local}  →  {(c.Remote != "" ? c.Remote : "—")}");
                sb.AppendLine($"    Состояние: {c.State}   ↑ {Mb(c.Sent)} МБ   ↓ {Mb(c.Recv)} МБ");
                if (host != "") sb.AppendLine($"    Хост: {host}");
                if (country != "" || city != "" || isp != "")
                    sb.AppendLine($"    Гео: {country}{(city != "" ? ", " + city : "")}{(isp != "" ? " | " + isp : "")}");
                sb.AppendLine();
            }

            new ReportWindow($"Отчёт — {procName} (PID {pid})", sb.ToString()).Show(this);
        }

        // окно отчёта (в этом же файле)
        private sealed class ReportWindow : Form
        {
            public ReportWindow(string title, string text)
            {
                Text = title;
                Size = new Size(920, 660);
                MinimumSize = new Size(600, 400);
                StartPosition = FormStartPosition.CenterParent;

                var box = new TextBox
                {
                    Multiline = true,
                    ReadOnly = true,
                    Dock = DockStyle.Fill,
                    ScrollBars = ScrollBars.Both,
                    WordWrap = false,
                    Font = new Font("Consolas", 9.5F),
                    BackColor = Color.White,
                    Text = text
                };
                box.Select(0, 0);

                var bottom = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    Height = 46,
                    FlowDirection = FlowDirection.LeftToRight,
                    Padding = new Padding(8, 8, 8, 4),
                    BackColor = Color.WhiteSmoke
                };
                var btnCopy = new Button { Text = "Копировать всё", Width = 140, Height = 30 };
                var btnSave = new Button { Text = "Сохранить .txt", Width = 140, Height = 30 };
                var btnClose = new Button { Text = "Закрыть", Width = 100, Height = 30 };
                btnCopy.Click += (s, e) => { try { Clipboard.SetText(text); } catch { } };
                btnSave.Click += (s, e) =>
                {
                    using var dlg = new SaveFileDialog
                    {
                        Filter = "Текстовый файл|*.txt",
                        FileName = $"net_report_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
                    };
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        try { File.WriteAllText(dlg.FileName, text, Encoding.UTF8); }
                        catch (Exception ex) { MessageBox.Show(ex.Message, "Сохранение", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                    }
                };
                btnClose.Click += (s, e) => Close();
                bottom.Controls.Add(btnCopy);
                bottom.Controls.Add(btnSave);
                bottom.Controls.Add(btnClose);

                Controls.Add(box);
                Controls.Add(bottom);
            }
        }

        // сортировка 

        private string? _sortCol;
        private bool _sortAsc = true;
        private void SortByColumn(int colIndex)
        {
            string col = _grid.Columns[colIndex].Name;
            if (_sortCol == col) _sortAsc = !_sortAsc; else { _sortCol = col; _sortAsc = true; }
            foreach (DataGridViewColumn c in _grid.Columns)
                c.HeaderCell.SortGlyphDirection = c.Name == _sortCol ? (_sortAsc ? SortOrder.Ascending : SortOrder.Descending) : SortOrder.None;
            ApplyView();
        }

        private void StartGeoPump()
        {
            Task.Run(async () =>
            {
                while (!_closed && !IsDisposed)
                {
                    if (_geoQueue.TryDequeue(out string? ip))
                    {
                        try
                        {
                            string json = await Http.GetStringAsync($"http://ip-api.com/json/{ip}?fields=status,country,city,isp,lat,lon");
                            using var doc = JsonDocument.Parse(json);
                            var r = doc.RootElement;
                            if (r.GetProperty("status").GetString() == "success")
                            {
                                var g = new GeoInfo
                                {
                                    Country = r.GetProperty("country").GetString() ?? "",
                                    City = r.GetProperty("city").GetString() ?? "",
                                    Isp = r.GetProperty("isp").GetString() ?? "",
                                    LatLon = $"{r.GetProperty("lat").GetDouble():0.##}, {r.GetProperty("lon").GetDouble():0.##}"
                                };
                                lock (_geoCache) _geoCache[ip] = g;
                            }
                            else lock (_geoCache) _geoCache[ip] = new GeoInfo();
                        }
                        catch { lock (_geoCache) _geoCache[ip] = new GeoInfo(); }
                        await Task.Delay(1500);
                    }
                    else await Task.Delay(300);
                }
            });
        }

        private static bool IsLocalIp(string ip)
        {
            if (ip == "" || ip == "0.0.0.0" || ip == "127.0.0.1" || ip == "::1") return true;
            if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("169.254.")) return true;
            if (ip.StartsWith("172."))
            {
                int dot = ip.IndexOf('.', 4);
                if (dot > 4 && int.TryParse(ip.Substring(4, dot - 4), out int second) && second >= 16 && second <= 31)
                    return true;
            }
            return false;
        }

        private void EnsureLookups(string ip)
        {
            if (IsLocalIp(ip)) return;
            lock (_dnsCache)
            {
                if (!_dnsCache.ContainsKey(ip) && _dnsPending.Add(ip))
                {
                    Task.Run(async () =>
                    {
                        string host = "";
                        try { var e = await Dns.GetHostEntryAsync(ip); host = e.HostName; } catch { }
                        lock (_dnsCache) { _dnsCache[ip] = host; _dnsPending.Remove(ip); }
                    });
                }
            }
            lock (_geoCache)
            {
                if (!_geoCache.ContainsKey(ip) && _geoQueued.Add(ip))
                    _geoQueue.Enqueue(ip);
            }
        }

        private string GetPath(int pid)
        {
            if (_pathCache.TryGetValue(pid, out var cached)) return cached;
            string path = "";
            try { using var p = Process.GetProcessById(pid); path = p.MainModule?.FileName ?? ""; } catch { }
            _pathCache[pid] = path;
            return path;
        }

        // данные строк (единый источник для обновления и сортировки)
        private List<(string key, Conn c, string proc, string path, string host, string country, string city, string isp, string latlon, string rate, string site, bool isNew)> BuildRows()
        {
            var conns = ReadConnections();
            var rates = _rates();

            var epBytes = new Dictionary<string, (long sent, long recv)>();
            if (_endpoints != null)
            {
                foreach (var kv in _endpoints())
                    foreach (var ep in kv.Value)
                    {
                        string remote = $"{ep.RemoteIp}:{ep.RemotePort}";
                        epBytes[$"{kv.Key}|{ep.Proto}|{remote}"] = (ep.Sent, ep.Recv);
                        if (!conns.Any(c => c.Pid == kv.Key && c.Proto == ep.Proto && c.Remote == remote))
                            conns.Add(new Conn { Proto = ep.Proto, Pid = kv.Key, State = "ETW", Local = ep.LocalIp != "" ? $"{ep.LocalIp}:{ep.LocalPort}" : "", Remote = remote, RemoteIp = ep.RemoteIp });
                    }
            }
            foreach (var c in conns)
                if (epBytes.TryGetValue($"{c.Pid}|{c.Proto}|{c.Remote}", out var b)) { c.Sent = b.sent; c.Recv = b.recv; }

            var names = new Dictionary<int, string>();
            foreach (var p in Process.GetProcesses())
            {
                try { names[p.Id] = p.ProcessName; } catch { } finally { p.Dispose(); }
            }
            foreach (var c in conns)
                if (!names.ContainsKey(c.Pid))
                {
                    try { using var p = Process.GetProcessById(c.Pid); names[c.Pid] = p.ProcessName; }
                    catch { names[c.Pid] = "?"; }
                }

            int selPid = (_cmbProcess.SelectedItem as ProcItem)?.Pid ?? -1;
            if (!_initialFocusApplied && _focusPid.HasValue) { selPid = _focusPid.Value; _initialFocusApplied = true; }
            var items = new List<ProcItem> { new ProcItem { Pid = -1, Label = "Все процессы" } };
            // сортировка процессов по имени, затем по PID (стабильный порядок)
            foreach (var kv in names.OrderBy(k => k.Value, StringComparer.OrdinalIgnoreCase).ThenBy(k => k.Key))
                items.Add(new ProcItem { Pid = kv.Key, Label = $"{kv.Value} (PID {kv.Key})" });
            bool sameSet = _cmbProcess.Items.Count == items.Count;
            if (sameSet)
                for (int i = 0; i < items.Count; i++)
                    if (((ProcItem)_cmbProcess.Items[i]!).Pid != items[i].Pid) { sameSet = false; break; }
            if (!sameSet)
            {
                _cmbProcess.Items.Clear();
                foreach (var it in items) _cmbProcess.Items.Add(it);
                int idx = items.FindIndex(i => i.Pid == selPid);
                _cmbProcess.SelectedIndex = idx >= 0 ? idx : 0;
            }
            selPid = (_cmbProcess.SelectedItem as ProcItem)?.Pid ?? -1;

            bool onlyExternal = _chkExternal.Checked;
            bool allApps = _chkAllApps.Checked;
            string search = (_txtSearch.Text ?? "").Trim().ToLowerInvariant();

            var desired = new Dictionary<string, Conn>();
            foreach (var c in conns)
            {
                if (selPid >= 0 && c.Pid != selPid) continue;
                if (onlyExternal && (IsLocalIp(c.RemoteIp) || (c.State != "Established" && c.State != "ETW"))) continue;
                desired[c.Key] = c;
            }

            var curKeys = new HashSet<string>(desired.Keys);
            var newKeys = new HashSet<string>();
            foreach (var k in curKeys) if (!_prevKeys.Contains(k)) newKeys.Add(k);
            _prevKeys.Clear();
            foreach (var k in curKeys) _prevKeys.Add(k);

            var rows = new List<(string key, Conn c, string proc, string path, string host, string country, string city, string isp, string latlon, string rate, string site, bool isNew)>();
            var representedPids = new HashSet<int>();
            foreach (var kv in desired)
            {
                var c = kv.Value;
                representedPids.Add(c.Pid);
                EnsureLookups(c.RemoteIp);
                string host, country = "", city = "", isp = "", latlon = "";
                lock (_dnsCache) _dnsCache.TryGetValue(c.RemoteIp, out host!);
                lock (_geoCache) if (_geoCache.TryGetValue(c.RemoteIp, out var g)) { country = g.Country; city = g.City; isp = g.Isp; latlon = g.LatLon; }
                host ??= "";
                string site = host != "" ? "https://" + host : (c.RemoteIp != "" && !IsLocalIp(c.RemoteIp) ? "https://" + c.RemoteIp : "");
                double rate = rates.TryGetValue(c.Pid, out double r) ? r : 0;
                string rateText = rate > 0 ? rate.ToString("0.00") : "0";
                string proc = names.TryGetValue(c.Pid, out var n) ? n : "?";
                string path = GetPath(c.Pid);
                rows.Add((kv.Key, c, proc, path, host, country, city, isp, latlon, rateText, site, newKeys.Contains(kv.Key)));
            }

            if (allApps)
            {
                foreach (var kv in names)
                {
                    if (representedPids.Contains(kv.Key)) continue;
                    if (selPid >= 0 && kv.Key != selPid) continue;
                    if (onlyExternal) continue;
                    double rate = rates.TryGetValue(kv.Key, out double r) ? r : 0;
                    var c = new Conn { Proto = "—", Pid = kv.Key, State = "нет сети" };
                    rows.Add(($"APP|{kv.Key}", c, kv.Value, GetPath(kv.Key), "", "", "", "", "", rate > 0 ? rate.ToString("0.00") : "0", "", false));
                }
            }

            if (search != "")
                rows = rows.Where(r =>
                    r.proc.ToLowerInvariant().Contains(search) ||
                    r.path.ToLowerInvariant().Contains(search) ||
                    r.c.Remote.ToLowerInvariant().Contains(search) ||
                    r.c.Local.ToLowerInvariant().Contains(search) ||
                    r.host.ToLowerInvariant().Contains(search) ||
                    r.country.ToLowerInvariant().Contains(search) ||
                    r.isp.ToLowerInvariant().Contains(search)).ToList();

            if (_sortCol != null)
            {
                rows.Sort((a, b) =>
                {
                    string av = CellValue(a, _sortCol), bv = CellValue(b, _sortCol);
                    int cmp = _sortCol == "Pid" || _sortCol == "Rate" || _sortCol == "Sent" || _sortCol == "Recv"
                        ? double.TryParse(av, out double da) && double.TryParse(bv, out double db) ? da.CompareTo(db) : string.Compare(av, bv, StringComparison.OrdinalIgnoreCase)
                        : string.Compare(av, bv, StringComparison.OrdinalIgnoreCase);
                    return _sortAsc ? cmp : -cmp;
                });
            }
            return rows;
        }

        // единая точка обновления грида
        private void RefreshTable()
        {
            var rows = BuildRows();
            ApplyRows(rows);
        }
        private void ApplyView()
        {
            var rows = BuildRows();
            ApplyRows(rows);
        }

        // перезаписывается данными из отсортированного списка → грид реально сортируется
        private void ApplyRows(List<(string key, Conn c, string proc, string path, string host, string country, string city, string isp, string latlon, string rate, string site, bool isNew)> rows)
        {
            _grid.SuspendLayout();
            try
            {
                int common = Math.Min(_grid.Rows.Count, rows.Count);

                // 1) обновить существующие строки по индексу (порядок берётся из rows)
                for (int i = 0; i < common; i++)
                {
                    var r = rows[i];
                    var row = _grid.Rows[i];
                    row.Tag = r.key;
                    string sentMb = r.c.Sent > 0 ? (r.c.Sent / 1024.0 / 1024.0).ToString("0.00") : "0";
                    string recvMb = r.c.Recv > 0 ? (r.c.Recv / 1024.0 / 1024.0).ToString("0.00") : "0";
                    SetCell(row, "New", r.isNew ? "✓" : "");
                    SetCell(row, "Process", r.proc);
                    SetCell(row, "Path", r.path);
                    SetCell(row, "Pid", r.c.Pid.ToString());
                    SetCell(row, "Proto", r.c.Proto);
                    SetCell(row, "Local", r.c.Local);
                    SetCell(row, "Remote", r.c.Remote);
                    SetCell(row, "State", r.c.State);
                    SetCell(row, "Sent", sentMb);
                    SetCell(row, "Recv", recvMb);
                    SetCell(row, "Host", r.host);
                    SetCell(row, "Country", r.country);
                    SetCell(row, "City", r.city);
                    SetCell(row, "Isp", r.isp);
                    SetCell(row, "LatLon", r.latlon);
                    SetCell(row, "Rate", r.rate);
                    SetCell(row, "Site", r.site);
                    ApplyRowColor(row, r);
                }

                // 2) добавить новые строки в конец
                for (int i = common; i < rows.Count; i++)
                {
                    var r = rows[i];
                    string sentMb = r.c.Sent > 0 ? (r.c.Sent / 1024.0 / 1024.0).ToString("0.00") : "0";
                    string recvMb = r.c.Recv > 0 ? (r.c.Recv / 1024.0 / 1024.0).ToString("0.00") : "0";
                    int idx = _grid.Rows.Add(r.isNew ? "✓" : "", r.proc, r.path, r.c.Pid, r.c.Proto, r.c.Local, r.c.Remote, r.c.State, sentMb, recvMb, r.host, r.country, r.city, r.isp, r.latlon, r.rate, r.site);
                    var nr = _grid.Rows[idx];
                    nr.Tag = r.key;
                    ApplyRowColor(nr, r);
                }

                // 3) удалить лишние строки с конца
                while (_grid.Rows.Count > rows.Count)
                    _grid.Rows.RemoveAt(_grid.Rows.Count - 1);
            }
            finally
            {
                _grid.ResumeLayout();
            }
        }

        private static void SetCell(DataGridViewRow row, string col, string val)
        {
            if (!string.Equals(row.Cells[col].Value as string, val, StringComparison.Ordinal))
                row.Cells[col].Value = val;
        }

        private static void ApplyRowColor(DataGridViewRow row, (string key, Conn c, string proc, string path, string host, string country, string city, string isp, string latlon, string rate, string site, bool isNew) r)
        {
            Color back = r.c.State switch
            {
                "Established" => Color.FromArgb(232, 245, 233),
                "Listen" => Color.FromArgb(225, 235, 255),
                "ETW" => Color.FromArgb(235, 225, 255),
                "нет сети" => Color.FromArgb(250, 250, 250),
                "SynSent" or "SynRcvd" or "Closing" or "CloseWait" => Color.FromArgb(255, 243, 224),
                "TimeWait" or "FinWait1" or "FinWait2" or "LastAck" => Color.FromArgb(240, 240, 240),
                _ => Color.White
            };
            if (r.isNew) back = Color.FromArgb(220, 255, 220);
            if (row.DefaultCellStyle.BackColor != back) row.DefaultCellStyle.BackColor = back;
        }

        private static string CellValue((string key, Conn c, string proc, string path, string host, string country, string city, string isp, string latlon, string rate, string site, bool isNew) r, string col) => col switch
        {
            "New" => r.isNew ? "1" : "0",
            "Process" => r.proc,
            "Path" => r.path,
            "Pid" => r.c.Pid.ToString(),
            "Proto" => r.c.Proto,
            "Local" => r.c.Local,
            "Remote" => r.c.Remote,
            "State" => r.c.State,
            "Sent" => (r.c.Sent / 1024.0 / 1024.0).ToString("0.00"),
            "Recv" => (r.c.Recv / 1024.0 / 1024.0).ToString("0.00"),
            "Host" => r.host,
            "Country" => r.country,
            "City" => r.city,
            "Isp" => r.isp,
            "LatLon" => r.latlon,
            "Rate" => r.rate,
            "Site" => r.site,
            _ => ""
        };

        private void Grid_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            string site = Convert.ToString(_grid.Rows[e.RowIndex].Cells["Site"].Value) ?? "";
            if (site == "") return;
            try { Process.Start(new ProcessStartInfo(site) { UseShellExecute = true }); } catch { }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCPROW_OWNER_PID { public uint state, localAddr, localPort, remoteAddr, remotePort, owningPid; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_UDPROW_OWNER_PID { public uint localAddr, localPort, owningPid; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCP6ROW_OWNER_PID
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] localAddr;
            public uint localScopeId; public uint localPort;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] remoteAddr;
            public uint remoteScopeId; public uint remotePort;
            public uint state; public uint owningPid;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_UDP6ROW_OWNER_PID
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public byte[] localAddr;
            public uint localScopeId; public uint localPort; public uint owningPid;
        }
        [DllImport("iphlpapi.dll")] private static extern int GetExtendedTcpTable(IntPtr p, ref int len, bool sort, int ver, int cls, int res);
        [DllImport("iphlpapi.dll")] private static extern int GetExtendedUdpTable(IntPtr p, ref int len, bool sort, int ver, int cls, int res);
        private static ushort NtoHs(uint p) => (ushort)(((p & 0xFF) << 8) | ((p >> 8) & 0xFF));
        private static string State(uint s) => s switch { 1 => "Closed", 2 => "Listen", 3 => "SynSent", 4 => "SynRcvd", 5 => "Established", 6 => "FinWait1", 7 => "FinWait2", 8 => "CloseWait", 9 => "Closing", 10 => "LastAck", 11 => "TimeWait", 12 => "DeleteTcb", _ => "?" };

        private static List<Conn> ReadConnections()
        {
            var list = new List<Conn>();
            int len = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref len, true, 2, 5, 0);
            if (len > 0)
            {
                IntPtr buf = Marshal.AllocHGlobal(len);
                try
                {
                    int res = GetExtendedTcpTable(buf, ref len, true, 2, 5, 0);
                    if (res == 122 && len > 0) { Marshal.FreeHGlobal(buf); buf = Marshal.AllocHGlobal(len); res = GetExtendedTcpTable(buf, ref len, true, 2, 5, 0); }
                    if (res == 0)
                    {
                        int n = Marshal.ReadInt32(buf); IntPtr row = IntPtr.Add(buf, 4);
                        for (int i = 0; i < n; i++)
                        {
                            var r = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(row);
                            string rip = new IPAddress(r.remoteAddr).ToString();
                            list.Add(new Conn { Proto = "TCP", Pid = (int)r.owningPid, State = State(r.state), Local = $"{new IPAddress(r.localAddr)}:{NtoHs(r.localPort)}", Remote = $"{rip}:{NtoHs(r.remotePort)}", RemoteIp = rip });
                            row = IntPtr.Add(row, Marshal.SizeOf<MIB_TCPROW_OWNER_PID>());
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }

            len = 0;
            GetExtendedUdpTable(IntPtr.Zero, ref len, true, 2, 1, 0);
            if (len > 0)
            {
                IntPtr buf = Marshal.AllocHGlobal(len);
                try
                {
                    int res = GetExtendedUdpTable(buf, ref len, true, 2, 1, 0);
                    if (res == 122 && len > 0) { Marshal.FreeHGlobal(buf); buf = Marshal.AllocHGlobal(len); res = GetExtendedUdpTable(buf, ref len, true, 2, 1, 0); }
                    if (res == 0)
                    {
                        int n = Marshal.ReadInt32(buf); IntPtr row = IntPtr.Add(buf, 4);
                        for (int i = 0; i < n; i++)
                        {
                            var r = Marshal.PtrToStructure<MIB_UDPROW_OWNER_PID>(row);
                            list.Add(new Conn { Proto = "UDP", Pid = (int)r.owningPid, State = "—", Local = $"{new IPAddress(r.localAddr)}:{NtoHs(r.localPort)}", Remote = "", RemoteIp = "" });
                            row = IntPtr.Add(row, Marshal.SizeOf<MIB_UDPROW_OWNER_PID>());
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }

            len = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref len, true, 23, 5, 0);
            if (len > 0)
            {
                IntPtr buf = Marshal.AllocHGlobal(len);
                try
                {
                    int res = GetExtendedTcpTable(buf, ref len, true, 23, 5, 0);
                    if (res == 122 && len > 0) { Marshal.FreeHGlobal(buf); buf = Marshal.AllocHGlobal(len); res = GetExtendedTcpTable(buf, ref len, true, 23, 5, 0); }
                    if (res == 0)
                    {
                        int n = Marshal.ReadInt32(buf); IntPtr row = IntPtr.Add(buf, 4);
                        for (int i = 0; i < n; i++)
                        {
                            var r = Marshal.PtrToStructure<MIB_TCP6ROW_OWNER_PID>(row);
                            string rip = new IPAddress(r.remoteAddr).ToString();
                            list.Add(new Conn { Proto = "TCP6", Pid = (int)r.owningPid, State = State(r.state), Local = $"{new IPAddress(r.localAddr)}:{NtoHs(r.localPort)}", Remote = $"{rip}:{NtoHs(r.remotePort)}", RemoteIp = rip });
                            row = IntPtr.Add(row, Marshal.SizeOf<MIB_TCP6ROW_OWNER_PID>());
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }

            len = 0;
            GetExtendedUdpTable(IntPtr.Zero, ref len, true, 23, 1, 0);
            if (len > 0)
            {
                IntPtr buf = Marshal.AllocHGlobal(len);
                try
                {
                    int res = GetExtendedUdpTable(buf, ref len, true, 23, 1, 0);
                    if (res == 122 && len > 0) { Marshal.FreeHGlobal(buf); buf = Marshal.AllocHGlobal(len); res = GetExtendedUdpTable(buf, ref len, true, 23, 1, 0); }
                    if (res == 0)
                    {
                        int n = Marshal.ReadInt32(buf); IntPtr row = IntPtr.Add(buf, 4);
                        for (int i = 0; i < n; i++)
                        {
                            var r = Marshal.PtrToStructure<MIB_UDP6ROW_OWNER_PID>(row);
                            list.Add(new Conn { Proto = "UDP6", Pid = (int)r.owningPid, State = "—", Local = $"{new IPAddress(r.localAddr)}:{NtoHs(r.localPort)}", Remote = "", RemoteIp = "" });
                            row = IntPtr.Add(row, Marshal.SizeOf<MIB_UDP6ROW_OWNER_PID>());
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            return list;
        }
    }
}