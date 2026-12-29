using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Processarium
{
    public static class SystemSnapshot
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct UNICODE_STRING { public ushort Length; public ushort MaximumLength; public IntPtr Buffer; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_PROCESS_INFORMATION
        {
            public uint NextEntryOffset; public uint NumberOfThreads; public long WorkingSetPrivateSize;
            public uint HardFaultCount; public uint NumberOfThreadsHighWatermark; public ulong CycleTime;
            public long CreateTime; public long UserTime; public long KernelTime; public UNICODE_STRING ImageName;
            public int BasePriority; public IntPtr UniqueProcessId; public IntPtr InheritedFromUniqueProcessId;
            public uint HandleCount; public uint SessionId; public IntPtr UniqueProcessKey;
            public IntPtr PeakVirtualSize; public IntPtr VirtualSize; public uint PageFaultCount;
            public IntPtr PeakWorkingSetSize; public IntPtr WorkingSetSize;
            public IntPtr QuotaPeakPagedPoolUsage; public IntPtr QuotaPagedPoolUsage;
            public IntPtr QuotaPeakNonPagedPoolUsage; public IntPtr QuotaNonPagedPoolUsage;
            public IntPtr PagefileUsage; public IntPtr PeakPagefileUsage; public IntPtr PrivatePageCount;
            public long ReadOperationCount; public long WriteOperationCount; public long OtherOperationCount;
            public long ReadTransferCount; public long WriteTransferCount; public long OtherTransferCount;
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int c, IntPtr b, uint l, out uint r);

        public static Dictionary<int, (long cpuTicks, string name, ulong diskBytes)> Read()
        {
            var result = new Dictionary<int, (long, string, ulong)>();
            uint size = 1024 * 1024; IntPtr buf = IntPtr.Zero; int status;
            while (true)
            {
                buf = Marshal.AllocHGlobal((int)size);
                status = NtQuerySystemInformation(5, buf, size, out _);
                if (status == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(buf); buf = IntPtr.Zero; size *= 2; continue; }
                break;
            }
            if (status != 0) { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); return result; }
            IntPtr cur = buf;
            while (true)
            {
                var s = Marshal.PtrToStructure<SYSTEM_PROCESS_INFORMATION>(cur);
                string name = s.ImageName.Buffer != IntPtr.Zero
                    ? Marshal.PtrToStringUni(s.ImageName.Buffer, s.ImageName.Length / 2) ?? "" : "";
                ulong disk = unchecked((ulong)s.ReadTransferCount + (ulong)s.WriteTransferCount);
                result[s.UniqueProcessId.ToInt32()] = (s.UserTime + s.KernelTime, name, disk);
                if (s.NextEntryOffset == 0) break;
                cur = IntPtr.Add(cur, (int)s.NextEntryOffset);
            }
            Marshal.FreeHGlobal(buf);
            return result;
        }
    }
}