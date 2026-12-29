namespace SoundKnob;

/// <summary>Journal pour dépanner à distance. Il ne note que le knob et les touches attribuées, jamais ce qui est tapé.</summary>
static class Journal
{
    static readonly object gate = new();
    static string? path;

    public static void Open(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var p = Path.Combine(folder, "journal.txt");
            if (File.Exists(p) && new FileInfo(p).Length > 500_000) File.Move(p, Path.Combine(folder, "journal-ancien.txt"), true);
            path = p;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Add($"=== SoundKnob {Application.ProductVersion.Split('+')[0]}, Windows {Environment.OSVersion.Version}, {Screen.AllScreens.Length} écran(s)");
    }

    public static void Add(string text)
    {
        if (path == null) return;
        lock (gate)
            try { File.AppendAllText(path, $"{DateTime.Now:MM-dd HH:mm:ss.fff}  {text}{Environment.NewLine}"); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
