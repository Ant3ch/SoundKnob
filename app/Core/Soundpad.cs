using System.IO.Pipes;
using System.Text;
using System.Threading.Channels;
using System.Xml.Linq;

namespace SoundKnob;

/// <param name="Pad">Touche du pavé que Soundpad lui donne déjà, sinon vide.</param>
/// <param name="Hot">Raccourci Soundpad lisible, sinon vide.</param>
public sealed record Sound(int Index, string Label, string Url, string Pad = "", string Hot = "");
public sealed record Category(int Index, string Name, IReadOnlyList<Sound> Sounds, string Icon = "", string Up = "")
{
    /// <summary>Lit la réponse de GetCategories/GetCategory. Les noms en double reçoivent « (2) », ou le nom de leur catégorie parente. Up : la catégorie qui la contient.</summary>
    public static List<Category> Parse(string xml)
    {
        var used = new HashSet<string>();
        var result = new List<Category>();
        static string Raw(XElement c) => ((string?)c.Attribute("name"))?.Trim() is { Length: > 0 } n ? n : "Sans nom";
        // type 1 = « Tous les sons »
        var all = XDocument.Parse(xml.Trim('\0', ' ', '\r', '\n')).Descendants("Category").Where(c => (string?)c.Attribute("type") != "1").ToList();
        var names = new Dictionary<XElement, string>();
        foreach (var c in all)
        {
            var up = c.Parent != null ? names.GetValueOrDefault(c.Parent, "") : "";
            bool twice = up != "" && all.Count(x => Raw(x) == Raw(c)) > 1;
            names[c] = Unique(twice ? $"{up} / {Raw(c)}" : Raw(c), used);
            result.Add(new Category((int?)c.Attribute("index") ?? 0, names[c], Read(c), (string?)c.Attribute("icon") ?? "", up));
        }
        return result;
    }

    /// <summary>Lit la réponse de GetSoundlist : tous les sons, rangés ou non.</summary>
    public static List<Sound> ParseLibrary(string xml) => Read(XDocument.Parse(xml.Trim('\0', ' ', '\r', '\n')).Root!);

    static List<Sound> Read(XElement parent)
    {
        var labels = new HashSet<string>();
        return parent.Elements("Sound").Select(s =>
        {
            var url = (string?)s.Attribute("url") ?? "";
            var title = ((string?)s.Attribute("title"))?.Trim();
            if (string.IsNullOrEmpty(title)) title = Path.GetFileNameWithoutExtension(url);
            var (pad, hot) = Hotkey(s);
            return new Sound((int?)s.Attribute("index") ?? 0, Unique(title, labels), url, pad, hot);
        }).ToList();
    }

    public static string Unique(string name, HashSet<string> used)
    {
        var n = name;
        for (int k = 2; !used.Add(n); k++) n = $"{name} ({k})";
        return n;
    }

    /// <summary>
    /// Raccourci d'un son. Les noms d'attributs diffèrent entre la liaison directe et le fichier, et le code est
    /// celui de Windows ou celui de la bibliothèque graphique de Soundpad (wxWidgets).
    /// </summary>
    static (string Pad, string Hot) Hotkey(XElement s)
    {
        int Number(params string[] names) => names.Select(n => int.TryParse((string?)s.Attribute(n), out var v) ? v : 0).FirstOrDefault(v => v != 0);
        int key = Number("hotkeyKey", "key", "keyCode"), mods = Number("hotkeyKeyModifiers", "keyModifiers");
        var text = ((string?)s.Attribute("hotkey"))?.Trim() ?? "";
        if (key == 0) return ("", text);
        var pad = key switch
        {
            >= 0x60 and <= 0x69 => (key - 0x60).ToString(),
            >= 324 and <= 333 => (key - 324).ToString(),
            0x6A or 387 => "*", 0x6B or 388 => "+", 0x6D or 390 => "-", 0x6E or 391 => ".", 0x6F or 392 => "/", 370 => "e",
            _ => "",
        };
        if (text == "")
        {
            var name = pad != "" ? "Pavé " + pad : key switch
            {
                >= 0x70 and <= 0x87 => "F" + (key - 0x6F),
                >= 340 and <= 363 => "F" + (key - 339),
                >= '0' and <= '9' or >= 'A' and <= 'Z' => ((char)key).ToString(),
                _ => "touche " + key,
            };
            text = ((mods & 2) != 0 ? "Ctrl+" : "") + ((mods & 1) != 0 ? "Alt+" : "") + ((mods & 4) != 0 ? "Maj+" : "") + name;
        }
        return (mods == 0 ? pad : "", text);
    }
}

