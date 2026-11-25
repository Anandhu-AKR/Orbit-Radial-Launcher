namespace Orbit.Core.Models;

/// <summary>The native window and its owning process and thread at invocation time.</summary>
public readonly record struct WindowTarget(IntPtr Handle, uint ProcessId, uint ThreadId)
{
    public bool IsKnown => Handle != IntPtr.Zero && ProcessId != 0 && ThreadId != 0;
}
