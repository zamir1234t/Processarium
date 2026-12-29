using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace Processarium
{
    public sealed class Network : IDisposable
    {
        private TraceEventSession? _session;
        private readonly ConcurrentQueue<NetworkSample> _samples = new();
        private DateTime _lastRead = DateTime.MinValue;

        public bool IsRunning => _session != null;

        public struct NetworkSample
        {
            public DateTime Timestamp;
            public int Pid;
            public long BytesSent;
            public long BytesReceived;
        }

        public sealed class Endpoint
        {
            public string Proto = "";
            public string RemoteIp = "";
            public int RemotePort;
            public string LocalIp = "";
            public int LocalPort;
            public long Sent;
            public long Recv;
            public DateTime LastSeen;
        }

        private readonly ConcurrentDictionary<int, ConcurrentDictionary<string, Endpoint>> _endpoints = new();

        public Network()
        {
            try
            {
                _session = new TraceEventSession("ProcessariumNetworkSession");
                _session.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);

                void Add(int pid, long sent, long recv, DateTime ts, string proto, string rip, int rport, string lip, int lport)
                {
                    _samples.Enqueue(new NetworkSample { Timestamp = ts, Pid = pid, BytesSent = sent, BytesReceived = recv });
                    if (rip == "" || rip == "0.0.0.0") return;
                    var per = _endpoints.GetOrAdd(pid, _ => new ConcurrentDictionary<string, Endpoint>());
                    string key = proto + "|" + rip + ":" + rport;
                    var ep = per.GetOrAdd(key, _ => new Endpoint { Proto = proto, RemoteIp = rip, RemotePort = rport, LocalIp = lip, LocalPort = lport });
                    ep.Sent += sent;
                    ep.Recv += recv;
                    ep.LastSeen = ts;
                }

                _session.Source.Kernel.TcpIpSend += d => Add(d.ProcessID, d.size, 0, d.TimeStamp, "TCP", d.daddr.ToString(), d.dport, d.saddr.ToString(), d.sport);
                _session.Source.Kernel.TcpIpRecv += d => Add(d.ProcessID, 0, d.size, d.TimeStamp, "TCP", d.daddr.ToString(), d.dport, d.saddr.ToString(), d.sport);
                _session.Source.Kernel.TcpIpSendIPV6 += d => Add(d.ProcessID, d.size, 0, d.TimeStamp, "TCP", d.daddr.ToString(), d.dport, d.saddr.ToString(), d.sport);
                _session.Source.Kernel.TcpIpRecvIPV6 += d => Add(d.ProcessID, 0, d.size, d.TimeStamp, "TCP", d.daddr.ToString(), d.dport, d.saddr.ToString(), d.sport);
                _session.Source.Kernel.UdpIpSend += d => Add(d.ProcessID, d.size, 0, d.TimeStamp, "UDP", d.daddr.ToString(), d.dport, d.saddr.ToString(), d.sport);
                _session.Source.Kernel.UdpIpRecv += d => Add(d.ProcessID, 0, d.size, d.TimeStamp, "UDP", d.daddr.ToString(), d.dport, d.saddr.ToString(), d.sport);
                _session.Source.Kernel.UdpIpSendIPV6 += d => Add(d.ProcessID, d.size, 0, d.TimeStamp, "UDP", d.daddr.ToString(), d.dport, d.saddr.ToString(), d.sport);
                _session.Source.Kernel.UdpIpRecvIPV6 += d => Add(d.ProcessID, 0, d.size, d.TimeStamp, "UDP", d.daddr.ToString(), d.dport, d.saddr.ToString(), d.sport);

                Task.Run(() => { try { _session.Source.Process(); } catch { } });
            }
            catch { _session = null; }
        }

        public List<NetworkSample> ReadSamples()
        {
            var list = new List<NetworkSample>();
            while (_samples.TryDequeue(out var s)) list.Add(s);
            return list;
        }

        public (Dictionary<int, double> byPid, double totalMbPerSec) ReadRates()
        {
            var now = DateTime.UtcNow;
            double sec = _lastRead == DateTime.MinValue ? 0 : (now - _lastRead).TotalSeconds;
            _lastRead = now;

            var sum = new Dictionary<int, long>();
            long total = 0;
            while (_samples.TryDequeue(out var s))
            {
                sum.TryGetValue(s.Pid, out long old);
                sum[s.Pid] = old + s.BytesSent + s.BytesReceived;
                total += s.BytesSent + s.BytesReceived;
            }

            var result = new Dictionary<int, double>();
            if (sec <= 0) return (result, 0);
            foreach (var kv in sum) result[kv.Key] = kv.Value / 1024.0 / 1024.0 / sec;
            return (result, total / 1024.0 / 1024.0 / sec);
        }

        // всё, что реально передавало данные за последние windowSeconds (UDP/QUIC, IPv6, короткие соединения)
        public Dictionary<int, List<Endpoint>> SnapshotEndpoints(int windowSeconds = 30)
        {
            var now = DateTime.UtcNow;
            var result = new Dictionary<int, List<Endpoint>>();
            foreach (var kv in _endpoints)
            {
                var list = new List<Endpoint>();
                foreach (var ep in kv.Value.Values)
                    if ((now - ep.LastSeen).TotalSeconds <= windowSeconds) list.Add(ep);
                if (list.Count > 0) result[kv.Key] = list;
                else _endpoints.TryRemove(kv.Key, out _);
            }
            return result;
        }

        public void Dispose()
        {
            try { _session?.Stop(); } catch { }
            try { _session?.Dispose(); } catch { }
            _session = null;
        }
    }
}