using System.Runtime.InteropServices;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.SystemActions;

namespace Orbit.App.ViewModels;

internal sealed class VolumeActionExecutor(ActionType type, AudioLevel audio, ISettingsRepository settings) : IActionExecutor
{
    public ActionType SupportedType => type;

    public async Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct = default)
    {
        try
        {
            if (type == ActionType.VolumeMute)
                await audio.ToggleMuteAsync("", ct);
            else
            {
                var step = Math.Clamp((await settings.GetAsync()).Glass.VolumeStep, 1, 25);
                await audio.AdjustDefaultAsync(type == ActionType.VolumeUp ? step : -step, ct);
            }
            return ActionResult.Ok();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            return ActionResult.Fail("The default audio output is unavailable.");
        }
    }
}
