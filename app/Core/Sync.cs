namespace SoundKnob;

/// <summary>Aligne les profils sur les catégories de Soundpad sans perdre les réglages.</summary>
public static class Sync
{
    static readonly string[] Icons = { "star", "face", "cup", "rain", "paw", "ghost", "note", "talk" };
    static readonly string[] Colors = { "#f2c21a", "#ff7a33", "#38c172", "#4a9dff", "#16bfae", "#a27bff", "#ff66a8", "#f04a42" };

    /// <summary>Au-delà, rien n'est mis d'office sur le knob : l'accueil fait choisir.</summary>
    public const int FirstImport = 8;

    public static void Apply(Config cfg, Snapshot now)
    {
        if (ReferenceEquals(now, Snapshot.Empty)) // Soundpad jamais vu, ou mis de côté : on garde ce qu'on sait
        {
            foreach (var p in cfg.P) Update(p, p.own != null ? Custom(cfg, p, now.Library) : Known(p), cfg.S);
            return;
        }
        var cats = now.Cats;
        bool first = cfg.Seen.Count == 0;
        bool hadKeys = cfg.P.Any(p => p.hk.Count > 0);
        FollowRenames(cfg, cats);
        // Arrivés dans Soundpad : c'est lui qui en a la charge, y compris pour les retirer.
        var pending = Pending(cfg);
        foreach (var p in cfg.P)
        {
            var there = p.own != null ? now.Library : cats.FirstOrDefault(x => x.Name == p.cat)?.Sounds;
            if (there != null) p.add.RemoveAll(u => there.Any(s => Same(s.Url, u)));
        }
        foreach (var p in cfg.P)
        {
            var c = p.own != null ? Custom(cfg, p, now.Library, pending) : cats.FirstOrDefault(x => x.Name == p.cat);
            p.miss = c == null;
            if (c != null) Update(p, c, cfg.S);
        }
        foreach (var c in cats)
        {
            if (cfg.Seen.Contains(c.Name)) continue;
            cfg.Seen.Add(c.Name);
            if (cfg.P.Any(p => p.cat == c.Name)) continue;
            int id = cfg.NextId++;
            var made = new Profile { id = id, n = c.Name, cat = c.Name, i = Icons[id % 8], c = Colors[id % 8], off = first ? cats.Count > FirstImport : !cfg.S.autoKnob };
            Update(made, c, cfg.S);
            cfg.P.Add(made);
        }
        // Ses touches du pavé marchent Verr Num allumé dans Soundpad : au départ, on garde cette habitude.
        if (!cfg.Done && !hadKeys && cfg.S.padOn == "off" && cfg.P.Any(p => p.hk.Count > 0)) cfg.S.padOn = "on";
    }

    static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    static HashSet<string> Pending(Config cfg) => cfg.P.SelectMany(p => p.add).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Son qui n'est pas dans Soundpad : son nom ici, sinon celui du fichier.</summary>
    static Sound Local(Profile p, string url) =>
        new(0, p.urls.FirstOrDefault(e => Same(e.Value, url)).Key ?? Path.GetFileNameWithoutExtension(url), url);

    /// <summary>Le contenu Soundpad d'une soundboard tel qu'il a été vu la dernière fois.</summary>
    static Category Known(Profile p) => new(0, p.cat, p.all.Where(l => p.urls.ContainsKey(l) && !p.add.Any(u => Same(u, p.urls[l])))
        .Select(l => new Sound(0, l, p.urls[l], p.hk.GetValueOrDefault(l, ""))).ToList(), p.sp, p.up);