/// <summary>Contenu de Soundpad à un instant donné.</summary>
public sealed record Snapshot(IReadOnlyList<Category> Cats, IReadOnlyList<Sound> Library, bool Trial)
{
    public static readonly Snapshot Empty = new(new List<Category>(), new List<Sound>(), true);
}

/// <summary>Canal local de Soundpad. Une seule commande à la fois, sur un fil dédié ; se reconnecte tout seul.</summary>
public sealed class SoundpadClient : IDisposable
{
    readonly Channel<Func<Task>> jobs = Channel.CreateUnbounded<Func<Task>>();
    readonly CancellationTokenSource stop = new();
    readonly string pipeName;
    readonly double pollMs;
    NamedPipeClientStream? pipe;
    string lastXml = "", lastShape = "";
    List<Category> cats = new();
    List<Sound> library = new();
    bool trial = true;

    public event Action<bool>? Linked;               // connexion établie ou perdue
    public event Action<Snapshot>? Changed;          // contenu modifié
    public event Action<string>? Failed;             // message lisible
    public event Action<int>? VolumeSet;             // volume des sons, 0 à 100
    public bool IsLinked { get; private set; }
    int nudge;

    public SoundpadClient(string pipeName = "sp_remote_control", double pollMs = 1500)
    {
        this.pipeName = pipeName;
        this.pollMs = pollMs;
    }

    public void Start() => Task.Run(Loop);

