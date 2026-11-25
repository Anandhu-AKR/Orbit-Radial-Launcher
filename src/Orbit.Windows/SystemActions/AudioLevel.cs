using System.Runtime.InteropServices;
using Orbit.Core.Interfaces;

namespace Orbit.Windows.SystemActions;

public class AudioLevel : ISystemLevel
{
    private static readonly Guid EnumeratorClass = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly PropertyKey FriendlyName = new(new("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
    private readonly SemaphoreSlim _gate = new(1);
    private readonly int _flow;
    public AudioLevel() : this(0) { }
    protected AudioLevel(int flow) => _flow = flow;

    public Task<IReadOnlyList<LevelDevice>> DiscoverAsync(CancellationToken token) =>
        WithEnumeratorAsync<IReadOnlyList<LevelDevice>>(enumerator =>
        {
            var result = new List<LevelDevice>();
            string? preferred = null;
            try
            {
                var endpoint = GetDevice(enumerator, null);
                try { endpoint.GetId(out preferred); }
                finally { Marshal.ReleaseComObject(endpoint); }
            }
            catch (COMException ex) when ((uint)ex.HResult == 0x80070490) { }
            enumerator.EnumAudioEndpoints(_flow, 1, out var devices);
            try
            {
                devices.GetCount(out var count);
                for (uint i = 0; i < count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    devices.Item(i, out var endpoint);
                    try
                    {
                        endpoint.GetId(out var id);
                        var entry = new LevelDevice(id, GetName(endpoint));
                        if (preferred == id) result.Insert(0, entry); else result.Add(entry);
                    }
                    finally { Marshal.ReleaseComObject(endpoint); }
                }
            }
            finally { Marshal.ReleaseComObject(devices); }
            return result;
        }, token);

    public Task<LevelReading> ReadAsync(string device, CancellationToken token) =>
        UseAsync(device, (_, endpoint) =>
        {
            endpoint.GetMasterVolumeLevelScalar(out var scalar);
            endpoint.GetMute(out var muted);
            return new LevelReading(scalar * 100, muted);
        }, token);

    public Task SetAsync(string device, double percent, CancellationToken token) =>
        UseAsync(device, (_, endpoint) =>
        {
            endpoint.SetMasterVolumeLevelScalar((float)(Math.Clamp(percent, 0, 100) / 100), IntPtr.Zero);
            return true;
        }, token);

    public Task ToggleMuteAsync(string device, CancellationToken token) =>
        UseAsync(device, (_, endpoint) =>
        {
            endpoint.GetMute(out var muted);
            endpoint.SetMute(!muted, IntPtr.Zero);
            return true;
        }, token);

    public Task AdjustDefaultAsync(int delta, CancellationToken token) =>
        UseAsync(null, (_, endpoint) =>
        {
            endpoint.GetMasterVolumeLevelScalar(out var scalar);
            endpoint.SetMasterVolumeLevelScalar((float)Math.Round(Math.Clamp(scalar + delta / 100d, 0, 1), 4), IntPtr.Zero);
            return true;
        }, token);

    private Task<T> UseAsync<T>(string? id, Func<IDevice, IEndpoint, T> operation, CancellationToken token) =>
        WithEnumeratorAsync(enumerator =>
        {
            var device = GetDevice(enumerator, id);
            try
            {
                device.GetState(out var state);
                if (state != 1) throw new InvalidOperationException("The selected audio device is no longer active.");
                var iid = typeof(IEndpoint).GUID;
                device.Activate(ref iid, 23, IntPtr.Zero, out var endpoint);
                try { return operation(device, (IEndpoint)endpoint); }
                finally { Marshal.ReleaseComObject(endpoint); }
            }
            finally { Marshal.ReleaseComObject(device); }
        }, token);

    private IDevice GetDevice(IEnumerator enumerator, string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            enumerator.GetDefaultAudioEndpoint(_flow, 1, out var active);
            return active;
        }
        enumerator.GetDevice(id, out var selected);
        return selected;
    }

    private async Task<T> WithEnumeratorAsync<T>(Func<IEnumerator, T> operation, CancellationToken token)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                var enumerator = (IEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(EnumeratorClass, true)!)!;
                try { return operation(enumerator); }
                finally { Marshal.ReleaseComObject(enumerator); }
            }, token).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    private static string GetName(IDevice device)
    {
        device.OpenPropertyStore(0, out var properties);
        try
        {
            var key = FriendlyName;
            properties.GetValue(ref key, out var value);
            try { return value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) ?? "Default audio output" : "Default audio output"; }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(properties); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private record struct PropertyKey(Guid Format, uint Id);

    // PROPVARIANT is 24 bytes on x64, including the largest union member.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Pointer;
    }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumerator
    {
        void EnumAudioEndpoints(int flow, uint states, out IDeviceCollection devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceCollection
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
        void OpenPropertyStore(uint mode, out IPropertyStore properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out uint state);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEndpoint
    {
        void RegisterControlChangeNotify(IntPtr callback);
        void UnregisterControlChangeNotify(IntPtr callback);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float level, IntPtr context);
        void SetMasterVolumeLevelScalar(float level, IntPtr context);
        void GetMasterVolumeLevel(out float level);
        void GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(uint channel, float level, IntPtr context);
        void SetChannelVolumeLevelScalar(uint channel, float level, IntPtr context);
        void GetChannelVolumeLevel(uint channel, out float level);
        void GetChannelVolumeLevelScalar(uint channel, out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}

public sealed class MicrophoneLevel() : AudioLevel(1);
