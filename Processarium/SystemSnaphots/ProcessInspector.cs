using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace Processarium
{
    public static class ProcessInspector
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCPROW_OWNER_PID
        {
            public uint state; public uint localAddr; public uint localPort;
            public uint remoteAddr; public uint remotePort; public uint owningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_UDPROW_OWNER_PID
        {
            public uint localAddr; public uint localPort; public uint owningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount; public ulong WriteOperationCount; public ulong OtherOperationCount;
            public ulong ReadTransferCount; public ulong WriteTransferCount; public ulong OtherTransferCount;
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern int GetExtendedTcpTable(IntPtr pTcpTable, ref int dwOutBufLen, bool sort, int ipVersion, int TableClass, int reserved);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern int GetExtendedUdpTable(IntPtr pUdpTable, ref int dwOutBufLen, bool sort, int ipVersion, int TableClass, int reserved);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr h);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessIoCounters(IntPtr h, out IO_COUNTERS counters);

        private static ushort NtoHs(uint port) => (ushort)(((port & 0xFF) << 8) | ((port >> 8) & 0xFF));

        private static string TcpState(uint s) => s switch
        {
            1 => "Closed",
            2 => "Listen",
            3 => "SynSent",
            4 => "SynRcvd",
            5 => "Established",
            6 => "FinWait1",
            7 => "FinWait2",
            8 => "CloseWait",
            9 => "Closing",
            10 => "LastAck",
            11 => "TimeWait",
            12 => "DeleteTcb",
            _ => "?"
        };

        private static List<string> Tcp(int pid)
        {
            var list = new List<string>();
            int len = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref len, true, 2, 5, 0);
            IntPtr buf = Marshal.AllocHGlobal(len);
            try
            {
                if (GetExtendedTcpTable(buf, ref len, true, 2, 5, 0) != 0) return list;
                int n = Marshal.ReadInt32(buf);
                IntPtr row = IntPtr.Add(buf, 4);
                for (int i = 0; i < n; i++)
                {
                    var r = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(row);
                    if (r.owningPid == (uint)pid)
                        list.Add($"{new IPAddress(r.localAddr)}:{NtoHs(r.localPort)} -> {new IPAddress(r.remoteAddr)}:{NtoHs(r.remotePort)}  ({TcpState(r.state)})");
                    row = IntPtr.Add(row, Marshal.SizeOf<MIB_TCPROW_OWNER_PID>());
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            return list;
        }

        private static List<string> Udp(int pid)
        {
            var list = new List<string>();
            int len = 0;
            GetExtendedUdpTable(IntPtr.Zero, ref len, true, 2, 1, 0);
            IntPtr buf = Marshal.AllocHGlobal(len);
            try
            {
                if (GetExtendedUdpTable(buf, ref len, true, 2, 1, 0) != 0) return list;
                int n = Marshal.ReadInt32(buf);
                IntPtr row = IntPtr.Add(buf, 4);
                for (int i = 0; i < n; i++)
                {
                    var r = Marshal.PtrToStructure<MIB_UDPROW_OWNER_PID>(row);
                    if (r.owningPid == (uint)pid)
                        list.Add($"{new IPAddress(r.localAddr)}:{NtoHs(r.localPort)}");
                    row = IntPtr.Add(row, Marshal.SizeOf<MIB_UDPROW_OWNER_PID>());
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            return list;
        }

        public static string Describe(int pid)
        {
            var sb = new StringBuilder();
            try
            {
                using var p = Process.GetProcessById(pid);
                string path = "";
                try { path = p.MainModule?.FileName ?? ""; } catch { }

                sb.AppendLine($"{p.ProcessName}   (PID {pid})");
                if (path != "") sb.AppendLine("Путь: " + path);
                if (path != "")
                {
                    try
                    {
                        var fvi = FileVersionInfo.GetVersionInfo(path);
                        if (!string.IsNullOrEmpty(fvi.FileDescription)) sb.AppendLine("Описание: " + fvi.FileDescription);
                        if (!string.IsNullOrEmpty(fvi.CompanyName)) sb.AppendLine("Компания: " + fvi.CompanyName);
                    }
                    catch { }
                }
                try
                {
                    var st = p.StartTime;
                    sb.AppendLine($"Запущен: {st:HH:mm:ss}  (работает {(DateTime.Now - st):hh\\:mm\\:ss})");
                }
                catch { }
                try { sb.AppendLine($"Потоков: {p.Threads.Count}   Дескрипторов: {p.HandleCount}"); } catch { }
                try { sb.AppendLine($"CPU всего: {p.TotalProcessorTime:hh\\:mm\\:ss}   Память: {p.WorkingSet64 / 1024 / 1024} МБ"); } catch { }

                IntPtr h = OpenProcess(0x1000, false, pid);
                if (h != IntPtr.Zero)
                {
                    try
                    {
                        if (GetProcessIoCounters(h, out IO_COUNTERS io))
                            sb.AppendLine($"Диск с старта: чтение {io.ReadTransferCount / 1024 / 1024} МБ / запись {io.WriteTransferCount / 1024 / 1024} МБ");
                    }
                    finally { CloseHandle(h); }
                }

                var tcp = Tcp(pid);
                var udp = Udp(pid);
                if (tcp.Count > 0 || udp.Count > 0)
                {
                    sb.AppendLine("Сеть:");
                    foreach (var t in tcp) sb.AppendLine("  TCP " + t);
                    foreach (var u in udp) sb.AppendLine("  UDP " + u);
                }
                else sb.AppendLine("Сеть: нет активных соединений");
            }
            catch (Exception ex)
            {
                sb.AppendLine("(процесс недоступен: " + ex.Message + ")");
            }
            return sb.ToString();
        }
    }
}