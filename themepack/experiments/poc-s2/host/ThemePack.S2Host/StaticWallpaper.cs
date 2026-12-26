using System.Runtime.InteropServices;

namespace ThemePack.S2Host;

/// <summary>
/// Minimal IDesktopWallpaper wrapper for the static fallback path.
/// Keeps the original wallpaper in a baseline JSON before setting ours.
/// </summary>
internal static class StaticWallpaper
{
    private const string BaselineFileName = "static-baseline.json";
    private const string LogFileName = "static-log.txt";
    private const uint SpiSetDeskWallpaper = 0x0014;
    private const uint SpifUpdateIniFile = 0x01;
    private const uint SpifSendChange = 0x02;

    public static int Set(string stateDir, string imagePath)
    {
        Directory.CreateDirectory(stateDir);
        var before = ReadCurrent(out var source);
        Log(stateDir, $"set: current({source})={before ?? "<null>"}");
        WriteBaseline(stateDir, before);
        var full = Path.GetFullPath(imagePath);
        if (!File.Exists(full))
        {
            Log(stateDir, $"set: image missing {full}");
            return 2;
        }
        SetWallpaper(full);
        var after = ReadCurrent(out var afterSource);
        Log(stateDir, $"set: requested={full}; after({afterSource})={after ?? "<null>"}");
        WriteState(stateDir, "static-set", after ?? "");
        return string.Equals(after, full, StringComparison.OrdinalIgnoreCase) ? 0 : 3;
    }

    public static int Restore(string stateDir)
    {
        var baseline = ReadBaseline(stateDir);
        if (string.IsNullOrWhiteSpace(baseline))
        {
            Log(stateDir, "restore: no baseline wallpaper recorded");
            return 2;
        }
        Log(stateDir, $"restore: baseline={baseline}");
        SetWallpaper(baseline);
        var after = ReadCurrent(out var afterSource);
        Log(stateDir, $"restore: after({afterSource})={after ?? "<null>"}");
        WriteState(stateDir, "static-restored", after ?? "");
        return string.Equals(after, baseline, StringComparison.OrdinalIgnoreCase) ? 0 : 3;
    }

    private static string? ReadCurrent(out string source)
    {
        // IDesktopWallpaper.GetWallpaper returned an empty string for the
        // Desktop Spotlight wallpaper on this VM, and calling the COM object
        // before SystemParametersInfo correlated with a black desktop in
        // s2-static-02..06. Use the registry value for the baseline and
        // SystemParametersInfo for the write (the path validated in s2-static-01).
        source = "registry+SPI";
        return Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", null) as string;
    }

    private static void SetWallpaper(string path)
    {
        // On this 26300.9457 VM with Desktop Spotlight, IDesktopWallpaper.SetWallpaper
        // returned S_OK but left the screen black (see s2-static-02..05 evidence).
        // Use the documented SystemParametersInfo path, which rendered correctly.
        SystemParametersInfo(SpiSetDeskWallpaper, 0, path, SpifUpdateIniFile | SpifSendChange);
    }

    private static void WriteBaseline(string stateDir, string? wallpaper)
    {
        var baselinePath = Path.Combine(stateDir, BaselineFileName);
        if (File.Exists(baselinePath))
        {
            return; // first baseline wins; never overwrite the real original
        }
        File.WriteAllText(baselinePath,
            System.Text.Json.JsonSerializer.Serialize(new { wallpaper = wallpaper, capturedAt = DateTimeOffset.Now }),
            System.Text.Encoding.UTF8);
    }

    private static string? ReadBaseline(string stateDir)
    {
        var baselinePath = Path.Combine(stateDir, BaselineFileName);
        if (!File.Exists(baselinePath))
        {
            return null;
        }
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(baselinePath));
        return doc.RootElement.TryGetProperty("wallpaper", out var w) ? w.GetString() : null;
    }

    private static void WriteState(string stateDir, string phase, string wallpaper)
    {
        File.WriteAllText(Path.Combine(stateDir, "state.txt"),
            $"phase={phase}\nwallpaper={wallpaper}\nts={DateTimeOffset.Now:O}\n",
            System.Text.Encoding.UTF8);
    }

    private static void Log(string stateDir, string message)
    {
        File.AppendAllText(Path.Combine(stateDir, LogFileName),
            $"{DateTimeOffset.Now:O} {message}\n", System.Text.Encoding.UTF8);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, string value, uint winIni);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        [PreserveSig] int GetWallpaper(IntPtr monitorId, out IntPtr wallpaper);
        [PreserveSig] int SetWallpaper(IntPtr monitorId, IntPtr wallpaper);
        [PreserveSig] int GetMonitorDevicePathAt(uint monitorIndex, out IntPtr monitorId);
        [PreserveSig] int GetMonitorDevicePathCount(out uint count);
        [PreserveSig] int GetMonitorRECT(IntPtr monitorId, out Rect displayRect);
        [PreserveSig] int SetBackgroundColor(uint color);
        [PreserveSig] int GetBackgroundColor(out uint color);
        [PreserveSig] int SetPosition(int position);
        [PreserveSig] int GetPosition(out int position);
        [PreserveSig] int SetSlideshow(IntPtr items);
        [PreserveSig] int GetSlideshow(out IntPtr items);
        [PreserveSig] int SetSlideshowOptions(int options, uint slideshowTick);
        [PreserveSig] int GetSlideshowOptions(out int options, out uint slideshowTick);
        [PreserveSig] int AdvanceSlideshow(IntPtr monitorId, int direction);
        [PreserveSig] int Enable(bool enable);
        [PreserveSig] int GetStatus(out uint status);
    }

    [ComImport, Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")]
    private class DesktopWallpaper
    {
    }
}