    async Task Loop()
    {
        var next = 0L;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var wait = (int)Math.Max(0, next - Environment.TickCount64);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                limit.CancelAfter(wait);
                Func<Task>? job = null;
                try { job = await jobs.Reader.ReadAsync(limit.Token); } catch (OperationCanceledException) { }
                if (stop.IsCancellationRequested) break;
                if (job != null) await job();
                else { next = Environment.TickCount64 + (long)pollMs; await Refresh(); }
            }
            catch (Exception e) when (e is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException or InvalidOperationException or System.Xml.XmlException)
            {
                Drop();
            }
        }
    }

    void Drop()
    {
        pipe?.Dispose();
        pipe = null;
        if (!IsLinked) return;
        IsLinked = false;
        lastXml = "";
        Linked?.Invoke(false);
    }

    async Task<string> Ask(string command)
    {
        if (pipe is not { IsConnected: true })
        {
            pipe?.Dispose();
            pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(150, stop.Token);
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        limit.CancelAfter(3000);
        await pipe.WriteAsync(Encoding.UTF8.GetBytes(command), limit.Token);
        await pipe.FlushAsync(limit.Token);
        using var all = new MemoryStream();
        var buffer = new byte[65536];
        while (true)
        {
            int n = await pipe.ReadAsync(buffer, limit.Token);
            if (n == 0) throw new IOException("Soundpad a fermé le canal.");
            all.Write(buffer, 0, n);
            var text = Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length).TrimEnd('\0', '\r', '\n', ' ');
            if (!text.StartsWith("<?xml") || text.EndsWith("</Categories>") || text.EndsWith("<Categories/>") || text.EndsWith("</Soundlist>") || text.EndsWith("<Soundlist/>")) return text;
        }
    }

    async Task Refresh()
    {
        // Sans les icônes, plus lourdes : elles ne sont relues que si quelque chose a changé.
        var xml = await Ask("GetCategories(true, false)");
        if (!IsLinked) { IsLinked = true; Linked?.Invoke(true); }
        if (!xml.StartsWith("<?xml")) return;
        var seen = xml + await Ask("GetSoundFileCount()");
        if (seen == lastXml) return;
        var icons = Category.Parse(await Ask("GetCategories(false, true)")).ToDictionary(c => c.Name, c => c.Icon);
        cats = Category.Parse(xml).Select(c => c with { Icon = icons.GetValueOrDefault(c.Name, "") }).ToList();
        library = Category.ParseLibrary(await Ask("GetSoundlist()"));
        trial = await Ask("IsTrial()") == "1";
        lastXml = seen;
        // Soundpad note aussi chaque lecture : on ne signale que ce qui change vraiment.
        var shape = string.Join('\n', cats.Select(c => c.Name + "\t" + c.Up + "\t" + c.Icon.GetHashCode() + "\t" + string.Join('\t', c.Sounds.Select(s => s.Label + "|" + s.Url + "|" + s.Pad + "|" + s.Hot)))) + "\n\n" + string.Join('\t', library.Select(s => s.Label + "|" + s.Url)) + trial;
        if (shape == lastShape) return;
        lastShape = shape;
        Changed?.Invoke(new Snapshot(cats, library, trial));
    }

    /// <summary>Joue un son repéré par son fichier : le numéro est relu juste avant, il change quand la liste est triée.</summary>
    public void Play(string category, string url, string label, bool speakers, bool mic) => jobs.Writer.TryWrite(async () =>
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var c = cats.FirstOrDefault(x => x.Name == category);
            if (c != null)
            {
                var xml = await Ask($"GetCategory({c.Index}, true, false)");
                var now = xml.StartsWith("<?xml") ? Category.Parse(xml).FirstOrDefault() : null;
                bool same = now != null && (now.Name == category || category.StartsWith(now.Name + " (") || category.EndsWith(" / " + now.Name));
                var s = same ? now!.Sounds.FirstOrDefault(x => x.Url == url && x.Label == label) ?? now.Sounds.FirstOrDefault(x => x.Url == url) : null;
                if (s != null)
                {
                    // Soundpad attend la place du son dans la catégorie, pas son numéro, qui compte toute la bibliothèque.
                    var answer = await Ask($"DoPlaySoundFromCategory({c.Index}, {now!.Sounds.ToList().IndexOf(s) + 1}, {Text(speakers)}, {Text(mic)})");
                    if (!answer.StartsWith("R-200")) Failed?.Invoke("Soundpad a refusé de jouer ce son : " + answer);
                    return;
                }
            }
            lastXml = "";
            await Refresh();
        }
        Failed?.Invoke($"Son introuvable dans Soundpad : {label}");
    });

    /// <summary>Joue un son d'une soundboard personnalisée, quelle que soit sa catégorie.</summary>
    public void PlayFile(string url, string label, bool speakers, bool mic) => jobs.Writer.TryWrite(async () =>
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (library.FirstOrDefault(x => x.Url == url) is { } s)
            {
                var xml = await Ask($"GetSoundlist({s.Index},{s.Index})");
                if (xml.StartsWith("<?xml") && Category.ParseLibrary(xml).FirstOrDefault()?.Url == url)
                {
                    var answer = await Ask($"DoPlaySound({s.Index}, {Text(speakers)}, {Text(mic)})");
                    if (!answer.StartsWith("R-200")) Failed?.Invoke("Soundpad a refusé de jouer ce son : " + answer);
                    return;
                }
            }
            lastXml = lastShape = "";
            await Refresh();
        }
        Failed?.Invoke($"Son introuvable dans Soundpad : {label}");
    });

    /// <summary>Crée une catégorie avec ces sons. Répond vrai seulement si tout y est.</summary>
    public void Create(string name, IReadOnlyList<string> urls, Action<bool> done) => jobs.Writer.TryWrite(async () =>
    {
        bool ok = false;
        name = name.Replace("\"", "");
        try
        {
            if ((await Ask($"DoAddCategory(\"{name}\", -1)")).StartsWith("R-200"))
            {
                await Refresh();
                ok = await Add(name, urls);
            }
        }
        finally { done(ok); }
        if (!ok) Failed?.Invoke("Soundpad n’a pas pu créer toute la catégorie.");
    });

    /// <summary>Ajoute des sons à une catégorie, ou à la bibliothèque si elle est vide.</summary>
    public void AddSounds(string category, IReadOnlyList<string> urls) => jobs.Writer.TryWrite(async () =>
    {
        if (!await Add(category, urls)) Failed?.Invoke(trial ? "La version d’essai de Soundpad refuse l’ajout de sons." : "Soundpad a refusé un des sons.");
        await Refresh();
    });

    async Task<bool> Add(string category, IReadOnlyList<string> urls)
    {
        bool ok = true;
        var c = cats.FirstOrDefault(x => x.Name == category);
        if (category != "" && c == null) return urls.Count == 0;
        int at = (c?.Sounds.Count ?? 0) + 1;
        foreach (var url in urls)
        {
            if (c?.Sounds.Any(s => s.Url == url) == true) continue;
            var answer = c == null ? await Ask($"DoAddSound(\"{url}\")") : await Ask($"DoAddSound(\"{url}\", {c.Index}, {at})");
            if (answer.StartsWith("R-200")) at++; else ok = false;
        }
        return ok;
    }

    /// <summary>
    /// Copie un son dans une autre catégorie puis, si « from » est donné, le retire de la première.
    /// Soundpad ne sait retirer que « la sélection » : tout est relu après, et annulé si autre chose a bougé.
    /// </summary>
    public void Move(string from, string to, string url, string label, Action<bool>? done = null) => jobs.Writer.TryWrite(async () =>
    {
        bool ok = false;
        string? problem = "Soundpad n’a pas répondu. Vérifie où se trouve le son.";
        try
        {
            await Reread();
            if (trial) { problem = "La version d’essai de Soundpad ne permet pas de déplacer un son."; return; }
            if (!await Add(to, new[] { url })) { problem = "Soundpad a refusé ce son."; return; }
            await Reread();
            if (cats.FirstOrDefault(c => c.Name == to)?.Sounds.Any(s => s.Url == url) != true) { problem = "Soundpad a refusé ce son."; return; }
            if (from == "") { ok = true; return; }
            var source = cats.FirstOrDefault(c => c.Name == from);
            var row = source?.Sounds.FirstOrDefault(s => s.Url == url && s.Label == label);
            if (source == null || row == null) { ok = true; return; } // déjà parti
            problem = $"Son copié, mais Soundpad n’a pas voulu le retirer de « {from} ».";
            string before = Contents(), wanted = Contents(source, row);
            if (!(await Ask($"DoSelectCategory({source.Index})")).StartsWith("R-200") || !(await Ask($"DoSelectIndex({source.Sounds.ToList().IndexOf(row) + 1})")).StartsWith("R-200")) return;
            var answer = await Ask("DoRemoveSelectedEntries(false)");
            var state = before;
            for (int k = 0; k < 10 && state == before && answer.StartsWith("R-200"); k++) { await Task.Delay(100, stop.Token); await Reread(); state = Contents(); }
            if (state == wanted) { ok = true; return; }
            if (state == before) return;
            await Ask("DoUndo()");
            for (int k = 0; k < 10 && state != before; k++) { await Task.Delay(100, stop.Token); await Reread(); state = Contents(); }
            problem = state == before ? "Son copié. Le retrait a été annulé, car il aurait touché d’autres sons." : "Vérifie ta liste dans Soundpad : le retrait a touché d’autres sons (Édition > Annuler).";
        }
        finally
        {
            if (!ok) Failed?.Invoke(problem!);
            done?.Invoke(ok);
        }
    });

    async Task Reread() { lastXml = ""; await Refresh(); }

    /// <summary>Tout le contenu de Soundpad, sans tenir compte de l'ordre ; « moins » ce son dans cette catégorie.</summary>
    string Contents(Category? minus = null, Sound? sound = null) =>
        string.Join('\n', cats.Select(c => c.Name + "\t" + string.Join('\t', c.Sounds.Where(s => c != minus || s != sound).Select(s => s.Url).Order(StringComparer.Ordinal)))) + "\n\n" + string.Join('\t', library.Select(s => s.Url).Order(StringComparer.Ordinal));

    /// <summary>Monte ou baisse le volume d'écoute. Les crans arrivés entre-temps partent ensemble.</summary>
    public void Nudge(int by)
    {
        Interlocked.Add(ref nudge, by);
        jobs.Writer.TryWrite(async () =>
        {
            int d = Interlocked.Exchange(ref nudge, 0);
            if (d == 0) return;
            if (!int.TryParse(await Ask("GetVolume()"), out var v)) { Failed?.Invoke("Soundpad n’a pas donné son volume."); return; }
            int to = Math.Clamp(v + d, 0, 100);
            if (to != v && !(await Ask($"SetVolume({to})")).StartsWith("R-200")) { Failed?.Invoke("Soundpad a refusé de changer le volume."); return; }
            VolumeSet?.Invoke(to);
        });
    }

    /// <summary>Demande si un son est en train de jouer. Sans réponse : non.</summary>
    public void IfPlaying(Action<bool> then) => jobs.Writer.TryWrite(async () =>
    {
        var state = "";
        try { state = await Ask("GetPlayStatus()"); } finally { then(state == "PLAYING"); }
    });

    public void Stop() => jobs.Writer.TryWrite(async () => await Ask("DoStopSound()"));

    public void Select(string category) => jobs.Writer.TryWrite(async () =>
    {
        var c = cats.FirstOrDefault(x => x.Name == category);
        if (c != null) await Ask($"DoSelectCategory({c.Index})");
    });

    static string Text(bool b) => b ? "true" : "false";
    public void Dispose() { stop.Cancel(); pipe?.Dispose(); }
}
