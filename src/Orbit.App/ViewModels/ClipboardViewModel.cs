using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Orbit.Core.Interfaces;

namespace Orbit.App.ViewModels;

public partial class ClipboardViewModel(IClipboardService clipboard, INotificationService notifications)
    : ObservableObject
{
    [ObservableProperty] private string _currentClipboardText = "Select Refresh to read the current clipboard.";

    [RelayCommand]
    private async Task ClearClipboardAsync()
    {
        try
        {
            await clipboard.ClearAsync();
            CurrentClipboardText = "(Clipboard cleared)";
        }
        catch (ExternalException)
        {
            notifications.ShowError("Windows could not clear the clipboard.");
        }
    }

    [RelayCommand]
    private async Task RefreshClipboardAsync()
    {
        try
        {
            CurrentClipboardText = await clipboard.GetTextAsync() ?? "(No text on the clipboard)";
        }
        catch (ExternalException)
        {
            CurrentClipboardText = "Windows could not read the clipboard.";
        }
    }
}
