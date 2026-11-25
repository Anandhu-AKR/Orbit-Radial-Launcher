using System.Runtime.InteropServices;
using Orbit.Core.Models;
using Orbit.Windows.Native;

namespace Orbit.Windows.Windows;

public interface IWindowPlatform
{
    IntPtr ForegroundWindow { get; }
    WindowTarget GetIdentity(IntPtr hwnd);
    bool IsMinimized(IntPtr hwnd);
    void ShowWindow(IntPtr hwnd, int state);
    void SetForeground(IntPtr hwnd);
    bool IsKeyDown(ushort key);
    (uint Sent, int ErrorCode) SendInput(NativeMethods.INPUT[] inputs);
}

public sealed class WindowPlatform : IWindowPlatform
{
    public IntPtr ForegroundWindow => NativeMethods.GetForegroundWindow();

    public WindowTarget GetIdentity(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return default;

        uint thread = NativeMethods.GetWindowThreadProcessId(hwnd, out uint process);
        return thread == 0 ? default : new WindowTarget(hwnd, process, thread);
    }

    public bool IsMinimized(IntPtr hwnd) => NativeMethods.IsIconic(hwnd);
    public void ShowWindow(IntPtr hwnd, int state) => NativeMethods.ShowWindow(hwnd, state);
    public void SetForeground(IntPtr hwnd) => NativeMethods.SetForegroundWindow(hwnd);
    public bool IsKeyDown(ushort key) => (NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0;

    public (uint Sent, int ErrorCode) SendInput(NativeMethods.INPUT[] inputs)
    {
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
        return (sent, Marshal.GetLastPInvokeError());
    }
}
