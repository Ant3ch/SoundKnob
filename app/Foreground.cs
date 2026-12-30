using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SoundKnob;

/// <param name="Elevated">Lancé en administrateur : Windows ne nous transmet alors ni le knob ni les touches.</param>
/// <param name="Full">Occupe tout l'écran, comme un jeu.</param>
sealed record FrontApp(int Pid, string Name, bool Elevated = false, bool Full = false, string Title = "", string Path = "");

/// <summary>Programme placé devant. Lecture de son nom et de ses droits seulement : rien n'est ouvert ni modifié dans le jeu.</summary>
sealed class Foreground : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int what, out int value, int size);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("kernel32", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
    [DllImport("advapi32", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32")] static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int size, out int needed);

    readonly System.Windows.Forms.Timer timer = new() { Interval = 700 };
    FrontApp? last;
    public event Action<FrontApp>? Changed;

    public Foreground() => timer.Tick += (_, _) => Look();
    public void Start() => timer.Start();
    /// <summary>Redonne le programme actuel au prochain passage.</summary>
    public void Again() => last = null;

    void Look()
    {
        var h = Native.GetForegroundWindow();
        if (h == IntPtr.Zero) return;
        GetWindowThreadProcessId(h, out int pid);
        if (pid == 0 || pid == Environment.ProcessId) return;
        bool full = GetWindowRect(h, out var r) && Screen.FromHandle(h).Bounds is var b && r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom;
        if (last is { } l && l.Pid == pid && l.Full == full) return;
        last = new FrontApp(pid, NameOf(pid), IsElevated(pid), full, Path: PathOf(pid));
        if (last.Name != "") Changed?.Invoke(last);
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder s, ref int size);
    /// <summary>Emplacement du programme, ou vide s'il est protégé.</summary>
    static string PathOf(int pid)
    {
        var p = OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return "";
        try { var s = new StringBuilder(1024); int n = 1024; return QueryFullProcessImageName(p, 0, s, ref n) ? s.ToString() : ""; }
        finally { CloseHandle(p); }
    }

    static string NameOf(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return p.ProcessName; }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return ""; }
    }

    /// <summary>Un programme normal n'a pas le droit de lire le jeton d'un programme administrateur : ce refus est la réponse.</summary>
    internal static bool IsElevated(int pid)
    {
        var p = OpenProcess(0x1000, false, pid);     // lecture limitée, comme le Gestionnaire des tâches
        if (p == IntPtr.Zero) return false;          // jeu protégé : on ne sait pas, on se tait
        try
        {
            if (!OpenProcessToken(p, 8, out var token)) return Marshal.GetLastWin32Error() == 5;
            try { return GetTokenInformation(token, 20, out int on, 4, out _) && on != 0; }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(p); }
    }

    static readonly string[] Not = { "explorer", "ApplicationFrameHost", "TextInputHost", "SystemSettings", "Soundpad", "ShellExperienceHost", "SearchHost" };

    /// <summary>Programmes qui ont une fenêtre ouverte.</summary>
    public static List<FrontApp> Windows()
    {
        var found = new List<FrontApp>();
        EnumWindows((h, _) =>
        {
            var s = new StringBuilder(200);
            if (!IsWindowVisible(h) || DwmGetWindowAttribute(h, 14, out int hidden, 4) == 0 && hidden != 0 || GetWindowText(h, s, 200) == 0) return true;
            GetWindowThreadProcessId(h, out int pid);
            if (pid == Environment.ProcessId || found.Any(a => a.Pid == pid)) return true;
            var name = NameOf(pid);
            if (name != "" && !Not.Contains(name, StringComparer.OrdinalIgnoreCase) && found.All(a => a.Name != name)) found.Add(new(pid, name, Title: s.ToString(), Path: PathOf(pid)));
            return true;
        }, 0);
        return found.OrderBy(a => a.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public void Dispose() => timer.Dispose();
}
