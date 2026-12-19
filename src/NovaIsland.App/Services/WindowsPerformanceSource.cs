using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using NovaIsland.Core.Performance;

namespace NovaIsland.App.Services;

/// <summary>
/// Real Windows data only. CPU and memory come from kernel32, the adapter list from DXGI, and GPU / disk / network
/// activity from the PDH performance counters (the same counters Task Manager reads). Anything the machine does not
/// provide stays null and shows as N/A. Open and Close bracket the time the Performance page is visible, so nothing
/// is held or polled otherwise.
/// </summary>
public sealed class WindowsPerformanceSource : IPerformanceSource
{
    private readonly object _gate = new();
    private IntPtr _query;
    private IntPtr _gpuEngine, _gpuDedicated, _gpuShared, _diskRead, _diskWrite, _netDown, _netUp;
    private IReadOnlyList<GpuSample> _adapters = [];
    private string? _processor;
    private long _idle, _kernel, _user;
    private bool _haveTimes;
    private TimeSpan _processCpu;
    private DateTime _processSampled;

    public void Open()
    {
        lock (_gate)
        {
            CloseCore();
            _processor ??= ReadProcessorName();
            _adapters = Dxgi.Enumerate();
            _haveTimes = Native.GetSystemTimes(out _idle, out _kernel, out _user);
            using (var me = Process.GetCurrentProcess())
            {
                _processCpu = me.TotalProcessorTime;
            }

            _processSampled = DateTime.UtcNow;
            if (Native.PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0)
            {
                _query = IntPtr.Zero;
                return;
            }

            _gpuEngine = Add(@"\GPU Engine(*)\Utilization Percentage");
            _gpuDedicated = Add(@"\GPU Adapter Memory(*)\Dedicated Usage");
            _gpuShared = Add(@"\GPU Adapter Memory(*)\Shared Usage");
            _diskRead = Add(@"\PhysicalDisk(_Total)\Disk Read Bytes/sec");
            _diskWrite = Add(@"\PhysicalDisk(_Total)\Disk Write Bytes/sec");
            _netDown = Add(@"\Network Interface(*)\Bytes Received/sec");
            _netUp = Add(@"\Network Interface(*)\Bytes Sent/sec");
            Native.PdhCollectQueryData(_query);
        }
    }

    public PerformanceSnapshot Sample()
    {
        lock (_gate)
        {
            var now = DateTime.UtcNow;
            double? cpu = null;
            if (Native.GetSystemTimes(out var idle, out var kernel, out var user))
            {
                if (_haveTimes)
                {
                    cpu = PerformanceMath.CpuFromTimes(_idle, _kernel, _user, idle, kernel, user);
                }

                (_idle, _kernel, _user, _haveTimes) = (idle, kernel, user, true);
            }

            double? appCpu = null;
            long? appMemory = null;
            using (var me = Process.GetCurrentProcess())
            {
                var total = me.TotalProcessorTime;
                appCpu = PerformanceMath.ProcessCpu(_processCpu, total, (now - _processSampled).TotalSeconds, Environment.ProcessorCount);
                (_processCpu, _processSampled) = (total, now);
                appMemory = me.WorkingSet64;
            }

            MemorySample? memory = null;
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (Native.GlobalMemoryStatusEx(ref status))
            {
                memory = new MemorySample((long)status.TotalPhys, (long)status.AvailPhys);
            }

            IReadOnlyDictionary<string, double> utilisation = new Dictionary<string, double>();
            IReadOnlyDictionary<string, long> dedicated = new Dictionary<string, long>();
            IReadOnlyDictionary<string, long> shared = new Dictionary<string, long>();
            double? diskRead = null, diskWrite = null, netDown = null, netUp = null;
            if (_query != IntPtr.Zero && Native.PdhCollectQueryData(_query) == 0)
            {
                var engines = Read(_gpuEngine);
                if (engines is not null)
                {
                    utilisation = PerformanceMath.GpuUtilisationByLuid(engines);
                }

                if (Read(_gpuDedicated) is { } d)
                {
                    dedicated = PerformanceMath.SumByAdapter(d);
                }

                if (Read(_gpuShared) is { } s)
                {
                    shared = PerformanceMath.SumByAdapter(s);
                }

                diskRead = Sum(_diskRead);
                diskWrite = Sum(_diskWrite);
                netDown = Sum(_netDown);
                netUp = Sum(_netUp);
            }

            var gpus = _adapters.Select(a => a with
            {
                // Utilisation only when the counter exists for this adapter; no counter means N/A, not zero.
                Utilization = utilisation.TryGetValue(a.Luid, out var u) ? u : (double?)null,
                DedicatedUsedBytes = dedicated.TryGetValue(a.Luid, out var du) ? du : (long?)null,
                SharedUsedBytes = shared.TryGetValue(a.Luid, out var su) ? su : (long?)null,
            }).ToList();

            return new PerformanceSnapshot
            {
                CpuTotal = cpu,
                CpuApp = appCpu,
                ProcessorName = _processor,
                LogicalProcessors = Environment.ProcessorCount,
                Memory = memory,
                AppMemoryBytes = appMemory,
                Gpus = gpus,
                DiskReadBytesPerSecond = diskRead,
                DiskWriteBytesPerSecond = diskWrite,
                NetworkDownBytesPerSecond = netDown,
                NetworkUpBytesPerSecond = netUp,
            };
        }
    }

