using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Windows.Context;

public class FileExplorerContextProvider : IContextProvider
{
    private readonly ILogger<FileExplorerContextProvider> _logger;

    public string ProviderId => "Native.Windows.FileExplorer";
    public int Priority => 90;
    public IReadOnlyList<ContextType> SupportedTypes => [ContextType.FileSelection, ContextType.Folder];

    public FileExplorerContextProvider(ILogger<FileExplorerContextProvider> logger)
    {
        _logger = logger;
    }

    public async Task<ContextCaptureResult> CaptureAsync(IntPtr targetHwnd, uint processId, CancellationToken ct = default)
    {
        if (targetHwnd == IntPtr.Zero) return ContextCaptureResult.NoSelection(ProviderId);

        return await Task.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                ct.ThrowIfCancellationRequested();

                // Check if target process is explorer.exe
                try
                {
                    using var proc = Process.GetProcessById((int)processId);
                    if (!proc.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                    {
                        return ContextCaptureResult.Unsupported("Not File Explorer", sw.ElapsedMilliseconds);
                    }
                }
                catch
                {
                    return ContextCaptureResult.Unsupported("Could not verify process", sw.ElapsedMilliseconds);
                }

                // Query Shell.Application COM object
                Type? shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType == null)
                {
                    return ContextCaptureResult.Unsupported("Shell.Application COM not available", sw.ElapsedMilliseconds);
                }

                dynamic? shell = Activator.CreateInstance(shellType);
                dynamic? windows = shell?.Windows();
                if (windows == null)
                {
                    return ContextCaptureResult.NoSelection(ProviderId, sw.ElapsedMilliseconds);
                }

                foreach (dynamic window in windows)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        long winHwnd = (long)window.HWND;
                        if (winHwnd == (long)targetHwnd)
                        {
                            dynamic doc = window.Document;
                            if (doc == null) continue;

                            var selectedPaths = new List<string>();
                            dynamic selectedItems = doc.SelectedItems();
                            if (selectedItems != null)
                            {
                                foreach (dynamic item in selectedItems)
                                {
                                    string path = (string)item.Path;
                                    if (!string.IsNullOrEmpty(path) && (File.Exists(path) || Directory.Exists(path)))
                                    {
                                        selectedPaths.Add(path);
                                    }
                                }
                            }

                            string? currentFolderPath = null;
                            try
                            {
                                string folder = (string)doc.Folder.Self.Path;
                                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                                {
                                    currentFolderPath = folder;
                                }
                            }
                            catch { }

                            sw.Stop();

                            if (selectedPaths.Count > 0)
                            {
                                bool isSingleFolder = selectedPaths.Count == 1 && Directory.Exists(selectedPaths[0]);
                                var snapshot = new ContextSnapshot
                                {
                                    PrimaryContextType = isSingleFolder ? ContextType.Folder : ContextType.FileSelection,
                                    ContextSource = ProviderId,
                                    OriginalForegroundWindowHandle = targetHwnd,
                                    OriginalProcessId = processId,
                                    SelectedFilePaths = selectedPaths,
                                    SelectedFolderPath = isSingleFolder ? selectedPaths[0] : currentFolderPath,
                                    ContextConfidence = 1.0,
                                    ProviderStatus = ContextCaptureStatus.Success
                                };
                                return ContextCaptureResult.Success(snapshot, sw.ElapsedMilliseconds);
                            }
                            else if (!string.IsNullOrEmpty(currentFolderPath))
                            {
                                var snapshot = new ContextSnapshot
                                {
                                    PrimaryContextType = ContextType.Folder,
                                    ContextSource = ProviderId,
                                    OriginalForegroundWindowHandle = targetHwnd,
                                    OriginalProcessId = processId,
                                    SelectedFolderPath = currentFolderPath,
                                    ContextConfidence = 0.9,
                                    ProviderStatus = ContextCaptureStatus.Success
                                };
                                return ContextCaptureResult.Success(snapshot, sw.ElapsedMilliseconds);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogDebug(ex, "Error reading Explorer window via COM");
                    }
                }

                return ContextCaptureResult.NoSelection(ProviderId, sw.ElapsedMilliseconds);
            }
            catch (OperationCanceledException)
            {
                return ContextCaptureResult.Timeout(sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "File Explorer capture failed");
                return ContextCaptureResult.Failed(ex.Message, sw.ElapsedMilliseconds);
            }
        }, ct);
    }
}
