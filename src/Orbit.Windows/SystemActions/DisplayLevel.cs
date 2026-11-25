using System.Runtime.InteropServices;
using Orbit.Core.Interfaces;

namespace Orbit.Windows.SystemActions;

public sealed class DisplayLevel : ISystemLevel
{
    private readonly SemaphoreSlim _gate = new(1);

    public Task<IReadOnlyList<LevelDevice>> DiscoverAsync(CancellationToken token) =>
        RunAsync<IReadOnlyList<LevelDevice>>(() =>
        {
            var result = new List<LevelDevice>();
            try
            {
                VisitWmi("WmiMonitorBrightness", (id, entry) =>
                {
                    if (ReadProperty(entry, "Level") is Array { Length: > 1 })
                        result.Add(new($"wmi:{id}", result.Count == 0 ? "Internal display" : $"Internal display {result.Count + 1}"));
                }, token);
            }
            catch (COMException ex) when ((uint)ex.HResult is 0x8004100C or 0x80041010 or 0x80041002 or 0x80041003) { }
            Visit((device, handle) =>
            {
                if (GetMonitorCapabilities(handle, out var flags, out _) && (flags & 2) != 0 &&
                    GetMonitorBrightness(handle, out var minimum, out _, out var maximum) && maximum > minimum)
                    result.Add(device);
            }, token);
            return result;
        }, token);

    public Task<LevelReading> ReadAsync(string device, CancellationToken token) =>
        device.StartsWith("wmi:", StringComparison.Ordinal) ? RunAsync(() => ReadInternal(device[4..], token), token) :
        WithDeviceAsync(device, handle =>
        {
            var (min, current, max) = GetRange(handle);
            return new LevelReading((current - (double)min) * 100 / (max - min));
        }, token);

    public Task SetAsync(string device, double percent, CancellationToken token) =>
        device.StartsWith("wmi:", StringComparison.Ordinal) ? RunAsync(() =>
        {
            var desired = Math.Clamp(percent, 0, 100);
            byte closest = 0;
            bool found = false;
            VisitWmi("WmiMonitorBrightness", (id, entry) =>
            {
                if (id != device[4..] || ReadProperty(entry, "Level") is not Array { Length: > 0 } levels) return;
                closest = levels.Cast<object>().Select(Convert.ToByte).MinBy(level => Math.Abs(level - desired));
                found = true;
            }, token);
            if (!found) throw new InvalidOperationException("The selected display is no longer connected.");
            found = false;
            VisitWmi("WmiMonitorBrightnessMethods", (id, entry) =>
            {
                if (id != device[4..]) return;
                token.ThrowIfCancellationRequested();
                if (!SetInternalBrightness(entry, closest))
                    throw new InvalidOperationException("The internal display rejected the brightness change.");
                found = true;
            }, token);
            return found ? true : throw new InvalidOperationException("The selected display is no longer connected.");
        }, token) : WithDeviceAsync(device, handle =>
        {
            var (min, _, max) = GetRange(handle);
            var value = (uint)Math.Round(min + (max - min) * Math.Clamp(percent, 0, 100) / 100);
            if (!SetMonitorBrightness(handle, value))
                throw new InvalidOperationException("The monitor rejected the brightness change.");
            return true;
        }, token);

    public Task ToggleMuteAsync(string device, CancellationToken token) => throw new NotSupportedException();

    private static LevelReading ReadInternal(string device, CancellationToken token)
    {
        LevelReading? result = null;
        VisitWmi("WmiMonitorBrightness", (id, entry) =>
        {
            if (id == device) result = new(Convert.ToByte(ReadProperty(entry, "CurrentBrightness")));
        }, token);
        return result ?? throw new InvalidOperationException("The selected display is no longer connected.");
    }

    private static void VisitWmi(string className, Action<string, object> visit, CancellationToken token)
    {
        var type = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
        if (type == null) return;
        var locator = Activator.CreateInstance(type)!;
        try
        {
            object services = ((dynamic)locator).ConnectServer(".", @"root\wmi");
            try
            {
                object results = ((dynamic)services).ExecQuery($"SELECT * FROM {className}");
                try
                {
                    foreach (object entry in (dynamic)results)
                    {
                        try
                        {
                            token.ThrowIfCancellationRequested();
                            if (ReadProperty(entry, "Active") is true && ReadProperty(entry, "InstanceName") is string id)
                                visit(id, entry);
                        }
                        finally { Marshal.ReleaseComObject(entry); }
                    }
                }
                finally { Marshal.ReleaseComObject(results); }
            }
            finally { Marshal.ReleaseComObject(services); }
        }
        finally { Marshal.ReleaseComObject(locator); }
    }

