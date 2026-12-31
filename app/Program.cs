using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Text.Json;

namespace SoundKnob;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        string? Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        var data = Arg("--data") ?? DataFolder();
        var id = "SoundKnob-" + (Arg("--data") is { } d ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(d).ToLowerInvariant())))[..16] : Environment.UserName);
        if (int.TryParse(Arg("--after"), out var old)) // relancé en administrateur : on attend que l'autre soit fermé
            try { using var before = Process.GetProcessById(old); before.WaitForExit(10000); } catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        EventWaitHandle wake;
        bool first;
        try { wake = new EventWaitHandle(false, EventResetMode.AutoReset, id, out first); }
        catch (UnauthorizedAccessException)
        {
            MessageBox.Show("SoundKnob est déjà ouvert en administrateur. Son icône est près de l’horloge.", "SoundKnob");
            return;
        }
        using var closing = wake;
        if (!first) { wake.Set(); return; } // déjà lancé : on montre sa fenêtre
        ApplicationConfiguration.Initialize();
        if (!HasWebView())
        {
            var button = new TaskDialogButton("Ouvrir la page de Microsoft");
            var page = new TaskDialogPage { Caption = "SoundKnob", Heading = "Il manque un composant de Windows", Text = "SoundKnob a besoin de « Microsoft Edge WebView2 ». Installe la version « Evergreen Bootstrapper », puis relance SoundKnob.", Buttons = { button, TaskDialogButton.Close } };
            if (TaskDialog.ShowDialog(page) == button) Process.Start(new ProcessStartInfo("https://developer.microsoft.com/microsoft-edge/webview2/") { UseShellExecute = true });
            return;
        }
        Journal.Open(data);
        Application.ThreadException += (_, e) => Journal.Add("ERREUR " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Journal.Add("ERREUR FATALE " + e.ExceptionObject);
        using var app = new App(data, wake, Arg("--test"), Arg("--pipe"));
        Application.Run(app);
    }

    const string RunKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool AtStartup
    {
        get => Microsoft.Win32.Registry.GetValue(RunKey, "SoundKnob", null) is string;
        set
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey["HKEY_CURRENT_USER\\".Length..]);
            if (value) k.SetValue("SoundKnob", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("SoundKnob", false);
        }
    }

    static bool HasWebView()
    {
        try { return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()); }
        catch (WebView2RuntimeNotFoundException) { return false; }
    }

    /// <summary>À côté du programme, ou dans le profil Windows si ce dossier est protégé.</summary>
    static string DataFolder()
    {
        var near = Path.Combine(AppContext.BaseDirectory, "donnees");
        try
        {
            Directory.CreateDirectory(near);
            var probe = Path.Combine(near, ".essai");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return near;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SoundKnob");
        }
    }
}

