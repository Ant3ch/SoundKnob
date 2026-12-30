using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.Json;

namespace SoundKnob;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        string? Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        var data = Arg("--data") ?? DataFolder();
        var id = "SoundKnob-" + (Arg("--data") is { } d ? d.GetHashCode(StringComparison.OrdinalIgnoreCase).ToString() : Environment.UserName);
        if (int.TryParse(Arg("--after"), out var old)) // relancé en administrateur : on attend que l'autre soit fermé
            try { using var before = Process.GetProcessById(old); before.WaitForExit(10000); } catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        EventWaitHandle wake;
        bool first;
        try { wake = new EventWaitHandle(false, EventResetMode.AutoReset, id, out first); }
        catch (UnauthorizedAccessException)
        {
            MessageBox.Show("SoundKnob est déjà ouvert en administrateur. Son icône rouge est près de l’horloge.", "SoundKnob");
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
    readonly InputThread input;
    readonly Task<CoreWebView2Environment> environment;
    readonly SynchronizationContext ui;
    readonly NotifyIcon tray = new();
    readonly System.Windows.Forms.Timer tick = new() { Interval = 15 }, saveSoon = new() { Interval = 400 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly List<OverlayWindow> overlays = new();
    readonly RegisteredWaitHandle waker;
    readonly TestRun? test;
    readonly Icon icon = MakeIcon();
    readonly Foreground front = new();
    string admin = "";                               // jeu en administrateur : Windows nous cache alors le knob et les touches
    string gameDone = "";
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
        cfg = store.Load();
        engine = new Engine(this);
        // L'affichage en jeu n'a jamais le focus : sans ces options, Chromium le ralentit et il apparaît en retard.
        environment = CoreWebView2Environment.CreateAsync(null, Path.Combine(data, Environment.IsPrivilegedProcess ? "affichage-admin" : "affichage"), new CoreWebView2EnvironmentOptions(
            "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-background-timer-throttling --disable-features=CalculateNativeWinOcclusion"));
        input = new InputThread(e => ui.Post(_ => OnInput(e), null));

        soundpad.Linked += v => ui.Post(_ => { Journal.Add(v ? "Soundpad relié" : "Soundpad fermé"); status = ""; Publish(); }, null);
        soundpad.Changed += list => ui.Post(_ => { Journal.Add($"Soundpad : {list.Cats.Count} catégories, {list.Library.Count} sons{(list.Trial ? ", essai" : "")}"); now = list; Sync.Apply(cfg, now); Publish(); saveSoon.Start(); }, null);
        soundpad.Failed += text => ui.Post(_ => { Journal.Add("Soundpad : " + text); status = text; window?.Send(new { t = "say", text }); }, null);
        soundpad.VolumeSet += v => ui.Post(_ => Show(new { t = "vol", v }), null);
        front.Changed += OnFront;
        tick.Tick += (_, _) => { engine.Tick(clock.Elapsed.TotalMilliseconds); if (!engine.Busy) tick.Stop(); };
        saveSoon.Tick += (_, _) => { saveSoon.Stop(); store.Save(cfg); };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Ouvrir", null, (_, _) => OpenSettings());
        var pause = new ToolStripMenuItem("Pause") { CheckOnClick = true };
        pause.CheckedChanged += (_, _) => { paused = pause.Checked; Configure(); };
        menu.Items.Add(pause);
        var quiet = new ToolStripMenuItem("Mode discret", null, (_, _) => ToggleQuiet());
        menu.Items.Add(quiet);
        menu.Opening += (_, _) => quiet.Checked = cfg.S.quiet;
        menu.Items.Add("Quitter", null, (_, _) => ExitThread());
        tray.Icon = icon;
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
    List<Profile> OnKnob => cfg.P.Where(p => !p.off && !p.miss).ToList();

    void Publish()
    {
        Configure();
        PlaceOverlays();
        var shown = OnKnob;
        foreach (var o in overlays) o.Send(new { t = "state", cfg.S, P = shown.Count > 0 ? shown : new() { Nothing }, act = engine.Act });
        SendSettings();
    }

    void SendSettings()
    {
        if (window == null) return;
        var all = cfg.P.Where(p => !p.miss).ToList();
        window.Send(new
        {
            t = "state", cfg.S, P = all.Count > 0 ? all : new() { Nothing }, act = Math.Max(0, all.FindIndex(p => p.id == engine.Active?.id)),
            lib = now.Library.Select(s => new[] { s.Url, s.Label }), trial = now.Trial,
            hot = now.Cats.ToDictionary(c => c.Name, c => c.Sounds.Where(s => s.Hot != "" && s.Pad == "").ToDictionary(s => s.Label, s => s.Hot)),
            done = cfg.Done, startup = Program.AtStartup, msi = MsiSoftware(), admin, word = Word(), version = Application.ProductVersion.Split('+')[0], knob = input.Present, linked = soundpad.IsLinked, status = input.Error ?? status, screens = Screen.AllScreens.Length,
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
        var name = a.Elevated && !Environment.IsPrivilegedProcess && a.Full ? a.Name : "";
        if (name != "" && name != admin)
        {
            admin = name;
            Journal.Add("programme en administrateur devant");
            SendSettings();
            Show(new { t = "note", a = $"« {name} » peut bloquer le knob", b = "Il tourne en administrateur. Va dans SoundKnob, Réglages, Application." });
        }
        // Une seule fois par lancement du jeu : ensuite, le choix fait au knob est respecté.
        if (OnKnob.FirstOrDefault(p => p.g.Contains(a.Name, StringComparer.OrdinalIgnoreCase)) is not { } board || gameDone == $"{a.Name.ToLowerInvariant()} {a.Pid}") return;
        if (engine.Open || paused) { front.Again(); return; }
        gameDone = $"{a.Name.ToLowerInvariant()} {a.Pid}";
        if (engine.Active?.id != board.id) engine.Choose(board.id);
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
                if (soundpad.IsLinked) soundpad.Nudge((cfg.S.inv ? -e.Dir : e.Dir) * 4);
                else Show(new { t = "note", a = "Soundpad est fermé", b = "Ouvre-le pour régler le volume des sons." });
                break;
            case InputKind.Release: engine.Release(); break;
            case InputKind.Click: engine.Click(now); break;
            case InputKind.Mode: engine.ModeToggled(e.Dir == 1); break;
            case InputKind.Key: engine.Key(e.Key); break;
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
    public void Play(Profile p, string label)
    {
        if (!p.urls.TryGetValue(label, out var url)) return;
        bool welcome = window != null && (!cfg.Done || checking); // pendant l'accueil et la vérification, rien ne part dans le micro
        PlaySound(p, url, label, welcome || cfg.S.@out != "mic", !welcome && cfg.S.@out != "speakers");
        window?.Send(new { t = "live", k = "play", label });
    }
    void PlaySound(Profile p, string url, string label, bool speakers, bool mic)
    {
        if (p.own != null) soundpad.PlayFile(url, label, speakers, mic); else soundpad.Play(p.cat, url, label, speakers, mic);
    }
    public void ToggleQuiet()
    {
        cfg.S.quiet = !cfg.S.quiet;
        Publish();
        saveSoon.Start();
        Demo();
    }
    public void StopSounds() => soundpad.Stop();
    public void SelectCategory(string category) { if (category != "") soundpad.Select(category); }
    public void SystemMute() => Native.Press(0xAD, true);
    public void SelectorOpen(bool open) => input.Logic.SelectorOpen = open;
    public void ForceRelease() => input.Logic.ForceRelease();
    public void ActiveChanged()
    {
        cfg.Act = engine.Active?.id ?? -1;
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
            var shown = OnKnob;
            o.Send(new { t = "state", cfg.S, P = shown.Count > 0 ? shown : new() { Nothing }, act = engine.Act });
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

    internal SettingsWindow OpenSettings(bool quiet = false)
    {
        if (window == null)
        {
            window = new SettingsWindow(environment, icon);
            window.Received += OnSettings;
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
                string Contents() => Json.Write(cfg.P.Select(q => q.own));
                var own = Contents();
                Sync.Accept(cfg, s, p, now);
                if (s.fill && soundpad.IsLinked)
                {
                    string Keys() => Json.Write(cfg.P.Select(q => new { q.s, q.m }));
                    var before = Keys();
                    Sync.Apply(cfg, now);
                    if (Keys() != before) own = ""; // des touches ont été remplies
                }
                if (Contents() != own) SendSettings();
                Configure();
                PlaceOverlays();
                foreach (var o in overlays) o.Send(new { t = "state", cfg.S, P = OnKnob is { Count: > 0 } k ? k : new() { Nothing }, act = engine.Act });
                window?.Send(new { t = "live", k = "act", id = engine.Active?.id ?? -1 });
                saveSoon.Stop(); saveSoon.Start();
                break;
            case "use": engine.Choose(m.GetProperty("id").GetInt32()); break;
            case "move": MoveSound(m); break;
            case "apps": window?.Send(new { t = "apps", list = Foreground.Windows().Select(a => new { n = a.Name, w = a.Title }) }); break;
            case "admin": RestartAsAdmin(); break;
            case "reset":
                cfg.S = new(); cfg.P.Clear();  cfg.Seen.Clear(); cfg.NextId = 0; cfg.Act = -1;
                Sync.Apply(cfg, now);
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
                Sync.Apply(cfg, now);
                Publish();
                window?.Send(new { t = "open", made.id });
                saveSoon.Start();
                if (m.GetProperty("mirror").GetBoolean()) Mirror(made);
                break;
            case "mirror": if (Own(m) is { } copy) Mirror(copy); break;
            case "delete": if (Own(m) is { } gone) { cfg.P.Remove(gone); Publish(); saveSoon.Start(); } break;
            case "add": if (cfg.P.FirstOrDefault(x => x.id == m.GetProperty("id").GetInt32()) is { own: null } board) soundpad.AddSounds(board.cat, m.GetProperty("urls").Deserialize<List<string>>()!); break;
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
        if (Find("from") is not { } from || Find("to") is not { } to || from == to || !from.urls.TryGetValue(label, out var url)) return;
        bool copy = m.GetProperty("copy").GetBoolean() || to.own != null && from.own == null;
        void Done()
        {
            if (!copy && from.own != null) from.own = from.own.Where(u => u != url).ToList();
            if (to.own != null && !to.own.Contains(url)) to.own = to.own.Append(url).ToList();
            Sync.Apply(cfg, now);
            Publish();
            saveSoon.Start();
            Say(copy ? $"Ajouté à « {to.n} »." : $"Déplacé dans « {to.n} ».");
        }
        if (to.own != null) Done();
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
            Sync.Apply(cfg, now);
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
        if (soundpad.IsLinked) Sync.Apply(cfg, now);
        Publish();
        saveSoon.Start();
        Say("Réglages importés. Les anciens sont gardés dans « donnees ».");
        return true;
    }

    void Say(string text) => window?.Send(new { t = "say", text });

    void AddFiles(int id)
    {
        if (cfg.P.FirstOrDefault(x => x.id == id) is not { } p || window == null) return;
        using var pick = new OpenFileDialog { Multiselect = true, Title = "Ajouter des sons à " + p.n, Filter = "Sons|*.aac;*.flac;*.m4a;*.mp3;*.ogg;*.opus;*.wav;*.wma" };
        if (pick.ShowDialog(window) != DialogResult.OK) return;
        soundpad.AddSounds(p.own == null ? p.cat : "", pick.FileNames);
        p.own?.AddRange(pick.FileNames.Except(p.own));
        saveSoon.Start();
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
    internal void Republish() => Publish();

    static Icon MakeIcon()
    {
        using var b = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var red = new SolidBrush(Color.FromArgb(220, 38, 56));
            g.FillEllipse(red, 1, 1, 30, 30);
            using var pen = new Pen(Color.White, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, 16, 6, 16, 15);
        }
        return Icon.FromHandle(b.GetHicon());
    }

    protected override void ExitThreadCore()
    {
        tray.Visible = false;
        Journal.Add("arrêt");
        waker.Unregister(null);
        front.Dispose();
        if (saveSoon.Enabled) store.Save(cfg);
        input.Dispose();
        soundpad.Dispose();
        foreach (var o in overlays) o.Dispose();
        window?.Dispose();
        base.ExitThreadCore();
    }
}
