using System.ComponentModel;
using System.Diagnostics;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Processes;

namespace Orbit.App.ViewModels;

internal sealed class PackagedApplicationExecutor : IActionExecutor
{
    public ActionType SupportedType => ActionType.LaunchPackagedApplication;

    public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!ApplicationLibrary.IsPackagedId(action.Target))
            return Task.FromResult(ActionResult.Fail("The Windows application ID is invalid."));
        try
        {
            var start = new ProcessStartInfo
            {
                FileName = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")
            };
            start.ArgumentList.Add($@"shell:AppsFolder\{action.Target}");
            using var process = Process.Start(start);
            return Task.FromResult(process == null ? ActionResult.Fail("Windows could not dispatch application activation.") : ActionResult.Ok());
        }
        catch (Win32Exception)
        {
            return Task.FromResult(ActionResult.Fail("Windows could not open the application."));
        }
    }
}
