using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace Processarium
{
    public sealed class Network : IDisposable
    {
        private sealed class ByteCounter
        {
            public long Bytes;
        }

        private TraceEventSession? _session;
        private readonly ConcurrentQueue<NetworkSample> _samples = new();
        private readonly ConcurrentDictionary<int, ByteCounter> _bytesByPid = new();
        private long _totalBytes;
        private DateTime _lastRead = DateTime.MinValue;
        private bool _disposed;

        public bool IsRunning => _session != null && !_disposed;

        public struct NetworkSample
        {
            public DateTime Timestamp;
            public int Pid;
            public long BytesSent;
            public long BytesReceived;
        }

        private static bool IsAdministrator()
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public Network()
        {
            // Без прав администратора kernel ETW-сессия не запустится — не тратим ресурсы на исключение
            if (!IsAdministrator()) return;

            try
            {
                _session = new TraceEventSession("ProcessariumNetworkSession");
                _session.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);

                // Оптимизация: суммируем байты напрямую по PID через Interlocked вместо создания
                // и постановки в очередь отдельной структуры NetworkSample на каждый сетевой пакет.
                void Add(int pid, long size)
                {
                    if (size <= 0) return;
                    var counter = _bytesByPid.GetOrAdd(pid, static _ => new ByteCounter());
                    Interlocked.Add(ref counter.Bytes, size);
                    Interlocked.Add(ref _totalBytes, size);
                }

                _session.Source.Kernel.TcpIpSend += d => Add(d.ProcessID, d.size);
                _session.Source.Kernel.TcpIpRecv += d => Add(d.ProcessID, d.size);
                _session.Source.Kernel.TcpIpSendIPV6 += d => Add(d.ProcessID, d.size);
                _session.Source.Kernel.TcpIpRecvIPV6 += d => Add(d.ProcessID, d.size);
                _session.Source.Kernel.UdpIpSend += d => Add(d.ProcessID, d.size);
                _session.Source.Kernel.UdpIpRecv += d => Add(d.ProcessID, d.size);
                _session.Source.Kernel.UdpIpSendIPV6 += d => Add(d.ProcessID, d.size);
                _session.Source.Kernel.UdpIpRecvIPV6 += d => Add(d.ProcessID, d.size);

                var session = _session;
                Task.Run(() => { try { session.Source.Process(); } catch { } });
            }
            catch
            {
                try { _session?.Dispose(); } catch { }
                _session = null;
            }
        }

        public List<NetworkSample> ReadSamples()
        {
            var list = new List<NetworkSample>();
            while (_samples.TryDequeue(out var s)) list.Add(s);
            return list;
        }

        // готовые скорости: МБ/с по pid и суммарно, за интервал с прошлого вызова
        public (Dictionary<int, double> byPid, double totalMbPerSec) ReadRates()
        {
            var now = DateTime.UtcNow;
            double sec = _lastRead == DateTime.MinValue ? 0 : (now - _lastRead).TotalSeconds;
            _lastRead = now;

            long total = Interlocked.Exchange(ref _totalBytes, 0);
            var result = new Dictionary<int, double>();

            if (sec <= 0)
            {
                foreach (var kv in _bytesByPid)
                    Interlocked.Exchange(ref kv.Value.Bytes, 0);
                return (result, 0);
            }

            List<int>? inactivePids = null;
            foreach (var kv in _bytesByPid)
            {
                long bytes = Interlocked.Exchange(ref kv.Value.Bytes, 0);
                if (bytes > 0)
                    result[kv.Key] = bytes / 1024.0 / 1024.0 / sec;
                else
                    (inactivePids ??= new List<int>()).Add(kv.Key);
            }

            // Очищаем неактивные PID, чтобы словарь не разрастался
            if (inactivePids != null)
            {
                foreach (int pid in inactivePids)
                {
                    if (_bytesByPid.TryGetValue(pid, out var counter) &&
                        Interlocked.Read(ref counter.Bytes) == 0)
                    {
                        _bytesByPid.TryRemove(pid, out _);
                    }
                }
            }

            return (result, total / 1024.0 / 1024.0 / sec);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _session?.Stop(); } catch { }
            try { _session?.Dispose(); } catch { }
            _session = null;
        }
    }
}