    private static object? ReadProperty(object entry, string name) =>
        UseCom((object)((dynamic)entry).Properties_, properties =>
            UseCom((object)((dynamic)properties).Item(name), item => (object?)((dynamic)item).Value));

    private static bool SetInternalBrightness(object entry, byte percent)
    {
        const string method = "WmiSetBrightness";
        return UseCom((object)((dynamic)entry).Methods_, methods =>
            UseCom((object)((dynamic)methods).Item(method), definition =>
                UseCom((object)((dynamic)definition).InParameters, parameters =>
                    UseCom((object)((dynamic)parameters).SpawnInstance_(), input =>
                    {
                        WriteProperty(input, "Timeout", 0);
                        WriteProperty(input, "Brightness", percent);
                        object? output = ((dynamic)entry).ExecMethod_(method, input);
                        // Some WMI drivers return no out-parameter object. The controller reads back the hardware value.
                        return output == null || UseCom(output,
                            parametersOut => ReadProperty(parametersOut, "ReturnValue") is { } result && Convert.ToUInt32(result) == 0);
                    }))));
    }

    private static void WriteProperty(object entry, string name, object value) =>
        UseCom((object)((dynamic)entry).Properties_, properties =>
            UseCom((object)((dynamic)properties).Item(name), item =>
            {
                ((dynamic)item).Value = value;
                return true;
            }));

    private static T UseCom<T>(object value, Func<object, T> operation)
    {
        if (value == null) throw new InvalidOperationException("The display driver did not expose the expected WMI properties.");
        try { return operation(value); }
        finally { Marshal.ReleaseComObject(value); }
    }

    private Task<T> WithDeviceAsync<T>(string id, Func<IntPtr, T> operation, CancellationToken token) =>
        RunAsync(() =>
        {
            bool found = false;
            T result = default!;
            Visit((device, handle) =>
            {
                if (found || device.Id != id) return;
                token.ThrowIfCancellationRequested();
                result = operation(handle);
                found = true;
            }, token);
            return found ? result : throw new InvalidOperationException("The selected display is no longer connected.");
        }, token);

    private async Task<T> RunAsync<T>(Func<T> operation, CancellationToken token)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try { return await Task.Run(operation, token).ConfigureAwait(false); }
        finally { _gate.Release(); }
    }

    private static (uint Min, uint Current, uint Max) GetRange(IntPtr handle) =>
        GetMonitorBrightness(handle, out var min, out var current, out var max) && max > min
            ? (min, current, max) : throw new InvalidOperationException("Hardware brightness is unavailable for this display.");

    private static void Visit(Action<LevelDevice, IntPtr> action, CancellationToken token)
    {
        var displays = new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) => { displays.Add(monitor); return true; }, IntPtr.Zero);
        foreach (var display in displays)
        {
            token.ThrowIfCancellationRequested();
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(display, out var count) || count is 0 or > 32) continue;
            var monitors = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(display, count, monitors)) continue;
            try
            {
                for (int i = 0; i < monitors.Length; i++)
                {
                    var monitor = monitors[i];
                    var name = string.IsNullOrWhiteSpace(monitor.Description) ? $"Display {displays.IndexOf(display) + 1}" : monitor.Description;
                    action(new($"{display:X}:{i}:{monitor.Description}", name), monitor.Handle);
                }
            }
            finally { DestroyPhysicalMonitors(count, monitors); }
        }
    }

    private delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);
    [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
    [DllImport("dxva2.dll")] private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] result);
    [DllImport("dxva2.dll")] private static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")] private static extern bool GetMonitorCapabilities(IntPtr monitor, out uint flags, out uint colorTemperatures);
    [DllImport("dxva2.dll")] private static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);
    [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(IntPtr monitor, uint value);
}
