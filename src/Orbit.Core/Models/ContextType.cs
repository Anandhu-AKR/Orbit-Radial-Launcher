namespace Orbit.Core.Models;

public enum ContextType
{
    None,
    Application,
    TextSelection,
    Url,
    FileSelection,
    Folder,
    Clipboard
}

public enum ContextCaptureStatus
{
    Success,
    NoSelection,
    Unsupported,
    Timeout,
    ProviderUnavailable,
    AccessDenied,
    Failed
}