sealed class App : ApplicationContext, IOutput
{
    readonly Store store;
    Config cfg;
    readonly Engine engine;
    readonly SoundpadClient soundpad;
    readonly Player player = new();
    readonly HashSet<string> sent = new();           // fichiers déjà proposés à Soundpad depuis qu'il est ouvert
    readonly InputThread input;
    readonly Task<CoreWebView2Environment> environment;
    readonly SynchronizationContext ui;
    readonly NotifyIcon tray = new();
    readonly System.Windows.Forms.Timer tick = new() { Interval = 15 }, saveSoon = new() { Interval = 400 }, saveLater = new() { Interval = 30000 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly List<OverlayWindow> overlays = new();
    readonly RegisteredWaitHandle waker;
    readonly TestRun? test;
    readonly Icon icon = LoadIcon(256), small = LoadIcon(SystemInformation.SmallIconSize.Width);
    readonly Foreground front = new();
    string admin = "";                               // jeu en administrateur : Windows nous cache alors le knob et les touches
    string gameDone = "";
    readonly Games games;
    (int Pid, int Board, int Before)? playing;       // jeu qui a changé la soundboard
    SettingsWindow? window;
    Snapshot now = Snapshot.Empty;
    string status = "";
    bool paused, checking;
    readonly System.Windows.Forms.Timer listen = new() { Interval = 80 };

    internal string DataFolder { get; }

    public App(string data, EventWaitHandle wake, string? testFolder, string? pipe)
    {
        soundpad = new SoundpadClient(pipe ?? "sp_remote_control");
        DataFolder = data;
        SynchronizationContext.SetSynchronizationContext(ui = new WindowsFormsSynchronizationContext());
        store = new Store(data);
        games = new Games(data);
        cfg = store.Load();
        Sync.Rank(cfg, now);
        engine = new Engine(this);
        // L'affichage en jeu n'a jamais le focus : sans ces options, Chromium le ralentit et il apparaît en retard.
        environment = CoreWebView2Environment.CreateAsync(null, Path.Combine(data, Environment.IsPrivilegedProcess ? "affichage-admin" : "affichage"), new CoreWebView2EnvironmentOptions(
            "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-background-timer-throttling --disable-features=CalculateNativeWinOcclusion"));
        input = new InputThread(e => ui.Post(_ => OnInput(e), null));

        player.Volume = cfg.S.myVol;
        player.Failed += text => ui.Post(_ => { Journal.Add("lecteur : " + text); Say(text); if (window == null) Show(new { t = "note", a = text, b = "SoundKnob joue ce son lui-même." }); }, null);
        soundpad.Linked += v => ui.Post(_ => { sent.Clear(); if (v && !Solo) player.Stop(); Journal.Add(v ? "Soundpad relié" : "Soundpad fermé"); status = ""; Publish(); }, null);
        soundpad.Changed += list => ui.Post(_ => { Journal.Add($"Soundpad : {list.Cats.Count} catégories, {list.Library.Count} sons{(list.Trial ? ", essai" : "")}"); now = list; if (Solo) return; Sync.Apply(cfg, now); Publish(); Flush(); saveSoon.Start(); }, null);
        soundpad.Failed += text => ui.Post(_ => { Journal.Add("Soundpad : " + text); status = text; window?.Send(new { t = "say", text }); }, null);
        soundpad.VolumeSet += v => ui.Post(_ => Show(new { t = "vol", v }), null);
        front.Changed += OnFront;
        tick.Tick += (_, _) => { engine.Tick(clock.Elapsed.TotalMilliseconds); if (!engine.Busy) tick.Stop(); };
        saveSoon.Tick += (_, _) => { saveSoon.Stop(); store.Save(cfg); };
        saveLater.Tick += (_, _) => { saveLater.Stop(); store.Save(cfg); };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Ouvrir", null, (_, _) => OpenSettings());
        var pause = new ToolStripMenuItem("Pause") { CheckOnClick = true };
        pause.CheckedChanged += (_, _) => { paused = pause.Checked; Configure(); };
        menu.Items.Add(pause);
        var quiet = new ToolStripMenuItem("Mode discret", null, (_, _) => ToggleQuiet());
        menu.Items.Add(quiet);
        menu.Opening += (_, _) => quiet.Checked = cfg.S.quiet;
        menu.Items.Add("Quitter", null, (_, _) => ExitThread());
        tray.Icon = small;
        tray.Text = "SoundKnob";
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenSettings(); };
        tray.Visible = true;

        waker = ThreadPool.RegisterWaitForSingleObject(wake, (_, _) => ui.Post(_ => OpenSettings(), null), null, -1, false);
        if (testFolder != null) test = new TestRun(testFolder, this, pipe != null);
        input.Report += u => { if (checking) ui.Post(_ => { Journal.Add($"knob {u:X2}"); window?.Send(new { t = "check", k = "knob", u }); }, null); };
        listen.Tick += (_, _) => { if (Volume.Read() is { } v) window?.Send(new { t = "check", k = "vol", v = v.Level, mute = v.Mute }); };
        if (Program.AtStartup) Program.AtStartup = true; // le programme a pu être déplacé
        Journal.Add($"logiciel MSI : {(MsiSoftware() is { Length: > 0 } x ? x : "aucun")}, clavier au knob : {(input.Present ? "présent" : "absent")}, mode {cfg.S.mode}, pavé {cfg.S.padOn}, sortie {cfg.S.@out}");
        Publish();
        soundpad.Start();
        if (test == null) front.Start();
        if (test != null) test.Start(); else if (!cfg.Done) OpenSettings();
    }

    // ---------- état partagé
    static readonly Profile Nothing = new() { id = -1, n = "Aucun profil", i = "note", c = "#8b8b90" };
    bool Solo => cfg.S.src == "solo";
    /// <summary>Soundpad est ouvert et on veut s'en servir. Sinon SoundKnob joue les sons lui-même.</summary>
    bool WithPad => soundpad.IsLinked && !Solo;
    bool CanWrite => WithPad && !now.Trial;
    Snapshot Seen => Solo ? Snapshot.Empty : now;
    List<Profile> OnKnob => cfg.P.Where(p => !p.off && !p.miss).ToList();

    void Publish()
    {
        Configure();
        PlaceOverlays();
        foreach (var o in overlays) o.Send(OverlayState());
        SendSettings();
    }

    void SendSettings()
    {
        if (window == null) return;
        var all = cfg.P.Where(p => !p.miss).ToList();
        window.Send(new
        {
            t = "state", cfg.S, P = all.Count > 0 ? all : new() { Nothing }, act = Math.Max(0, all.FindIndex(p => p.id == engine.Active?.id)),
            lib = now.Library.Select(s => (s.Url, s.Label)).Concat(cfg.P.SelectMany(p => p.urls.Select(e => (Url: e.Value, Label: e.Key)))).DistinctBy(x => x.Url, StringComparer.OrdinalIgnoreCase).Select(x => new[] { x.Url, x.Label }),
            trial = !CanWrite,
            hot = now.Cats.ToDictionary(c => c.Name, c => c.Sounds.Where(s => s.Hot != "" && s.Pad == "").ToDictionary(s => s.Label, s => s.Hot)),
            plays = cfg.Plays.Values.Sum(), best = Best(), hasTop = cfg.P.Any(p => p.top), done = cfg.Done, startup = Program.AtStartup, msi = MsiSoftware(), admin, word = Word(), version = Application.ProductVersion.Split('+')[0], knob = input.Present, linked = WithPad, status = input.Error ?? status, screens = Screen.AllScreens.Length,
        });
    }

