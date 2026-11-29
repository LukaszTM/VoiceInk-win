using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class ActiveWindowService
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);

    static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase)
        { "chrome", "msedge", "firefox", "brave", "vivaldi", "opera", "opera_gx", "arc", "chromium", "iexplore", "zen", "librewolf", "waterfox", "thorium" };

    const int UrlBudgetMs = 250;
    static (IntPtr hwnd, string title, long tick, string? url) _cache;

    public static bool IsBrowser(string processName) => Browsers.Contains(AppTrigger.NormProc(processName));

    public static WindowInfo Get()
    {
        try
        {
            var h = GetForegroundWindow();
            var sb = new StringBuilder(512);
            GetWindowText(h, sb, sb.Capacity);
            GetWindowThreadProcessId(h, out var pid);
            using var p = Process.GetProcessById((int)pid);
            string path = "";
            try { path = p.MainModule?.FileName ?? ""; } catch { }
            string? url = null;
            if (IsBrowser(p.ProcessName)) url = GetBrowserUrl(h, sb.ToString());
            return new WindowInfo(p.ProcessName, path, sb.ToString(), url);
        }
        catch { return new WindowInfo("", "", "", null); }
    }

    /// <summary>Reads the address bar of the browser window via UI Automation; never blocks longer than ~250 ms.</summary>
    public static string? GetBrowserUrl(IntPtr hwnd, string title)
    {
        try
        {
            var c = _cache;
            if (c.hwnd == hwnd && c.title == title && Environment.TickCount64 - c.tick < 2000) return c.url;
            var task = Task.Run(() => ReadUrl(hwnd));
            string? url;
            if (task.Wait(UrlBudgetMs)) url = task.Result;
            else url = c.hwnd == hwnd ? c.url : null; // slow: fall back to last known URL for this window
            if (task.IsCompleted) _cache = (hwnd, title, Environment.TickCount64, url);
            return url;
        }
        catch { return null; }
    }

    static string? ReadUrl(IntPtr hwnd)
    {
        try
        {
            var root = AutomationElement.FromHandle(hwnd);
            var edits = root.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
            foreach (AutomationElement e in edits)
            {
                try
                {
                    if (!e.TryGetCurrentPattern(ValuePattern.Pattern, out var po)) continue;
                    var v = ((ValuePattern)po).Current.Value?.Trim();
                    if (LooksLikeUrl(v)) return v;
                }
                catch { }
            }
        }
        catch { }
        return null;
    }

    static bool LooksLikeUrl(string? v)
    {
        if (string.IsNullOrEmpty(v) || v.Length > 2048 || v.Contains(' ')) return false;
        return v.Contains('.') || v.Contains("://") || v.StartsWith("localhost", StringComparison.OrdinalIgnoreCase) ||
               v.StartsWith("about:", StringComparison.OrdinalIgnoreCase);
    }
}

public record InstalledApp(string Name, string Process, string ExePath);

/// <summary>Start Menu shortcuts + running processes, for the Modes app picker.</summary>
public static class InstalledApps
{
    public static List<InstalledApp> Load()
    {
        var map = new Dictionary<string, InstalledApp>();
        try
        {
            var dirs = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            };
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            dynamic? shell = shellType != null ? Activator.CreateInstance(shellType) : null;
            foreach (var d in dirs.Where(System.IO.Directory.Exists))
            {
                IEnumerable<string> files;
                try { files = System.IO.Directory.EnumerateFiles(d, "*.lnk", System.IO.SearchOption.AllDirectories).ToList(); }
                catch { continue; }
                foreach (var f in files)
                {
                    try
                    {
                        if (shell == null) break;
                        string target = shell.CreateShortcut(f).TargetPath;
                        if (string.IsNullOrEmpty(target) || !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                        var proc = System.IO.Path.GetFileNameWithoutExtension(target);
                        var name = System.IO.Path.GetFileNameWithoutExtension(f);
                        if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)) continue;
                        map.TryAdd(proc.ToLowerInvariant(), new InstalledApp(name, proc, target));
                    }
                    catch { }
                }
            }
        }
        catch { }
        return map.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static List<InstalledApp> Running()
    {
        var map = new Dictionary<string, InstalledApp>();
        try
        {
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.MainWindowHandle == IntPtr.Zero || string.IsNullOrEmpty(p.MainWindowTitle)) continue;
                    string path = "";
                    try { path = p.MainModule?.FileName ?? ""; } catch { }
                    var name = p.ProcessName;
                    try { var vi = path.Length > 0 ? FileVersionInfo.GetVersionInfo(path) : null; if (!string.IsNullOrWhiteSpace(vi?.FileDescription)) name = vi!.FileDescription!; } catch { }
                    map.TryAdd(p.ProcessName.ToLowerInvariant(), new InstalledApp(name, p.ProcessName, path));
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
        catch { }
        return map.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
