using System.IO;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit.Windows.Processes;

public sealed record InstalledApplication(string Name, string Target, bool Packaged, ImageSource? Icon)
{
    public string Source => Packaged ? "Windows app" : "Start Menu";
}

public sealed class ApplicationLibrary
{
    private readonly object _sync = new();
    private Task<IReadOnlyList<InstalledApplication>>? _cached;
    private long _checked;
    private readonly ConcurrentDictionary<string, Lazy<Task<ImageSource?>>> _icons = new(StringComparer.OrdinalIgnoreCase);

    public Task<ImageSource?> GetIconAsync(string target, bool packaged)
    {
        var path = packaged ? $@"shell:AppsFolder\{target}" : target;
        return _icons.GetOrAdd(path, value => new(() => Task.Run(() => ReadIcon(value)))).Value;
    }

    public Task<IReadOnlyList<InstalledApplication>> GetAsync()
    {
        lock (_sync)
        {
            if (_cached is { IsCompleted: false } || _cached != null && Environment.TickCount64 - _checked < 60_000)
                return _cached;
            var result = new TaskCompletionSource<IReadOnlyList<InstalledApplication>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker = new Thread(() =>
            {
                try { result.SetResult(Discover()); }
                catch (Exception e) { result.SetException(e); }
            }) { IsBackground = true, Name = "Orbit application discovery" };
            worker.SetApartmentState(ApartmentState.STA);
            _checked = Environment.TickCount64;
            _cached = result.Task;
            worker.Start();
            return _cached;
        }
    }

    private static IReadOnlyList<InstalledApplication> Discover()
    {
        var unique = new Dictionary<string, InstalledApplication>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System };
        foreach (var root in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var path = Environment.GetFolderPath(root);
            if (!Directory.Exists(path)) continue;
            foreach (var link in Directory.EnumerateFiles(path, "*.lnk", options))
            {
                var name = Path.GetFileNameWithoutExtension(link);
                if (!unique.ContainsKey(name)) unique.Add(name, new(name, link, false, null));
            }
        }

        object? shell = null, folder = null, items = null;
        try
        {
            var type = Type.GetTypeFromProgID("Shell.Application");
            if (type == null) return unique.Values.OrderBy(entry => entry.Name).ToArray();
            shell = Activator.CreateInstance(type)!;
            folder = ((dynamic)shell).NameSpace("shell:AppsFolder");
            if (folder == null) return unique.Values.OrderBy(entry => entry.Name).ToArray();
            items = ((dynamic)folder).Items();
            var count = Math.Min((int)((dynamic)items).Count, 2000);
            for (int i = 0; i < count; i++)
            {
                object? item = ((dynamic)items).Item(i);
                if (item == null) continue;
                try
                {
                    var id = (string)((dynamic)item).Path;
                    var name = (string)((dynamic)item).Name;
                    if (!IsPackagedId(id) || string.IsNullOrWhiteSpace(name) || unique.ContainsKey(name)) continue;
                    unique.Add(name, new(name, id, true, null));
                }
                finally { Marshal.ReleaseComObject(item); }
            }
        }
        catch (COMException) { /* The Start Menu is available independently of the shell namespace. */ }
        finally
        {
            if (items != null) Marshal.ReleaseComObject(items);
            if (folder != null) Marshal.ReleaseComObject(folder);
            if (shell != null) Marshal.ReleaseComObject(shell);
        }
        return unique.Values.OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public static bool IsPackagedId(string? id) => id is { Length: > 2 and <= 255 } &&
        id.Count(character => character == '!') == 1 && id[0] != '!' && id[^1] != '!' &&
        id.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '.' or '-' or '!');

    public static ImageSource? ReadIcon(string path)
    {
        IntPtr pidl = IntPtr.Zero;
        try
        {
            ShellFileInfo info;
            const uint icon = 0x100;
            var size = (uint)Marshal.SizeOf<ShellFileInfo>();
            if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
            {
                if (SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out _) < 0) return null;
                SHGetFileInfo(pidl, 0, out info, size, icon | 8);
            }
            else SHGetFileInfo(path, 0, out info, size, icon);
            if (info.Icon == IntPtr.Zero) return null;
            try
            {
                var bitmap = Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bitmap.Freeze();
                return bitmap;
            }
            finally { DestroyIcon(info.Icon); }
        }
        finally { if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Display;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellFileInfo info, uint size, uint flags);
    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW")] private static extern IntPtr SHGetFileInfo(IntPtr pidl, uint attributes, out ShellFileInfo info, uint size, uint flags);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHParseDisplayName(string path, IntPtr binding, out IntPtr pidl, uint mask, out uint attributes);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
}