    void Configure()
    {
        engine.Configure(cfg.S, OnKnob, cfg.Act);
        Keys();
    }

    void Keys() => input.Logic.Config = paused
        ? InputConfig.Empty with { Mode = "hold", HoldCode = "", Click = "muet" }
        : new InputConfig(cfg.S.mode, cfg.S.holdC, cfg.S.click, cfg.S.padOn, engine.BoundKeys(), Hidden(), cfg.S.padMode == "hold", true, cfg.S.volC);

    /// <summary>Un autre programme est passé devant.</summary>
    internal void OnFront(FrontApp a)
    {
        lock (games) games.Note(a);
        if (playing is { } g && g.Pid != a.Pid && !Alive(g.Pid))
        {
            playing = null; // le jeu est fermé : retour à la soundboard d'avant, sauf si une autre a été choisie entre-temps
            if (cfg.S.back && !engine.Open && engine.Active?.id == g.Board && OnKnob.Any(p => p.id == g.Before)) engine.Choose(g.Before);
        }
        var name = a.Elevated && !Environment.IsPrivilegedProcess && a.Full ? a.Name : "";
        if (name != "" && name != admin)
        {
            admin = name;
            Journal.Add("programme en administrateur devant");
            SendSettings();
            Show(new { t = "note", a = $"« {name} » peut bloquer le knob", b = "Il tourne en administrateur. Va dans SoundKnob, Réglages, Application." });
        }
        // Une seule fois par lancement du jeu : ensuite, le choix fait au knob est respecté.
        if (OnKnob.FirstOrDefault(p => p.g.Contains(a.Name, StringComparer.OrdinalIgnoreCase) || a.Path != "" && p.g.Contains(Games.SteamDir(a.Path), StringComparer.OrdinalIgnoreCase)) is not { } board || gameDone == $"{a.Name.ToLowerInvariant()} {a.Pid}") return;
        if (engine.Open || paused) { front.Again(); return; }
        gameDone = $"{a.Name.ToLowerInvariant()} {a.Pid}";
        if (engine.Active?.id == board.id) return;
        playing = (a.Pid, board.id, engine.Active?.id ?? -1);
        engine.Choose(board.id);
    }