    static Category Custom(Config cfg, Profile p, IReadOnlyList<Sound> library, HashSet<string>? pending = null)
    {
        if (library.Count == 0) return new Category(0, p.n, p.own!.Select(u => Local(p, u)).ToList());
        pending ??= Pending(cfg);
        var byUrl = library.GroupBy(s => s.Url, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        // Réglages venus d'un autre PC : les dossiers changent, pas le nom des fichiers.
        var byName = library.GroupBy(s => Path.GetFileName(s.Url), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        p.own = p.own!.Select(u => !byUrl.ContainsKey(u) && !pending.Contains(u) && byName.TryGetValue(Path.GetFileName(u), out var s) ? s.Url : u).Distinct().ToList();
        return new Category(0, p.n, p.own!.Where(u => byUrl.ContainsKey(u) || pending.Contains(u)).Select(u => byUrl.GetValueOrDefault(u) ?? Local(p, u)).ToList());
    }

    public static Profile Create(Config cfg, string name, List<string> urls)
    {
        var used = cfg.P.Select(p => p.n).Concat(cfg.Seen).ToHashSet();
        int id = cfg.NextId++;
        name = Category.Unique(name.Replace("\"", "").Trim() is { Length: > 0 } n ? n : "Ma soundboard", used);
        var made = new Profile { id = id, n = name, own = urls, i = Icons[id % 8], c = Colors[id % 8] };
        cfg.P.Insert(cfg.P.FindLastIndex(p => !p.off) + 1, made);
        return made;
    }

    /// <summary>Remet « Les plus joués » à jour : les 9 premiers prennent les touches 1 à 9. Jamais en cours d'usage, les touches bougeraient sous les doigts.</summary>
    public static void Rank(Config cfg, Snapshot now)
    {
        if (cfg.P.FirstOrDefault(p => p.top) is not { } top) return;
        var known = cfg.P.Where(p => !p.top).SelectMany(p => p.urls.Values).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var best = cfg.Plays.Where(x => known.Contains(x.Key)).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(9).Select(x => x.Key).ToList();
        if (best.Count == 0 || top.own != null && best.SequenceEqual(top.own)) return;
        foreach (var p in cfg.P.Where(p => !p.top))
            foreach (var (label, url) in p.urls) if (best.Contains(url) && !top.urls.ContainsValue(url)) top.urls.TryAdd(label, url);
        top.own = best;
        Update(top, Custom(cfg, top, now.Library), cfg.S);
        top.s = Enumerable.Range(0, 9).Select(k => k < top.all.Count ? top.all[k] : "").ToArray();
        top.m = new();
    }

    /// <summary>Retire un son qui n'appartient pas à Soundpad.</summary>
    public static void Remove(Config cfg, Profile p, string url, Snapshot now)
    {
        var rest = p.own == null ? Known(p) : null;
        p.own = p.own?.Where(u => !Same(u, url)).ToList();
        p.add.RemoveAll(u => Same(u, url));
        Update(p, rest ?? Custom(cfg, p, now.Library), cfg.S);
    }

    /// <summary>Ajoute des fichiers du PC. Rend ceux qui sont vraiment nouveaux.</summary>
    public static List<string> AddFiles(Profile p, IEnumerable<string> files)
    {
        var have = (p.own ?? p.urls.Values.ToList()).Concat(p.add).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var fresh = files.Where(have.Add).ToList();
        p.add.AddRange(fresh);
        p.own?.AddRange(fresh);
        return fresh;
    }

    /// <summary>La soundboard personnalisée existe maintenant dans Soundpad : elle suit sa catégorie.</summary>
    public static void Link(Config cfg, Profile p)
    {
        (p.cat, p.own) = (p.n, null);
        if (!cfg.Seen.Contains(p.cat)) cfg.Seen.Add(p.cat);
    }

    /// <summary>Une catégorie disparue et une nouvelle qui contient surtout les mêmes fichiers : c'est un renommage.</summary>
    static void FollowRenames(Config cfg, IReadOnlyList<Category> cats)
    {
        foreach (var p in cfg.P.Where(p => p.own == null && p.urls.Count > 0 && cats.All(c => c.Name != p.cat)).ToList())
        {
            var match = cats.Where(c => !cfg.Seen.Contains(c.Name) && cfg.P.All(q => q.cat != c.Name))
                .Select(c => (c, common: c.Sounds.Count(s => p.urls.ContainsValue(s.Url))))
                .Where(x => x.common * 2 > Math.Max(p.urls.Count, x.c.Sounds.Count))
                .OrderByDescending(x => x.common).FirstOrDefault().c;
            if (match == null) continue;
            cfg.Seen.Remove(p.cat);
            cfg.Seen.Add(match.Name);
            if (p.n == p.cat) p.n = match.Name;
            p.cat = match.Name;
        }
    }

    public static void Update(Profile p, Category c, Settings s)
    {
        var names = new HashSet<string>();
        var more = p.add.Where(u => c.Sounds.All(x => !Same(x.Url, u))).Select(u => Local(p, u));
        c = c with { Sounds = c.Sounds.Concat(more).Select(x => x with { Label = Category.Unique(x.Label, names) }).ToList() };
        var labels = c.Sounds.Select(x => x.Label).ToHashSet();
        // Son renommé dans Soundpad : la touche suit le fichier.
        string Follow(string label)
        {
            if (label == "" || labels.Contains(label)) return label;
            return p.urls.TryGetValue(label, out var url) ? c.Sounds.FirstOrDefault(x => x.Url == url)?.Label ?? "" : "";
        }
        p.s = p.s.Select(Follow).ToArray();
        foreach (var k in p.m.Keys.ToList())
        {
            var v = Follow(p.m[k]);
            if (v == "") p.m.Remove(k); else p.m[k] = v;
        }
        var known = p.all.Concat(p.urls.Keys).ToHashSet();
        var knownUrls = p.urls.Values.ToHashSet();
        p.all = c.Sounds.Select(x => x.Label).ToList();
        p.urls = c.Sounds.ToDictionary(x => x.Label, x => x.Url);
        p.sp = c.Icon;
        p.up = c.Up;
        if (s.keys) TakeKeys(p, c, s);
        p.hk = c.Sounds.Where(x => x.Pad != "").GroupBy(x => x.Label).ToDictionary(g => g.Key, g => g.First().Pad);
        if (s.fill) Fill(p, s, c.Sounds.Where(x => !known.Contains(x.Label) && !knownUrls.Contains(x.Url)).Select(x => x.Label));
    }

    /// <summary>Applique une touche seulement quand elle apparaît ou change dans Soundpad, pour respecter les retouches faites ici.</summary>
    static void TakeKeys(Profile p, Category c, Settings s)
    {
        foreach (var x in c.Sounds.Where(x => x.Pad != "" && p.hk.GetValueOrDefault(x.Label) != x.Pad))
        {
            for (int k = 0; k < 9; k++) if (p.s[k] == x.Label) p.s[k] = "";
            foreach (var k in p.m.Where(e => e.Value == x.Label).Select(e => e.Key).ToList()) p.m.Remove(k);
            s.fn.Remove(x.Pad);
            if (x.Pad[0] is >= '1' and <= '9') p.s[x.Pad[0] - '1'] = x.Label; else p.m[x.Pad] = x.Label;
        }
    }

    /// <summary>Seuls les nouveaux sons reçoivent une touche d'office : une touche retirée ici ne revient pas toute seule.</summary>
    static void Fill(Profile p, Settings s, IEnumerable<string> fresh)
    {
        var free = new Queue<string>(fresh.Where(l => !p.s.Contains(l) && !p.m.ContainsValue(l)));
        for (int k = 0; k < 9 && free.Count > 0; k++)
            if (p.s[k] == "" && !s.fn.ContainsKey((k + 1).ToString())) p.s[k] = free.Dequeue();
    }

    /// <summary>Reprend ce que l'interface a le droit de modifier ; la synchro garde la main sur le reste.</summary>
    public static void Accept(Config cfg, Settings s, List<Profile> edited, Snapshot now)
    {
        var cats = now.Cats;
        cfg.S = s;
        var known = cfg.P.ToDictionary(p => p.id);
        var order = new List<Profile>();
        foreach (var e in edited)
        {
            if (!known.Remove(e.id, out var p)) continue;
            if (cats.All(c => c.Name != e.cat)) e.cat = p.cat; // catégorie inconnue de Soundpad : on garde la bonne
            bool moved = p.cat != e.cat;
            (p.n, p.i, p.c, p.cc, p.cat, p.x, p.y, p.z, p.Aspect, p.img, p.off) = (e.n, e.i, e.c, e.cc, e.cat, e.x, e.y, e.z, e.Aspect, e.img, e.off);
            if (e.s.Length == 9) p.s = e.s;
            p.m = e.m ?? new();
            p.g = e.g ?? new();
            if (moved && cats.FirstOrDefault(c => c.Name == p.cat) is { } c2) { p.miss = false; Update(p, c2, s); }
            if (p.own != null && e.own != null && !p.own.SequenceEqual(e.own)) { p.own = e.own; p.add.RemoveAll(u => !e.own.Contains(u)); Update(p, Custom(cfg, p, now.Library), s); }
            else if (p.own == null && p.add.Any(u => !e.add.Contains(u)))
            {
                var rest = Known(p);
                p.add.RemoveAll(u => !e.add.Contains(u));
                Update(p, rest, s);
            }
            order.Add(p);
        }
        order.AddRange(known.Values);
        cfg.P = order;
    }
}
