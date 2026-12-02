using System.Diagnostics;
using Microsoft.Win32;

namespace AHKFolio.Desktop.Runtime;

public static class AhkRuntime
{
    public static bool IsV2(string path)
    {
        try
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            return v.FileMajorPart == 2 && v.ProductName?.Contains("AutoHotkey", StringComparison.OrdinalIgnoreCase) == true;
        }
        catch { return false; }
    }
    public static string Discover(string configured)
    {
        if (!string.IsNullOrEmpty(configured))
            return IsV2(configured) ? configured : "";
        var bases = new List<string?> { Registry.GetValue(@"HKEY_CURRENT_USER\Software\AutoHotkey", "InstallDir", null) as string, Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\AutoHotkey", "InstallDir", null) as string, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "AutoHotkey"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "AutoHotkey") };
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
            bases.Add(Path.Combine(drive.Name, "Program Files", "AutoHotkey"));
        foreach (var dir in bases.Where(s => !string.IsNullOrEmpty(s)).Distinct())
        foreach (var exe in new[] { "AutoHotkey64.exe", "AutoHotkey32.exe" })
        {
            var p = Path.Combine(dir!, "v2", exe);
            if (IsV2(p))
                return p;
        }
        return "";
    }
    public static Process Start(string interpreter, string script)
    {
        if (!IsV2(interpreter))
            throw new InvalidOperationException("未找到 AHK v2，请在设置中选择解释器。");
        if (!File.Exists(script) || !string.Equals(Path.GetExtension(script), ".ahk", StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("脚本文件不可用。", script);
        var start = new ProcessStartInfo(interpreter) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(script)! };
        start.ArgumentList.Add(script);
        return Process.Start(start) ?? throw new IOException("解释器未能启动。");
    }
}