    static bool Alive(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return !p.HasExited; }
        catch (ArgumentException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return true; } // protégé, donc bien là
    }

    void SendGames(string fresh = "")
    {
        var linked = cfg.P.SelectMany(p => p.g).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Task.Run(() => { var list = games.List(linked); ui.Post(_ => window?.Send(new { t = "games", list = list.Select(x => new { k = x.Key, n = x.Name, i = x.Icon, at = x.At, s = x.Steam, m = x.Mine }), fresh }), null); });
    }

    void PickGame()
    {
        using var pick = new OpenFileDialog { Title = "Ajouter un programme", Filter = "Programmes et raccourcis|*.exe;*.lnk", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
        if (pick.ShowDialog(window) == DialogResult.OK) AddGames(new[] { pick.FileName });
    }

    void PickPad()
    {
        using var pick = new OpenFileDialog { Title = "Choisir Soundpad", Filter = "Programmes|*.exe" };
        if (PadPath.Full(cfg.S.padExe, AppContext.BaseDirectory) is { Length: > 0 } old && Directory.Exists(Path.GetDirectoryName(old))) pick.InitialDirectory = Path.GetDirectoryName(old)!;
        if (pick.ShowDialog(window) != DialogResult.OK) return;
        cfg.S.padExe = PadPath.Keep(pick.FileName, AppContext.BaseDirectory);
        Publish();
        saveSoon.Start();
    }

    void OpenPad()
    {
        var path = PadPath.Full(cfg.S.padExe, AppContext.BaseDirectory);
        if (!File.Exists(path)) { Say("Soundpad n’est plus à cet endroit. Choisis-le à nouveau."); return; }
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path)! }); }
        catch (System.ComponentModel.Win32Exception) { Say("Impossible d’ouvrir Soundpad."); }
    }

    void AddGames(IEnumerable<string> paths)
    {
        var added = new List<Game>();
        lock (games) foreach (var path in paths) if (games.AddFile(path) is { } g) added.Add(g);
        if (added.Count == 0) { Say("Choisis un programme (.exe) ou son raccourci."); return; }
        Say($"« {added[^1].Name} » ajouté. Choisis sa soundboard à côté.");
        SendGames(added[^1].Key);
    }

    /// <summary>Seulement quand on le demande : rien n'est envoyé, on lit le numéro de la dernière version publiée.</summary>
    async void CheckUpdate()
    {
        var found = "";
        try
        {
            using var web = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            web.DefaultRequestHeaders.UserAgent.ParseAdd("SoundKnob");
            using var doc = JsonDocument.Parse(await web.GetStringAsync("https://api.github.com/repos/Ant3ch/SoundKnob/releases/latest"));
            found = doc.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v');
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { }
        bool newer = Version.TryParse(found, out var a) && Version.TryParse(Application.ProductVersion.Split('+')[0], out var b) && a > b;
        window?.Send(new { t = "update", found, newer });
    }

    object? Best()
    {
        if (cfg.Plays.Count == 0) return null;
        var (url, n) = cfg.Plays.MaxBy(x => x.Value);
        return new { n, l = cfg.P.SelectMany(p => p.urls).FirstOrDefault(e => e.Value == url).Key ?? Path.GetFileNameWithoutExtension(url) };
    }

    void MakeTop()
    {
        if (cfg.P.Any(p => p.top)) return;
        if (cfg.Plays.Count == 0) { Say("Joue d’abord quelques sons avec leurs touches."); return; }
        var made = Sync.Create(cfg, "Les plus joués", new());
        made.top = true;
        Sync.Rank(cfg, Seen);
        Publish();
        window?.Send(new { t = "open", made.id });
        saveSoon.Start();
    }

    void ShareTheme(string name, string text)
    {
        using var pick = new SaveFileDialog { Title = "Partager le thème", Filter = "Thème SoundKnob|*.soundtheme", FileName = string.Concat(name.Split(Path.GetInvalidFileNameChars())) + ".soundtheme" };
        if (pick.ShowDialog(window) != DialogResult.OK) return;
        try { File.WriteAllText(pick.FileName, text); Say("Thème enregistré. Envoie ce fichier à qui tu veux."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say("Impossible d’écrire ce fichier."); }
    }

    /// <summary>Mot d'accueil facultatif : première ligne en titre. Jamais dans le dépôt.</summary>
    string Word()
    {
        try { return new[] { DataFolder, AppContext.BaseDirectory }.Select(d => Path.Combine(d, "mot.txt")).FirstOrDefault(File.Exists) is { } f ? File.ReadAllText(f).Trim() : ""; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return ""; }
    }

    void RestartAsAdmin()
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        foreach (var a in Environment.GetCommandLineArgs().Skip(1).Concat(new[] { "--after", Environment.ProcessId.ToString() })) info.ArgumentList.Add(a);
        store.Save(cfg);
        try { Process.Start(info); }
        catch (System.ComponentModel.Win32Exception) { Say("Windows n’a pas donné l’autorisation."); return; }
        ExitThread();
    }

    /// <summary>Logiciel MSI ouvert ? Il peut redéfinir le knob ; nous ne touchons jamais à l'éclairage, donc rien d'autre ne se croise.</summary>
    static string MsiSoftware()
    {
        var found = "";
        foreach (var p in Process.GetProcesses())
            using (p)
                if (found == "" && new[] { "MSI Center", "MSI.Central", "MSICenter", "Dragon Center", "DragonCenter", "MysticLight", "Mystic Light", "MSI Gaming Gear" }.Any(n => p.ProcessName.StartsWith(n, StringComparison.OrdinalIgnoreCase))) found = p.ProcessName;
        return found;
    }

    /// <summary>Une touche que Soundpad écoute aussi doit lui être cachée, sinon le son partirait deux fois.</summary>
    HashSet<string> Hidden() => cfg.S.block.Where(b => b.Value).Select(b => b.Key).Concat(cfg.P.Where(p => !p.miss).SelectMany(p => p.hk.Values)).ToHashSet();

    internal void OnInput(InputEvent e)
    {
        double now = clock.Elapsed.TotalMilliseconds;
        if (e.Kind is not (InputKind.Notch or InputKind.Volume)) Journal.Add($"{e.Kind} {e.Key}{(e.Kind == InputKind.Mode ? e.Dir : "")}");
        switch (e.Kind)
        {
            case InputKind.Notch: engine.Notch(e.Dir, e.Held, now); break;
            case InputKind.Volume:
                int by = (cfg.S.inv ? -e.Dir : e.Dir) * 4;
                if (WithPad) { soundpad.Nudge(by); break; }
                player.Volume = cfg.S.myVol = Math.Clamp(cfg.S.myVol + by, 0, 100);
                Show(new { t = "vol", v = cfg.S.myVol });
                window?.Send(new { t = "myvol", v = cfg.S.myVol });
                saveSoon.Start();
                break;
            case InputKind.Release: engine.Release(); break;
            case InputKind.Click: engine.Click(now); break;
            case InputKind.Mode: engine.ModeToggled(e.Dir == 1, now); break;
            case InputKind.Key: fromKey = !cfg.S.fn.ContainsKey(e.Key); engine.Key(e.Key); fromKey = false; break;
            case InputKind.Peek: Show(new { t = "peek", on = e.Dir == 1 }); break;
        }
        if (engine.Busy) tick.Start();
        if (e.Kind == InputKind.Notch) window?.Send(new { t = "live", k = "turn" });
    }

    // ---------- sorties du moteur
    public void Show(object message)
    {
        PlaceOverlays();
        foreach (var o in overlays) { o.Reveal(true); o.Send(message); }
    }
    string lastUrl = "";
    bool fromKey;                                    // vraie touche d'un son, pas « au hasard » ni « rejouer »
    public void Play(Profile p, string label)
    {
        if (!p.urls.TryGetValue(label, out var url)) return;
        bool twice = cfg.S.re && fromKey && url == lastUrl;
        lastUrl = url;
        if (twice && player.Current != null) { player.Stop(); return; }
        if (twice && WithPad) { soundpad.IfPlaying(on => ui.Post(_ => { if (on) StopSounds(); else PlayNow(p, label, url); }, null)); return; }
        PlayNow(p, label, url);
    }
    void PlayNow(Profile p, string label, string url)
    {
        bool welcome = window != null && (!cfg.Done || checking); // pendant l'accueil et la vérification, rien ne part dans le micro
        PlaySound(p, url, label, welcome || cfg.S.@out != "mic", !welcome && cfg.S.@out != "speakers");
        window?.Send(new { t = "live", k = "play", label });
        if (welcome) return;
        cfg.Plays[url] = cfg.Plays.GetValueOrDefault(url) + 1;
        if (!saveLater.Enabled) saveLater.Start();
        if (cfg.S.say) Show(new { t = "now", n = label });
    }
    void PlaySound(Profile p, string url, string label, bool speakers, bool mic)
    {
        if (WithPad && !p.add.Contains(url) && (p.own == null || now.Library.Any(s => s.Url == url)))
        {
            player.Stop();
            if (p.own != null) soundpad.PlayFile(url, label, speakers, mic); else soundpad.Play(p.cat, url, label, speakers, mic);
            return;
        }
        if (WithPad) soundpad.Stop();
        if (!speakers && cfg.S.cable == "") { Say("Personne n’entendrait ce son. Choisis où l’envoyer dans Réglages, Sons."); return; }
        player.Play(FindFile(url), label, speakers, mic ? cfg.S.cable : "");
    }

    /// <summary>Le fichier à sa place, ou du même nom dans un autre dossier de sons s'il a été déplacé.</summary>
    string FindFile(string url)
    {
        if (File.Exists(url)) return url;
        var name = Path.GetFileName(url);
        return cfg.P.SelectMany(p => p.urls.Values).Select(Path.GetDirectoryName).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(d => Path.Combine(d ?? "", name)).FirstOrDefault(File.Exists) ?? url;
    }

    /// <summary>Envoie à Soundpad ce qui a été ajouté sans lui. Une seule tentative par ouverture ; un refus laisse le son ici.</summary>
    void Flush()
    {
        if (!CanWrite) return;
        foreach (var p in cfg.P.Where(p => !p.miss && p.add.Count > 0))
        {
            var cat = p.own == null ? p.cat : "";
            var files = p.add.Where(u => File.Exists(u) && sent.Add(cat + "|" + u)).ToList();
            if (files.Count > 0) soundpad.AddSounds(cat, files);
        }
    }

    static readonly string[] Audio = { ".aac", ".flac", ".m4a", ".mp3", ".ogg", ".opus", ".wav", ".wma" };

    /// <summary>Fichiers ou dossiers du PC, vers une soundboard existante ou une nouvelle.</summary>
    void AddPaths(Profile? p, IEnumerable<string> paths, string name = "")
    {
        if (p?.top == true) { Say("« Les plus joués » se remplit toute seule."); return; }
        var list = paths.ToList();
        var files = list.SelectMany(f => Directory.Exists(f) ? Directory.EnumerateFiles(f).Order() : new[] { f }.AsEnumerable())
            .Where(f => Audio.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
        if (files.Count == 0) { Say("Aucun son reconnu. Formats : mp3, wav, ogg, opus, flac, m4a, aac, wma."); return; }
        bool made = p == null;
        if (p == null)
        {
            if (name.Trim() == "" && list.Count == 1 && Directory.Exists(list[0])) name = Path.GetFileName(list[0].TrimEnd('\\'));
            p = Sync.Create(cfg, name, new());
        }
        int n = Sync.AddFiles(p, files).Count;
        Sync.Apply(cfg, Seen);
        Publish();
        if (made) window?.Send(new { t = "open", p.id, fresh = name.Trim() == "" });
        Say(n == 0 ? "Ces sons y sont déjà." : $"{n} son{(n > 1 ? "s ajoutés" : " ajouté")} à « {p.n} ».");
        Flush();
        saveSoon.Start();
    }
    public void ToggleQuiet()
    {
        cfg.S.quiet = !cfg.S.quiet;
        Publish();
        saveSoon.Start();
        Demo();
    }
    bool pinned;
    public void TogglePin()
    {
        if (!pinned && OnKnob.Count == 0) { Show(new { t = "empty" }); return; }
        pinned = !pinned;
        Journal.Add("soundboard " + (pinned ? "affichée" : "rangée"));
        Show(OverlayState());
    }
    object OverlayState() => new { t = "state", cfg.S, P = OnKnob is { Count: > 0 } shown ? shown : new() { Nothing }, act = engine.Act, pin = pinned };
    public void StopSounds() { player.Stop(); if (WithPad) soundpad.Stop(); }
    public void SelectCategory(string category) { if (category != "" && WithPad) soundpad.Select(category); }
    public void SystemMute() => Native.Press(0xAD, true);
    public void SelectorOpen(bool open) => input.Logic.SelectorOpen = open;
    public void ForceRelease() => input.Logic.ForceRelease();
    public void ActiveChanged()
    {
        cfg.Act = engine.Active?.id ?? -1;
        if (!WithPad) player.Warm(cfg.S.@out != "mic", cfg.S.@out != "speakers" ? cfg.S.cable : "");
        Journal.Add($"soundboard : {engine.Active?.n}");
        window?.Send(new { t = "live", k = "ok", id = cfg.Act });
        Keys();
        saveSoon.Start();
    }

    // ---------- fenêtres
    void PlaceOverlays()
    {
        var areas = test?.Areas ?? Areas();
        while (overlays.Count < areas.Count)
        {
            var o = new OverlayWindow(environment, areas[overlays.Count]);
            o.Received += (kind, _) => { if (kind == "idle") o.Reveal(false); else if (kind == "busy") o.Reveal(true); else if (kind == "warm") o.Warm = true; };
            overlays.Add(o);
            o.Send(OverlayState());
        }
        while (overlays.Count > areas.Count) { overlays[^1].Dispose(); overlays.RemoveAt(overlays.Count - 1); }
        for (int k = 0; k < areas.Count; k++) overlays[k].Place(areas[k]);
    }

    List<Rectangle> Areas()
    {
        var front = Native.GetForegroundWindow();
        var game = front == IntPtr.Zero ? Screen.PrimaryScreen! : Screen.FromHandle(front);
        var other = Screen.AllScreens.FirstOrDefault(s => s.DeviceName != game.DeviceName);
        var list = cfg.S.where switch
        {
            "second" => new List<Screen> { other ?? game },
            "deux" when other != null => new() { game, other },
            _ => new() { game },
        };
        return list.Select(s => s.Bounds).ToList();
    }

    int reopened;
    /// <summary>Page restée vide : on refait la fenêtre, deux fois au plus.</summary>
    void Reopen()
    {
        Journal.Add("fenêtre restée vide");
        if (++reopened > 2 || window is not { } old) return;
        bool quiet = old.Quiet;
        old.Close();
        OpenSettings(quiet);
    }

    internal SettingsWindow OpenSettings(bool quiet = false)
    {
        if (window == null)
        {
            window = new SettingsWindow(environment, icon);
            window.Received += OnSettings;
            window.Stuck += Reopen;
            window.Deactivate += (_, _) => input.Logic.Paused = false; // la fenêtre le redemande à son retour
            window.FormClosed += (_, _) => { window = null; input.Logic.Paused = false; checking = false; listen.Stop(); };
            SendSettings();
        }
        if (quiet) { window.Quiet = true; window.StartPosition = FormStartPosition.Manual; window.Location = new Point(-6000, 0); window.Show(); return window; }
        window.Show();
        if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
        window.Activate();
        return window;
    }

    void OnSettings(string kind, JsonElement m)
    {
        switch (kind)
        {
            case "save":
                var s = m.GetProperty("S").Deserialize<Settings>(Json.Options)!;
                var p = m.GetProperty("P").Deserialize<List<Profile>>(Json.Options)!;
                string Contents() => Json.Write(cfg.P.Select(q => new { q.own, q.add }));
                var own = Contents();
                var src = cfg.S.src;
                Sync.Accept(cfg, s, p, s.src == "solo" ? Snapshot.Empty : now);
                player.Volume = s.myVol;
                if (s.src != src)
                {
                    Journal.Add("mode " + s.src);
                    StopSounds();
                    Sync.Apply(cfg, Seen);
                    Flush();
                    own = "";
                }
                else if (s.fill && WithPad)
                {
                    string Keys() => Json.Write(cfg.P.Select(q => new { q.s, q.m }));
                    var before = Keys();
                    Sync.Apply(cfg, now);
                    if (Keys() != before) own = ""; // des touches ont été remplies
                }
                if (Contents() != own) SendSettings();
                Configure();
                PlaceOverlays();
                foreach (var o in overlays) o.Send(OverlayState());
                window?.Send(new { t = "live", k = "act", id = engine.Active?.id ?? -1 });
                saveSoon.Stop(); saveSoon.Start();
                break;
            case "use": engine.Choose(m.GetProperty("id").GetInt32()); break;
            case "move": MoveSound(m); break;
            case "drop" when m.TryGetProperty("game", out _): AddGames(window!.Dropped); break;
            case "drop": AddPaths(cfg.P.FirstOrDefault(x => x.id == m.GetProperty("id").GetInt32()), window!.Dropped); break;
            case "newfiles": if (PickFiles("Nouvelle soundboard") is { Length: > 0 } chosen) AddPaths(null, chosen, m.GetProperty("name").GetString()!); break;
            case "top": MakeTop(); break;
            case "theme": ShareTheme(m.GetProperty("n").GetString()!, m.GetProperty("text").GetString()!); break;
            case "outs": Task.Run(() => { var list = Player.Outputs(); ui.Post(_ => window?.Send(new { t = "outs", list }), null); }); break;
            case "games": SendGames(); break;
            case "pickgame": PickGame(); break;
            case "pickpad": PickPad(); break;
            case "openpad": OpenPad(); break;
            case "forgetgame":
                var key = m.GetProperty("k").GetString()!;
                lock (games) games.Forget(key);
                foreach (var x in cfg.P) x.g.RemoveAll(y => y.Equals(key, StringComparison.OrdinalIgnoreCase));
                Publish();
                SendGames();
                saveSoon.Start();
                break;
            case "update": CheckUpdate(); break;
            case "getupdate": Process.Start(new ProcessStartInfo("https://github.com/Ant3ch/SoundKnob/releases/latest") { UseShellExecute = true }); break;
            case "admin": RestartAsAdmin(); break;
            case "reset":
                cfg.S = new(); cfg.P.Clear();  cfg.Seen.Clear(); cfg.NextId = 0; cfg.Act = -1;
                Sync.Apply(cfg, Seen);
                Publish();
                saveSoon.Start();
                break;
            case "capture": input.Logic.Paused = m.GetProperty("on").GetBoolean(); break;
            case "listen":
                int id = m.GetProperty("id").GetInt32();
                var label = m.GetProperty("label").GetString()!;
                if (cfg.P.FirstOrDefault(x => x.id == id) is { } q && q.urls.TryGetValue(label, out var url)) PlaySound(q, url, label, true, false);
                break;
            case "new":
                var made = Sync.Create(cfg, m.GetProperty("name").GetString()!, m.GetProperty("urls").Deserialize<List<string>>()!);
                Sync.Apply(cfg, Seen);
                Publish();
                window?.Send(new { t = "open", made.id });
                saveSoon.Start();
                if (m.GetProperty("mirror").GetBoolean()) Mirror(made);
                break;
            case "mirror": if (Own(m) is { } copy) Mirror(copy); break;
            case "delete": if (Own(m) is { } gone) { cfg.P.Remove(gone); Publish(); saveSoon.Start(); } break;
            case "add": if (cfg.P.FirstOrDefault(x => x.id == m.GetProperty("id").GetInt32()) is { own: null } board) AddPaths(board, m.GetProperty("urls").Deserialize<List<string>>()!); break;
            case "files": AddFiles(m.GetProperty("id").GetInt32()); break;
            case "startup": Program.AtStartup = m.GetProperty("on").GetBoolean(); break;
            case "checking": checking = m.GetProperty("on").GetBoolean(); listen.Enabled = checking; Journal.Add("vérification " + (checking ? "ouverte" : "fermée")); break;
            case "result": Journal.Add("vérification : " + m.GetProperty("text").GetString()); break;
            case "report": ExportReport(); break;
            case "export": ExportSettings(); break;
            case "import": ImportSettings(); break;
            case "refresh": SendSettings(); break;
            case "done": cfg.Done = m.GetProperty("on").GetBoolean(); saveSoon.Start(); break;
            case "show": Demo(); break;
        }
    }

    /// <summary>Un son glissé d'une soundboard à une autre. Une soundboard personnalisée n'est qu'une liste : Soundpad n'est pas touché.</summary>
    void MoveSound(JsonElement m)
    {
        Profile? Find(string name) => cfg.P.FirstOrDefault(x => x.id == m.GetProperty(name).GetInt32());
        var label = m.GetProperty("label").GetString()!;
        if (Find("from") is not { } from || Find("to") is not { } to || from == to || to.top || !from.urls.TryGetValue(label, out var url)) return;
        bool ours = from.own != null || from.add.Contains(url), local = from.add.Contains(url); // ours : rien à retirer dans Soundpad
        bool copy = m.GetProperty("copy").GetBoolean() || !ours && (to.own != null || !CanWrite);
        void Done()
        {
            var rest = Seen; // retiré d'ici avant de relire, sinon il compterait comme un son de Soundpad
            if (local || to.own == null && !CanWrite) Sync.AddFiles(to, new[] { url });
            else if (to.own != null && !to.own.Contains(url)) to.own = to.own.Append(url).ToList();
            if (!copy) Sync.Remove(cfg, from, url, rest);
            Sync.Apply(cfg, rest);
            Publish();
            Flush();
            saveSoon.Start();
            Say(copy ? $"Ajouté à « {to.n} »." : $"Déplacé dans « {to.n} ».");
        }
        if (to.own != null || !CanWrite || local) Done();
        else soundpad.Move(copy || from.own != null ? "" : from.cat, to.cat, url, label, ok => { if (ok) ui.Post(_ => Done(), null); });
    }

    Profile? Own(JsonElement m) => cfg.P.FirstOrDefault(x => x.own != null && x.id == m.GetProperty("id").GetInt32());

    /// <summary>Copie une soundboard personnalisée dans Soundpad. Elle ne change de nature que si tout a réussi.</summary>
    void Mirror(Profile p)
    {
        if (!cfg.Seen.Contains(p.n)) cfg.Seen.Add(p.n);
        soundpad.Create(p.n, p.own!.ToList(), ok => ui.Post(_ =>
        {
            if (ok && p.own != null) Sync.Link(cfg, p);
            Sync.Apply(cfg, Seen);
            Publish();
            saveSoon.Start();
        }, null));
    }

    const string FileFilter = "Réglages SoundKnob|*.soundknob";

    void ExportSettings()
    {
        using var pick = new SaveFileDialog { Title = "Exporter les réglages", Filter = FileFilter, FileName = $"SoundKnob {DateTime.Now:yyyy-MM-dd}.soundknob" };
        if (pick.ShowDialog(window) != DialogResult.OK) return;
        try { Store.Export(pick.FileName, cfg); Say("Réglages exportés."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say("Impossible d’écrire ce fichier."); }
    }

    /// <summary>Journal et réglages dans un seul fichier, à envoyer en cas de problème.</summary>
    void ExportReport()
    {
        using var pick = new SaveFileDialog { Title = "Enregistrer le diagnostic", Filter = "Fichier zip|*.zip", FileName = $"Diagnostic SoundKnob {DateTime.Now:yyyy-MM-dd HH-mm}.zip" };
        if (pick.ShowDialog(window) != DialogResult.OK) return;
        try { Report(pick.FileName); Say("Diagnostic enregistré. Envoie ce fichier."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say("Impossible d’écrire ce fichier."); }
    }

    internal void Report(string path)
    {
        store.Save(cfg);
        using var zip = new System.IO.Compression.ZipArchive(File.Create(path), System.IO.Compression.ZipArchiveMode.Create);
        foreach (var name in new[] { "journal.txt", "journal-ancien.txt", "reglages.json" })
        {
            var file = Path.Combine(DataFolder, name);
            if (!File.Exists(file)) continue;
            using var from = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var to = zip.CreateEntry(name).Open();
            from.CopyTo(to);
        }
    }

    void ImportSettings()
    {
        using var pick = new OpenFileDialog { Title = "Importer des réglages", Filter = FileFilter };
        if (pick.ShowDialog(window) == DialogResult.OK) Import(pick.FileName);
    }

    internal bool Import(string path)
    {
        if (Store.Import(path) is not { } c) { Say("Ce fichier ne contient pas de réglages SoundKnob."); return false; }
        try { Directory.CreateDirectory(DataFolder); Store.Export(Path.Combine(DataFolder, "avant-import.soundknob"), cfg); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Say("Import annulé : la copie de sécurité a échoué."); return false; }
        c.Done = true;
        cfg = c;
        if (soundpad.IsLinked) Sync.Apply(cfg, Seen);
        player.Volume = cfg.S.myVol;
        Publish();
        saveSoon.Start();
        Say("Réglages importés. Les anciens sont gardés dans « donnees ».");
        return true;
    }

    void Say(string text) => window?.Send(new { t = "say", text });

    void AddFiles(int id)
    {
        if (cfg.P.FirstOrDefault(x => x.id == id) is { } p && PickFiles("Ajouter des sons à " + p.n) is { Length: > 0 } files) AddPaths(p, files);
    }

    string[] PickFiles(string title)
    {
        using var pick = new OpenFileDialog { Multiselect = true, Title = title, Filter = "Sons|" + string.Join(';', Audio.Select(x => "*" + x)) };
        return pick.ShowDialog(window) == DialogResult.OK ? pick.FileNames : Array.Empty<string>();
    }

    /// <summary>« Voir sur l'écran » : montre le vrai affichage deux secondes.</summary>
    async void Demo()
    {
        if (engine.Open) return;
        Show(new { t = "turn", sel = engine.Act, dir = 1, turn = engine.Act, acc = 0, held = true });
        await Task.Delay(1400);
        if (!engine.Open) Show(new { t = "cancel", sel = engine.Act, turn = engine.Act });
    }

    internal IReadOnlyList<OverlayWindow> Overlays => overlays;
    internal Config Config => cfg;
    internal Engine Engine => engine;
    internal bool Linked => soundpad.IsLinked;
    internal Player Player => player;
    internal void Republish() => Publish();

    static Icon LoadIcon(int size)
    {
        using var file = typeof(App).Assembly.GetManifestResourceStream("SoundKnob.ico")!;
        return new Icon(file, size, size);
    }

    protected override void ExitThreadCore()
    {
        tray.Visible = false;
        Journal.Add("arrêt");
        waker.Unregister(null);
        front.Dispose();
        if (saveSoon.Enabled || saveLater.Enabled) store.Save(cfg);
        input.Dispose();
        soundpad.Dispose();
        player.Dispose();
        foreach (var o in overlays) o.Dispose();
        window?.Dispose();
        base.ExitThreadCore();
    }
}
