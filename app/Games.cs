using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace SoundKnob;

/// <param name="Key">Ce qui est retenu dans la soundboard : le dossier du jeu pour Steam, sinon le nom du programme.</param>
/// <param name="At">Dernière utilisation, en secondes Unix.</param>
sealed record Game(string Key, string Name, long At, string Path = "", string Icon = "", bool Steam = false, bool Mine = false);

/// <summary>
/// Derniers programmes passés devant et jeux Steam installés. Seuls leur nom et leur dossier sont lus.
/// La liste reste dans un fichier à part, jamais mis dans l'export ni dans le diagnostic.
/// </summary>
sealed class Games(string folder)
{
    const int Keep = 40;
    static readonly string[] Not = { "explorer", "ApplicationFrameHost", "TextInputHost", "SystemSettings", "Soundpad", "SoundKnob", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "LockApp", "dwm", "csrss", "consent", "ShellHost", "PickerHost", "Taskmgr", "steam", "steamwebhelper", "OpenWith", "rundll32" };
    readonly string file = System.IO.Path.Combine(folder, "programmes.json");
    readonly Dictionary<string, string> icons = new(StringComparer.OrdinalIgnoreCase);
    List<Game>? seen;

    List<Game> Seen => seen ??= Load();
    List<Game> Load()
    {
        try { return File.Exists(file) ? Json.Read<List<Game>>(File.ReadAllText(file)) ?? new() : new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return new(); }
    }

    /// <summary>Un programme vient de passer devant.</summary>
    public void Note(FrontApp a)
    {
        if (a.Name == "" || Not.Contains(a.Name, StringComparer.OrdinalIgnoreCase)) return;
        Add(Make(a.Name, a.Path));
    }

    /// <summary>Un programme choisi à la main, ou son raccourci. Il reste dans la liste jusqu'à ce qu'on le retire.</summary>
    public Game? AddFile(string path)
    {
        if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) path = Target(path);
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
        var g = Make(System.IO.Path.GetFileNameWithoutExtension(path), path) with { Mine = true };
        Add(g);
        return g;
    }

    public void Forget(string key) { Seen.RemoveAll(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase)); Save(); }

    static string Target(string shortcut)
    {
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            return (string)shell.CreateShortcut(shortcut).TargetPath;
        }
        catch (Exception e) when (e is COMException or ArgumentException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return ""; }
    }

    void Add(Game g)
    {
        bool mine = g.Mine || Seen.Any(x => x.Mine && x.Key.Equals(g.Key, StringComparison.OrdinalIgnoreCase));
        Seen.RemoveAll(x => x.Key.Equals(g.Key, StringComparison.OrdinalIgnoreCase));
        Seen.Insert(0, g with { Mine = mine });
        while (Seen.Count > Keep && Seen.FindLastIndex(x => !x.Mine) is >= 0 and var k) Seen.RemoveAt(k);
        Save();
    }

    void Save()
    {
        try { File.WriteAllText(file, Json.Write(Seen)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static Game Make(string process, string path)
    {
        var dir = SteamDir(path);
        return new(dir != "" ? dir : process, dir != "" ? dir : Nice(process, path), DateTimeOffset.UtcNow.ToUnixTimeSeconds(), path, Steam: dir != "");
    }

    /// <summary>…\steamapps\common\Nom du jeu\… : le même jeu peut avoir plusieurs programmes.</summary>
    public static string SteamDir(string path) => Regex.Match(path, @"\\steamapps\\common\\([^\\]+)\\", RegexOptions.IgnoreCase) is { Success: true } m ? m.Groups[1].Value : "";

    static string Nice(string process, string path)
    {
        try
        {
            if (path != "" && FileVersionInfo.GetVersionInfo(path) is { } v && (v.FileDescription ?? v.ProductName)?.Trim() is { Length: > 1 and < 60 } d) return d;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return process;
    }

    /// <summary>Tout ce qui peut être lié, le plus récent d'abord. À appeler hors de l'interface.</summary>
    public List<Game> List(IReadOnlyCollection<string> linked)
    {
        var steam = SteamGames();
        var all = new Dictionary<string, Game>(StringComparer.OrdinalIgnoreCase);
        List<Game> mine; lock (this) mine = Seen.ToList();
        foreach (var g in mine) all[g.Key] = g;
        foreach (var w in Foreground.Windows().Where(w => !Not.Contains(w.Name, StringComparer.OrdinalIgnoreCase))) { var g = Make(w.Name, w.Path); all.TryAdd(g.Key, g with { At = g.At - 1 }); }
        foreach (var g in steam) all[g.Key] = all.TryGetValue(g.Key, out var old) ? old with { Name = g.Name, At = Math.Max(old.At, g.At), Icon = g.Icon } : g;
        foreach (var k in linked) all.TryAdd(k, new(k, k, 0));
        return all.Values.OrderByDescending(g => g.Mine).ThenByDescending(g => g.At).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).Take(80).Select(g => g with { Icon = IconOf(g) }).ToList();
    }

    string IconOf(Game g)
    {
        lock (icons)
        {
            if (icons.TryGetValue(g.Key, out var done)) return done;
            var data = "";
            try
            {
                if (g.Path != "" && File.Exists(g.Path) && Icon.ExtractAssociatedIcon(g.Path) is { } icon)
                    using (icon) using (var b = icon.ToBitmap()) using (var m = new MemoryStream()) { b.Save(m, System.Drawing.Imaging.ImageFormat.Png); data = "data:image/png;base64," + Convert.ToBase64String(m.ToArray()); }
                else if (g.Icon != "") data = "data:image/jpeg;base64," + Convert.ToBase64String(File.ReadAllBytes(g.Icon));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or ExternalException) { }
            return icons[g.Key] = data;
        }
    }

    static List<Game> SteamGames()
    {
        var found = new List<Game>();
        try
        {
            if (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is not string root) return found;
            root = root.Replace('/', '\\');
            var list = System.IO.Path.Combine(root, @"steamapps\libraryfolders.vdf");
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };
            if (File.Exists(list)) foreach (Match m in Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\"")) libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            foreach (var lib in libraries.Select(l => System.IO.Path.Combine(l, "steamapps")).Where(Directory.Exists))
                foreach (var manifest in Directory.EnumerateFiles(lib, "appmanifest_*.acf"))
                    if (Parse(File.ReadAllText(manifest)) is { } g) found.Add(g.Game with { Icon = SteamIcon(root, g.Id) });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        return found;
    }

    internal static (Game Game, string Id)? Parse(string acf)
    {
        string Value(string k) => Regex.Match(acf, $"\"{k}\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase).Groups[1].Value;
        var (name, dir) = (Value("name"), Value("installdir"));
        if (name == "" || dir == "" || Value("appid") == "228980" || name.StartsWith("Proton ") || name.StartsWith("Steam Linux Runtime")) return null;
        long.TryParse(Value("LastPlayed"), out var at);
        return (new(dir, name, at, Steam: true), Value("appid"));
    }

    static string SteamIcon(string root, string id)
    {
        var dir = System.IO.Path.Combine(root, @"appcache\librarycache", id);
        return Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*.jpg").FirstOrDefault(f => Regex.IsMatch(System.IO.Path.GetFileNameWithoutExtension(f), "^[0-9a-f]{40}$")) ?? "" : "";
    }
}