    public void Close()
    {
        lock (_gate)
        {
            CloseCore();
        }
    }

    private void CloseCore()
    {
        if (_query != IntPtr.Zero)
        {
            Native.PdhCloseQuery(_query);
        }

        _query = _gpuEngine = _gpuDedicated = _gpuShared = _diskRead = _diskWrite = _netDown = _netUp = IntPtr.Zero;
        _haveTimes = false;
    }

    private IntPtr Add(string path) =>
        Native.PdhAddEnglishCounterW(_query, path, IntPtr.Zero, out var counter) == 0 ? counter : IntPtr.Zero;

    private double? Sum(IntPtr counter) => Read(counter) is { } items && items.Count > 0 ? items.Sum(i => i.Value) : null;

    /// <summary>All instances of a wildcard counter, or null when the counter is missing or returns nothing usable.</summary>
    private static List<(string Instance, double Value)>? Read(IntPtr counter)
    {
        if (counter == IntPtr.Zero)
        {
            return null;
        }

        uint size = 0;
        var result = Native.PdhGetFormattedCounterArrayW(counter, Native.PdhFmtDouble, ref size, out var count, IntPtr.Zero);
        if (result != Native.PdhMoreData || size == 0)
        {
            return null;
        }

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            result = Native.PdhGetFormattedCounterArrayW(counter, Native.PdhFmtDouble, ref size, out count, buffer);
            if (result != 0)
            {
                return null;
            }

            var items = new List<(string, double)>((int)count);
            for (var i = 0; i < count; i++)
            {
                var item = buffer + (i * 24);
                var name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)) ?? "";
                var itemStatus = Marshal.ReadInt32(item, 8);
                if (itemStatus is 0 or 1)
                {
                    items.Add((name, BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16))));
                }
            }

            return items;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static string? ReadProcessorName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return (key?.GetValue("ProcessorNameString") as string)?.Trim();
        }
        catch (Exception)
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    private static class Native
    {
        public const uint PdhFmtDouble = 0x200;
        public const uint PdhMoreData = 0x800007D2;

        [DllImport("kernel32.dll")]
        public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [DllImport("kernel32.dll")]
        public static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhOpenQueryW(string? source, IntPtr user, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);

        [DllImport("pdh.dll")]
        public static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll")]
        public static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bufferSize, out uint itemCount, IntPtr buffer);

        [DllImport("pdh.dll")]
        public static extern uint PdhCloseQuery(IntPtr query);
    }

    /// <summary>DXGI adapter list through plain COM interop; no package or native dependency beyond dxgi.dll.</summary>
    private static class Dxgi
    {
        public static IReadOnlyList<GpuSample> Enumerate()
        {
            var list = new List<GpuSample>();
            object? factoryObject = null;
            try
            {
                var iid = typeof(IDxgiFactory1).GUID;
                if (CreateDXGIFactory1(ref iid, out var pointer) != 0 || pointer == IntPtr.Zero)
                {
                    return list;
                }

                factoryObject = Marshal.GetObjectForIUnknown(pointer);
                Marshal.Release(pointer);
                var factory = (IDxgiFactory1)factoryObject;
                for (uint i = 0; factory.EnumAdapters1(i, out var adapter) == 0; i++)
                {
                    try
                    {
                        if (adapter.GetDesc1(out var desc) == 0)
                        {
                            list.Add(new GpuSample(
                                desc.Description.Trim(),
                                (long)desc.DedicatedVideoMemory,
                                (long)desc.SharedSystemMemory,
                                (desc.Flags & 2) != 0,
                                PerformanceMath.LuidKey(desc.LuidHigh, desc.LuidLow),
                                null, null, null));
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(adapter);
                    }
                }
            }
            catch (Exception)
            {
                // No DXGI: the page shows that no adapter was detected rather than inventing one.
            }
            finally
            {
                if (factoryObject is not null)
                {
                    Marshal.ReleaseComObject(factoryObject);
                }
            }

            return PerformanceMath.PreferHardware(list);
        }

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDesc1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId, DeviceId, SubSysId, Revision;
            public nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
            public uint LuidLow;
            public int LuidHigh;
            public uint Flags;
        }

        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDxgiFactory1
        {
            // IDXGIObject
            [PreserveSig] int SetPrivateData();
            [PreserveSig] int SetPrivateDataInterface();
            [PreserveSig] int GetPrivateData();
            [PreserveSig] int GetParent();
            // IDXGIFactory
            [PreserveSig] int EnumAdapters();
            [PreserveSig] int MakeWindowAssociation();
            [PreserveSig] int GetWindowAssociation();
            [PreserveSig] int CreateSwapChain();
            [PreserveSig] int CreateSoftwareAdapter();
            // IDXGIFactory1
            [PreserveSig] int EnumAdapters1(uint index, out IDxgiAdapter1 adapter);
            [PreserveSig] int IsCurrent();
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDxgiAdapter1
        {
            // IDXGIObject
            [PreserveSig] int SetPrivateData();
            [PreserveSig] int SetPrivateDataInterface();
            [PreserveSig] int GetPrivateData();
            [PreserveSig] int GetParent();
            // IDXGIAdapter
            [PreserveSig] int EnumOutputs();
            [PreserveSig] int GetDesc();
            [PreserveSig] int CheckInterfaceSupport();
            // IDXGIAdapter1
            [PreserveSig] int GetDesc1(out AdapterDesc1 desc);
        }
    }
}
