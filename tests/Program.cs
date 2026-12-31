using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.RegularExpressions;
using SoundKnob;

int fails = 0, count = 0;
void Check(string name, bool ok, object? got = null) { count++; if (!ok) { fails++; Console.WriteLine($"ÉCHEC  {name}  {got}"); } }

// ---------- course du knob (valeurs mesurées dans la maquette 2)
int Spin(Action<Settings> set, int notches, double every)
{
    var o = new Fake(); var e = new Engine(o); var s = new Settings(); set(s);
    e.Configure(s, Fake.Profiles(100), 0);
    for (int k = 0; k < notches; k++) e.Notch(1, true, 1000 + k * every);
    return e.Sel;
}
int r;
Check("Direct", (r = Spin(s => { s.crans = 1; s.gap = 0; }, 24, 28)) == 24, r);
Check("Posé", (r = Spin(s => { }, 24, 28)) == 5, r);
Check("Un tour", (r = Spin(s => { s.crans = 24; s.gap = 200; }, 24, 28)) == 1, r);
Check("Un geste, trois tours", (r = Spin(s => { s.crans = 2; s.gap = 0; s.burst = true; }, 72, 28)) == 1, r);

{   // validation
    var o = new Fake(); var e = new Engine(o); var s = new Settings { crans = 1, gap = 0 };
    e.Configure(s, Fake.Profiles(3), 0);
    e.Notch(1, true, 0); e.Tick(900);
    Check("tenu : pas de validation avant relâchement", e.Act == 0 && e.Open);
    e.Release();
    Check("relâché : validé", e.Act == 1 && !e.Open && o.Selected == "Cat1", o.Selected);
    e.Notch(-1, false, 2000); e.Notch(-1, false, 2010);
    Check("boucle", e.Sel == 2, e.Sel);
    e.Tick(2600); Check("délai non atteint", e.Open);
    e.Tick(2711); Check("délai atteint", e.Act == 2);
    s.loop = false; e.Notch(1, false, 9000); Check("bout de liste", e.Sel == 2);
    e.Tick(20000);
    s.mode = "always"; s.click = "annule"; e.Notch(-1, false, 30000); e.Click(30010);
    Check("clic annule", e.Sel == 2 && e.Act == 2 && !e.Open);
    e.Notch(-1, true, 40000); e.Tick(44001);
    Check("appui jamais relâché : validé et libéré", !e.Open && o.Forced);
    s.mode = "press"; e.Click(60000); Check("appui court : rien par défaut", o.Muted == 0 && o.Stops == 0);
    s.tap = "muet"; e.Click(61000); Check("appui court : muet", o.Muted == 1);
    s.tap = "stop"; e.Click(62000); Check("appui court : sons arrêtés", o.Muted == 1 && o.Stops == 1);
    // cas réel du 29 décembre : appui 0,1 s après la validation automatique
    s.tap = "muet"; s.mode = "always"; s.click = "valide"; e.Notch(-1, false, 70000); e.Tick(70701); e.Click(70820); Check("appui juste après un choix : ignoré", !e.Open && o.Muted == 1);
    e.Choose(2); Check("choix depuis la fenêtre", e.Active!.id == 2);
    s.fn["F5"] = "p1"; s.fn["F6"] = "p99"; Check("touche vers une soundboard hors du knob : laissée au jeu", e.BoundKeys().Contains("F5") && !e.BoundKeys().Contains("F6"));
    e.Key("F5"); Check("touche pour y aller", e.Active!.id == 1);
    e.Configure(s, new(), -1); o.Last = ""; e.Notch(1, true, 90000); Check("knob vide : signalé", o.Last.Contains("empty"));
}
{   // volume des sons : touche tenue, le knob ne change ni la soundboard ni le volume du PC
    foreach (var mode in new[] { "press", "always", "hold", "click" })
    {
        var ev = new List<InputEvent>(); var l = new InputLogic(ev.Add) { Config = InputConfig.Empty with { Mode = mode, OwnClick = true, VolCode = "AltRight" } };
        l.OnKey(0xA5, 0x38, true, true, false, 0);
        l.OnReport(0xE9, 10); bool hidden = l.OnKey(0xAF, 0, false, true, true, 12); l.OnReport(0, 14); l.OnReport(0xEA, 40);
        Check("volume des sons " + mode, hidden && ev.Count == 2 && ev.All(x => x.Kind == InputKind.Volume) && ev[0].Dir == 1 && ev[1].Dir == -1, string.Join(' ', ev));
        l.OnReport(0, 42); l.OnKey(0xA5, 0x38, true, false, false, 60); ev.Clear();
        Check("touche relâchée : libre " + mode, l.Idle);
        l.OnReport(0xE9, 500); Check("puis usage normal " + mode, ev.All(x => x.Kind == InputKind.Notch) && ev.Count == (mode == "always" ? 1 : 0), string.Join(' ', ev));
    }
}
{   // touches
    var o = new Fake(); var e = new Engine(o); var s = new Settings();
    e.Configure(s, Fake.Profiles(3), 1);
    e.Key("3"); Check("son 3", o.Played == "Cat1/son3", o.Played);
    e.Key("+"); Check("rejouer", o.Plays == 2);
    e.Key("0"); Check("tout couper", o.Stops == 1);
    e.Key("."); Check("hasard", o.Plays == 3);
    s.fn["*"] = "next"; e.Key("*"); Check("action profil suivant", e.Act == 2);
    s.fn["/"] = "p0"; e.Key("/"); Check("action profil précis", e.Act == 0);
    Check("touches retenues", e.BoundKeys().SetEquals(new[] { "0", ".", "+", "*", "/", "1", "2", "3", "4", "5", "6", "7", "8", "9" }), string.Join(' ', e.BoundKeys()));
}
{   // entrées
    var ev = new List<InputEvent>(); var i = new InputLogic(ev.Add);
    i.Config = InputConfig.Empty with { Bound = new() { "7", "e", "Ctrl+KeyE", "F13" }, Hidden = new() { "7", "e", "Ctrl+KeyE", "F13" } };
    bool Vol(int vk, bool d, double t) => i.OnKey(vk, 0, false, d, true, t);
    i.OnReport(0xE9, 0); bool a = Vol(0xAF, true, 5), b = Vol(0xAF, false, 9); i.OnReport(0, 7);
    Check("tourner seul garde le volume", !a && !b && ev.Count == 0);
    i.OnReport(0xE2, 100); Check("appui caché", Vol(0xAD, true, 108));
    i.OnReport(0xE9, 200); Check("muet relâché caché", Vol(0xAD, false, 205)); Check("volume caché", Vol(0xAF, true, 206)); i.OnReport(0, 210); Check("volume relâché caché", Vol(0xAF, false, 215));
    Check("ordre inversé caché", Vol(0xAE, true, 300)); i.OnReport(0xEA, 312); Vol(0xAE, false, 315); i.OnReport(0, 320);
    Check("rien à réémettre", i.TakeExpired(900).Count == 0);
    i.OnReport(0, 400);
    Check("suite appuyer-tourner", string.Join(' ', ev.Select(x => x.Kind + "" + x.Dir)) == "Notch1 Notch-1 Release0", string.Join(' ', ev));
    ev.Clear(); i.OnReport(0xE2, 1000); Vol(0xAD, true, 1005); i.OnReport(0, 1100); Vol(0xAD, false, 1105);
    Check("appui court", ev.Count == 1 && ev[0].Kind == InputKind.Click);
    ev.Clear();
    Check("autre clavier : volume intact", !Vol(0xAF, true, 2000));
    Check("touches du PC : muet intact", !i.OnKey(0xAD, 0x20, true, true, false, 2100));
    // pavé
    Check("Verr Num éteint : 7 joue", i.OnKey(0x24, 0x47, false, true, false, 1) && ev[^1].Key == "7");
    Check("répétition avalée sans rejouer", i.OnKey(0x24, 0x47, false, true, false, 2) && ev.Count == 1);
    Check("relâchement avalé", i.OnKey(0x24, 0x47, false, false, false, 3));
    Check("vraie touche Début intacte", !i.OnKey(0x24, 0x47, true, true, false, 4)); i.OnKey(0x24, 0x47, true, false, false, 4);
    Check("touche vide intacte", !i.OnKey(0x26, 0x48, false, true, false, 4)); i.OnKey(0x26, 0x48, false, false, false, 4);
    i.OnKey(0xA0, 0x2A, false, true, false, 5); ev.Clear();
    Check("Maj tenue : 7 joue", i.OnKey(0x24, 0x47, false, true, false, 6) && ev.Count == 1); i.OnKey(0x24, 0x47, false, false, false, 6); i.OnKey(0xA0, 0x2A, false, false, false, 6);
    i.OnKey(0x90, 0x45, true, true, false, 7); i.OnKey(0x90, 0x45, true, false, false, 7);
    Check("Verr Num allumé : 7 tape 7", !i.OnKey(0x67, 0x47, false, true, false, 8)); i.OnKey(0x67, 0x47, false, false, false, 8);
    Check("E seul intact", !i.OnKey(0x45, 0x12, false, true, false, 9)); i.OnKey(0x45, 0x12, false, false, false, 9);
    i.OnKey(0xA2, 0x1D, false, true, false, 10);
    Check("Ctrl+E pris", i.OnKey(0x45, 0x12, false, true, false, 11) && ev[^1].Key == "Ctrl+KeyE"); i.OnKey(0x45, 0x12, false, false, false, 11); i.OnKey(0xA2, 0x1D, false, false, false, 12);
    i.Paused = true; Check("pause pendant la capture", !i.OnKey(0x7C, 0x64, false, true, false, 13)); i.OnKey(0x7C, 0x64, false, false, false, 13); i.Paused = false;
    i.Config = i.Config with { Hidden = new() { "7" } }; ev.Clear();
    Check("touche non cachée : jouée et transmise au jeu", !i.OnKey(0x7C, 0x64, false, true, false, 14) && ev.Count == 1);
    // revoir les sons en gardant le knob appuyé
    i.Config = InputConfig.Empty with { Peek = true }; ev.Clear();
    i.OnReport(0xE2, 4000); i.Tick(4200); Check("appui bref : pas d'aperçu", ev.Count == 0); i.Tick(4400); i.Tick(4500); i.OnReport(0, 4900);
    Check("appui long : aperçu, sans muet", string.Join(' ', ev.Select(x => x.Kind + "" + x.Dir)) == "Peek1 Peek0", string.Join(' ', ev)); ev.Clear();
    i.OnReport(0xE2, 4950); i.Tick(5350); i.OnReport(0xE9, 5400); i.OnReport(0, 5405); i.OnReport(0, 5450);
    Check("aperçu puis rotation", string.Join(' ', ev.Select(x => x.Kind + "" + x.Dir)) == "Peek1 Notch1 Release0", string.Join(' ', ev)); ev.Clear();
    i.OnReport(0xE2, 5500); i.OnReport(0, 5600); Check("appui court : toujours muet", ev.Count == 1 && ev[0].Kind == InputKind.Click);
    // touche tenue
    i.Config = InputConfig.Empty with { Mode = "hold" }; ev.Clear();
    i.OnReport(0xE9, 5000); Check("sans touche : volume", !Vol(0xAF, true, 5005)); i.OnReport(0, 5010); Vol(0xAF, false, 5012);
    Check("la touche tenue reste au jeu", !i.OnKey(0xA3, 0x1D, true, true, false, 5100));
    i.OnReport(0xE9, 5200); Check("avec touche : profils", Vol(0xAF, true, 5205)); i.OnReport(0, 5210); Vol(0xAF, false, 5212);
    i.OnKey(0xA3, 0x1D, true, false, false, 5300);
    Check("suite touche tenue", ev.Count == 2 && ev[0].Kind == InputKind.Notch && ev[1].Kind == InputKind.Release, string.Join(' ', ev));
    // clic qui bascule
    i.Config = InputConfig.Empty with { Mode = "click" }; ev.Clear();
    i.OnReport(0xE2, 6000); i.OnReport(0, 6100); i.OnReport(0xE9, 6200); i.OnReport(0, 6210); i.OnReport(0xE2, 6300); i.OnReport(0, 6400); i.OnReport(0xE9, 6500);
    Check("clic bascule", ev.Count(x => x.Kind == InputKind.Notch) == 1 && ev.Count(x => x.Kind == InputKind.Mode) == 2);
}
// ---------- tes deux essais réels, rejoués en mode « toujours profils »
foreach (var f in new[] { "essai1.log", "essai2.log" })
{
    var i = new InputLogic(_ => { }) { Config = InputConfig.Empty with { Mode = "always" } }; i.SelectorOpen = true;
    int leak = 0, wrong = 0, seen = 0;
    foreach (var line in File.ReadLines(Path.Combine(args[0], f)))
    {
        var m = Regex.Match(line, @"([\d,]+) ms"); if (!m.Success) continue;
        double t = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        leak += i.TakeExpired(t).Count;
        var raw = Regex.Match(line, @"rapport 03-(\w\w)-00 \[MSI\]"); if (raw.Success) i.OnReport(Convert.ToInt32(raw.Groups[1].Value, 16), t);
        var h = Regex.Match(line, @"HOOK  Volume(Up|Down|Mute)\s+(appuyée|relâchée) injectée=(\w+)"); if (!h.Success) continue;
        bool inj = h.Groups[3].Value == "True"; seen++;
        bool stop = i.OnKey(h.Groups[1].Value switch { "Up" => 0xAF, "Down" => 0xAE, _ => 0xAD }, 0, false, h.Groups[2].Value == "appuyée", inj, t);
        if (inj && !stop) leak++; if (!inj && stop) wrong++;
    }
    Check($"{f} : aucune fuite", leak == 0 && wrong == 0 && seen > 30, $"fuites {leak}, à tort {wrong}, ordres {seen}");
}
// ---------- synchro
{
    const string head = "<?xml version=\"1.0\"?><Categories><Category index=\"1\" type=\"1\" name=\"Tous\" hidden=\"true\"/>";
    string Cat(int i, string n, params string[] s) => $"<Category index=\"{i}\" name=\"{n}\">" + string.Concat(s.Select((x, k) => $"<Sound index=\"{k + 1}\" url=\"C:\\{x.Split('=')[0]}.mp3\" title=\"{x.Split('=')[^1]}\" duration=\"0:02\"/>")) + "</Category>";
    Snapshot Parse(params string[] c) { var k = Category.Parse(head + string.Concat(c) + "</Categories>"); return new(k, k.SelectMany(x => x.Sounds).ToList(), false); }
    var cfg = new Config();
    Sync.Apply(cfg, Parse(Cat(2, "A", "a", "b", "c"), Cat(3, "B")));
    Check("création", cfg.P.Count == 2 && cfg.P[0].s[0] == "a" && cfg.P[1].t == 0);
    cfg.P[0].s = new[] { "c", "b", "a", "", "", "", "", "", "" }; cfg.P[0].c = "#123456";
    Sync.Apply(cfg, Parse(Cat(2, "B", "z"), Cat(3, "A", "a=renommé", "b", "d")));
    var A = cfg.P[0];
    Check("déplacée, son renommé, retiré, ajouté", A.s[0] == "d" && A.s[1] == "b" && A.s[2] == "renommé" && A.c == "#123456", string.Join('|', A.s));
    Check("catégorie vide remplie ensuite", cfg.P[1].s[0] == "z");
    Sync.Apply(cfg, Parse(Cat(2, "B", "z"), Cat(3, "Alpha", "a=renommé", "b", "d")));
    Check("catégorie renommée", cfg.P.Count == 2 && A.cat == "Alpha" && A.n == "Alpha" && A.c == "#123456" && A.s[1] == "b", A.cat);
    Sync.Apply(cfg, Parse(Cat(2, "B", "z")));
    Check("supprimée : gardée de côté", A.miss && A.s[1] == "b");
    Sync.Apply(cfg, Parse(Cat(2, "B", "z"), Cat(3, "Alpha", "b")));
    Check("de retour", !A.miss && cfg.P.Count == 2);
    // raccourcis déjà réglés dans Soundpad
    string Hk(string a) => $"<Category index=\"2\" name=\"K\" icon=\"AAA\"><Sound index=\"1\" url=\"C:\\u.mp3\" title=\"u\"/><Sound index=\"2\" url=\"C:\\v.mp3\" title=\"v\" {a}/><Sound index=\"3\" url=\"C:\\w.mp3\" title=\"w\" hotkeyKey=\"116\" hotkeyKeyModifiers=\"2\"/></Category>";
    var kc = new Config(); Sync.Apply(kc, Parse(Hk("hotkeyKey=\"103\" hotkeyKeyModifiers=\"0\""))); var K = kc.P[0];
    Check("touche 7 reprise", K.s[6] == "v" && K.s[0] == "u" && K.s[1] == "w" && kc.S.padOn == "on" && K.sp == "AAA", string.Join('|', K.s));
    Check("autre raccourci lisible", Parse(Hk("")).Cats[0].Sounds[2] is { Pad: "", Hot: "Ctrl+F5" });
    K.s[6] = ""; K.s[3] = "v"; Sync.Apply(kc, Parse(Hk("hotkeyKey=\"103\"")));
    Check("retouche faite ici respectée", K.s[3] == "v" && K.s[6] == "", string.Join('|', K.s));
    Sync.Apply(kc, Parse(Hk("hotkeyKey=\"96\"")));
    Check("changement dans Soundpad suivi, 0 compris", K.m.GetValueOrDefault("0") == "v" && !K.s.Contains("v") && !kc.S.fn.ContainsKey("0"));
    Check("code wxWidgets", Parse(Hk("key=\"331\" keyModifiers=\"0\"")).Cats[0].Sounds[1].Pad == "7");
    // beaucoup de catégories
    var many = Enumerable.Range(0, 50).Select(k => Cat(k + 2, "C" + k, $"{k}a", $"{k}b")).ToArray();
    var big = new Config(); Sync.Apply(big, Parse(many));
    Check("50 catégories : aucune d'office sur le knob", big.P.Count == 50 && big.P.All(p => p.off));
    big.P[7].off = false; Sync.Apply(big, Parse(many.Append(Cat(60, "Neuve", "n")).ToArray()));
    Check("nouvelle catégorie : hors du knob", big.P.Single(p => !p.off).cat == "C7" && big.P[^1].cat == "Neuve");
    big.S.autoKnob = true; Sync.Apply(big, Parse(many.Append(Cat(61, "Neuve2", "m")).ToArray()));
    Check("réglage : nouvelle catégorie sur le knob", !big.P.Single(p => p.cat == "Neuve2").off);
    // soundboard personnalisée
    var own = Sync.Create(big, "Best of", new() { @"C:\3a.mp3", @"C:\40b.mp3", @"C:\3a.mp3" }); Sync.Apply(big, Parse(many));
    Check("perso : sons de plusieurs catégories", own.all.SequenceEqual(new[] { "3a", "40b" }) && own.s[1] == "40b" && !own.miss && !own.off, string.Join('|', own.all));
    Check("perso : nom déjà pris", Sync.Create(big, "C7", new()).n == "C7 (2)");
    var up = Json.Read<List<Profile>>(Json.Write(big.P))!; var o2 = up.Single(p => p.id == own.id); o2.own!.RemoveAt(0); Sync.Accept(big, big.S, up, Parse(many));
    Check("perso : son retiré", own.all.SequenceEqual(new[] { "40b" }) && own.s.Count(x => x != "") == 1, string.Join('|', own.s));
    Sync.Link(big, own); Sync.Apply(big, Parse(many.Append(Cat(70, "Best of", "40b", "z")).ToArray()));
    Check("perso copiée dans Soundpad : une seule soundboard", big.P.Count(p => p.n == "Best of") == 1 && own.t == 2 && own.s[1] == "40b", string.Join('|', own.s));
    // double appui et classement
    {
        var fk = new Fake(); var en = new Engine(fk); var cfgDbl = new Settings { tap = "muet" }; en.Configure(cfgDbl, Fake.Profiles(3), 0);
        en.Click(10000); en.Click(10250); Check("double appui : affiché, muet annulé", fk.Pins == 1 && fk.Muted == 2);
        en.Click(10500); Check("troisième appui : un appui court normal", fk.Pins == 1 && fk.Muted == 3);
        en.Click(11500); Check("deux appuis lents : pas un double", fk.Pins == 1 && fk.Muted == 4);
        en.ModeToggled(true, 13000); en.ModeToggled(false, 13200); Check("double appui en mode clic", fk.Pins == 2);
        en.ModeToggled(true, 15000); en.ModeToggled(false, 16000); Check("mode clic, deux clics lents : pas un double", fk.Pins == 2);
        cfgDbl.dbl = "rien"; en.Click(20000); en.Click(20200); Check("double appui désactivé", fk.Pins == 2);
        var rk = new Config(); Sync.Apply(rk, Parse(Cat(2, "A", "a", "b", "c"), Cat(3, "B", "z"))); var tp = Sync.Create(rk, "Top", new()); tp.top = true;
        rk.Plays = new() { [@"C:\z.mp3"] = 5, [@"C:\b.mp3"] = 9, [@"C:\parti.mp3"] = 99 };
        Sync.Rank(rk, Parse(Cat(2, "A", "a", "b", "c"), Cat(3, "B", "z")));
        Check("les plus joués : ordre, touches, disparus ignorés", tp.all.SequenceEqual(new[] { "b", "z" }) && tp.s[0] == "b" && tp.s[1] == "z", string.Join('|', tp.s));
        Sync.Rank(rk, Snapshot.Empty); Sync.Apply(rk, Snapshot.Empty); Check("les plus joués sans Soundpad", tp.t == 2 && tp.s[0] == "b");
    }
    // sans Soundpad, puis retour
    var off = new Config(); Sync.Apply(off, Parse(Cat(2, "A", "a", "b"), Cat(3, "B", "z"))); var oa = off.P[0]; oa.s[7] = "b"; oa.s[1] = "";
    Sync.AddFiles(oa, new[] { @"D:\neuf.mp3", @"C:\a.mp3", @"D:\neuf.mp3" }); Sync.Apply(off, Snapshot.Empty);
    Check("seul : ajout sans doublon, le reste gardé", oa.all.SequenceEqual(new[] { "a", "b", "neuf" }) && oa.add.Count == 1 && oa.s[7] == "b" && oa.s[1] == "neuf" && !off.P[1].miss && off.P[1].t == 1, string.Join('|', oa.s));
    var ob = Sync.Create(off, "Moi", new()); Sync.AddFiles(ob, new[] { @"D:\un.mp3", @"E:\un.mp3" }); ob.own!.Add(@"C:\z.mp3"); Sync.Apply(off, Snapshot.Empty);
    Check("seul : deux fichiers du même nom", ob.t == 3 && ob.urls.Values.Distinct().Count() == 3, string.Join('|', ob.all));
    ob.s[0] = "un"; ob.s[1] = "un (2)";
    Sync.Apply(off, Parse(Cat(2, "A", "a"), Cat(3, "B", "z")));
    Check("retour : retrait fait dans Soundpad suivi, ajouts gardés", oa.all.SequenceEqual(new[] { "a", "neuf" }) && oa.add.Count == 1 && ob.t == 3 && ob.s[1] == "un (2)", string.Join('|', oa.all) + " / " + string.Join('|', ob.all));
    Sync.Apply(off, Parse(Cat(2, "A", "a", "neuf")) with { Library = new[] { new Sound(1, "a", @"C:\a.mp3"), new Sound(2, "Titre", @"d:\NEUF.mp3") } });
    Check("fichier d'un autre dossier : pas confondu", oa.add.Count == 1);
    var landed = new Category(2, "A", new[] { new Sound(1, "a", @"C:\a.mp3"), new Sound(2, "Titre", @"d:\NEUF.mp3") });
    Sync.Apply(off, new Snapshot(new[] { landed }, landed.Sounds, false));
    Check("arrivé dans Soundpad : une fois, touche suivie", oa.add.Count == 0 && oa.all.SequenceEqual(new[] { "a", "Titre" }) && oa.s.Contains("Titre"), string.Join('|', oa.s));
    Sync.Apply(off, new Snapshot(new[] { landed with { Sounds = landed.Sounds.Take(1).ToList() } }, landed.Sounds, false));
    Check("puis retiré dans Soundpad : ne revient pas", oa.t == 1 && oa.add.Count == 0);
    Sync.AddFiles(oa, new[] { @"D:\x.mp3" }); Sync.Apply(off, Snapshot.Empty); var ed = Json.Read<List<Profile>>(Json.Write(off.P))!; ed.Single(p => p.id == oa.id).add.Clear(); Sync.Accept(off, off.S, ed, Snapshot.Empty);
    Check("son ajouté ici puis retiré ici", oa.all.SequenceEqual(new[] { "a" }) && oa.add.Count == 0, string.Join('|', oa.all));
    Sync.AddFiles(ob, new[] { @"D:\y.mp3" }); Sync.Apply(off, Snapshot.Empty); Sync.Remove(off, ob, @"D:\y.mp3", Snapshot.Empty);
    Check("déplacé hors d'une soundboard à soi", !ob.all.Contains("y") && !ob.add.Contains(@"D:\y.mp3"));
    // export, puis import sur un autre PC où les dossiers diffèrent
    var ex = new Config { Done = true }; Sync.Apply(ex, Parse(Cat(2, "A", "a", "b"))); var mine = Sync.Create(ex, "Perso", new() { @"D:\Ancien\b.mp3" }); ex.P[0].s[4] = "b"; ex.S.crans = 9; ex.P[0].img = "data:image/webp;base64,AA";
    var file = Path.GetTempFileName(); Store.Export(file, ex); var im = Store.Import(file)!; Sync.Apply(im, Parse(Cat(2, "Autre", "z"), Cat(3, "A", "b", "a")));
    Check("import : réglages, touches et image", im.S.crans == 9 && im.P[0].s[4] == "b" && im.P[0].img != "" && !im.P[0].miss);
    Check("import : sons retrouvés malgré un autre dossier", im.P.Single(p => p.n == "Perso").all.SequenceEqual(new[] { "b" }));
    foreach (var bad in new[] { "", "{}", "[]", "abc", "{\"S\":null,\"P\":null}", "{\"S\":{},\"P\":[null]}" }) { File.WriteAllText(file, bad); Check("import refusé : " + bad, Store.Import(file) == null); }
    File.Delete(file);
    // emplacement de Soundpad : relatif quand il est rangé avec SoundKnob
    string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "cle")), home = Path.Combine(root, "SoundKnob") + Path.DirectorySeparatorChar, moved = Path.Combine(root, "ailleurs", "SoundKnob");
    string beside = Path.Combine(root, "Soundpad", "Soundpad.exe"), inside = Path.Combine(home, "Soundpad", "Soundpad.exe"), far = Path.Combine(Path.GetDirectoryName(root)!, "Soundpad.exe");
    Check("Soundpad à côté : suit le dossier", PadPath.Full(PadPath.Keep(beside, home), moved) == Path.Combine(root, "ailleurs", "Soundpad", "Soundpad.exe"), PadPath.Keep(beside, home));
    Check("Soundpad dedans : suit le dossier", PadPath.Full(PadPath.Keep(inside, home), moved) == Path.Combine(moved, "Soundpad", "Soundpad.exe"), PadPath.Keep(inside, home));
    Check("Soundpad ailleurs : chemin complet", PadPath.Keep(far, home) == far && PadPath.Full(far, moved) == far && PadPath.Full("", home) == "");
    var nest = Parse("<Category index=\"2\" name=\"Mes sons\"><Sound index=\"1\" url=\"C:\\a.mp3\" title=\"a\"/><Category index=\"3\" name=\"Nuit\"><Sound index=\"1\" url=\"C:\\b.mp3\" title=\"b\"/><Category index=\"4\" name=\"X\"/></Category></Category>", Cat(5, "X"));
    Check("sous-catégories", string.Join('|', nest.Cats.Select(c => $"{c.Index}{c.Name}<{c.Up}:{c.Sounds.Count}")) == "2Mes sons<:1|3Nuit<Mes sons:1|4Nuit / X<Nuit:0|5X<:0", string.Join('|', nest.Cats.Select(c => $"{c.Index}{c.Name}<{c.Up}:{c.Sounds.Count}")));
    var nc = new Config(); Sync.Apply(nc, nest); Check("sous-catégorie rattachée", nc.P[1].up == "Mes sons" && nc.P[1].t == 1);
    nc.P[0].s[0] = ""; Sync.Apply(nc, nest); Check("touche retirée : ne revient pas", nc.P[0].s.All(x => x == ""), string.Join('|', nc.P[0].s));
    var dup = Parse(Cat(2, "X", "1=même", "2=même"), Cat(3, "X"));
    Check("doublons", dup.Cats[0].Sounds[1].Label == "même (2)" && dup.Cats[1].Name == "X (2)");
    var copy = Json.Read<Config>(Json.Write(cfg))!;
    Check("réglages relus", copy.P[0].s[0] == cfg.P[0].s[0] && copy.S.crans == 3 && Json.Read<Settings>("{\"pos\":\"4\",\"crans\":\"7\",\"tab\":\"knob\"}")!.crans == 7);
    var edit = Json.Read<List<Profile>>(Json.Write(cfg.P))!; edit.Reverse(); edit[1].n = "Mon nom"; edit[1].all = new();
    Sync.Accept(cfg, cfg.S, edit, Parse(Cat(2, "B", "z"), Cat(3, "Alpha", "b")));
    var bogus = Json.Read<List<Profile>>(Json.Write(cfg.P))!; bogus.ForEach(p => p.cat = "Exemple");
    Sync.Accept(cfg, cfg.S, bogus, Parse(Cat(2, "B", "z"), Cat(3, "Alpha", "b"))); Sync.Apply(cfg, Parse(Cat(2, "B", "z"), Cat(3, "Alpha", "b")));
    Check("catégorie inconnue refusée", cfg.P.All(p => !p.miss && p.cat != "Exemple"));
    Check("édition", cfg.P[1].n == "Mon nom" && cfg.P[1].all.Count == 1);
    var dir = Directory.CreateTempSubdirectory("sk").FullName; var st = new Store(dir); st.Save(cfg); cfg.P[1].n = "v2"; st.Save(cfg);
    File.WriteAllText(Path.Combine(dir, "reglages.json"), "{abîmé");
    Check("fichier abîmé : sauvegarde reprise", st.Load().P[1].n == "Mon nom"); File.WriteAllText(Path.Combine(dir, "reglages.json"), "{\"S\":{\"padMode\":\"flash\",\"size\":90,\"dim\":20},\"P\":[]}"); var old = st.Load().S;
    Check("anciens réglages mis à jour, choix gardés", old.padMode == "hold" && old.size == 90 && old.dim == 0); Directory.Delete(dir, true);
}
// ---------- faux Soundpad de 600 sons, avec liste retriée, ajouts et coupure
{
    var name = "sk_test_" + Environment.ProcessId; var log = new List<string>(); int shift = 0; (int c, int s) picked = default; bool greedy = false; List<(string, List<string>)> undo = new(); NamedPipeServerStream? live = null;
    var board = Enumerable.Range(0, 12).Select(c => ("Cat" + c, Enumerable.Range(0, 50).Select(k => $"é{c}-{k}").ToList())).ToList();
    string Snd(string f, int k) => $"<Sound index=\"{k + 1}\" url=\"C:\\{f}.mp3\" title=\"{f}\"/>";
    string One(int c) => $"<Category index=\"{c + 2}\" name=\"{board[c].Item1}\" icon=\"QUJD\">" + string.Concat(board[c].Item2.Select((_, k) => Snd(board[c].Item2[(k + shift) % board[c].Item2.Count], k))) + "</Category>\n";
    string Answer(string q)
    {
        const string x = "<?xml version=\"1.0\"?>\n"; var a = Regex.Matches(q, @"\d+").Select(v => int.Parse(v.Value)).ToList(); var all = board.SelectMany(b => b.Item2).Distinct().ToList();
        if (q.StartsWith("GetCategories")) return x + "<Categories>\n" + string.Concat(board.Select((_, c) => One(c))) + "</Categories>\n";
        if (q.StartsWith("GetCategory(")) return x + "<Categories>" + One(a[0] - 2) + "</Categories>\n";
        if (q.StartsWith("GetSoundlist(")) return x + "<Soundlist>" + string.Concat(all.Select(Snd).Where((_, k) => a.Count == 0 || k + 1 == a[0])) + "</Soundlist>\n";
        if (q == "GetSoundFileCount()") return all.Count.ToString(); if (q == "IsTrial()") return "0";
        lock (log) log.Add(q);
        if (q.StartsWith("DoSelectCategory")) picked.c = a[0] - 2; if (q.StartsWith("DoSelectIndex")) picked.s = a[0] - 1;
        if (q.StartsWith("DoRemoveSelected")) { undo = board.Select(b => (b.Item1, b.Item2.ToList())).ToList(); var gone = board[picked.c].Item2[picked.s]; if (greedy) board.ForEach(b => b.Item2.Remove(gone)); else board[picked.c].Item2.RemoveAt(picked.s); }
        if (q == "DoUndo()") { board.Clear(); board.AddRange(undo); }
        var m = Regex.Match(q, @"DoAddCategory\(""(.+)"", -1\)"); if (m.Success) board.Add((m.Groups[1].Value, new()));
        m = Regex.Match(q, @"DoAddSound\(""C:\\(.+)\.mp3"", (\d+), (\d+)\)"); if (m.Success) board[int.Parse(m.Groups[2].Value) - 2].Item2.Insert(int.Parse(m.Groups[3].Value) - 1, m.Groups[1].Value);
        return "R-200";
    }
    _ = Task.Run(async () =>
    {
        while (true)
            try
            {
                using var p = live = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await p.WaitForConnectionAsync(); var buf = new byte[4096];
                while (true)
                {
                    int n = await p.ReadAsync(buf); if (n == 0) break;
                    var a = Encoding.UTF8.GetBytes(Answer(Encoding.UTF8.GetString(buf, 0, n)));
                    for (int k = 0; k < a.Length; k += 7001) await p.WriteAsync(a.AsMemory(k, Math.Min(7001, a.Length - k)));
                }
            }
            catch (IOException) { } catch (ObjectDisposedException) { }
    });
    var c1 = new SoundpadClient(name, 200); int changes = 0, links = 0, lost = 0; Snapshot? got = null;
    c1.Changed += x => { got = x; Interlocked.Increment(ref changes); }; c1.Linked += v => { if (v) links++; else lost++; };
    c1.Start();
    async Task<bool> Until(Func<bool> f) { for (int k = 0; k < 150 && !f(); k++) await Task.Delay(20); return f(); }
    Check("600 sons lus", await Until(() => got != null) && got!.Cats.Sum(x => x.Sounds.Count) == 600 && got.Library.Count == 600 && got.Cats[0].Icon == "QUJD" && !got.Trial);
    shift = 3; c1.Play("Cat5", @"C:\é5-10.mp3", "é5-10", true, false);
    Check("liste retriée : bon son quand même", await Until(() => log.Count > 0) && log[0] == "DoPlaySoundFromCategory(7, 8, true, false)", log.FirstOrDefault());
    Check("changement détecté", await Until(() => changes >= 2));
    await Task.Delay(500); Check("pas de fausse alerte", changes == 2, changes);
    shift = 0; log.Clear(); c1.PlayFile(@"C:\é2-4.mp3", "é2-4", true, true);
    Check("perso : joué depuis la bibliothèque", await Until(() => log.Count > 0) && log[0] == "DoPlaySound(105, true, true)", log.FirstOrDefault());
    bool? done = null; c1.Create("Best \"of\"", new[] { @"C:\é3-1.mp3", @"C:\é1-7.mp3" }, ok => done = ok);
    Check("copie dans Soundpad", await Until(() => done != null) && done == true && board[^1].Item1 == "Best of" && board[^1].Item2.SequenceEqual(new[] { "é3-1", "é1-7" }), string.Join(' ', log));
    c1.AddSounds("Cat0", new[] { @"C:\é9-9.mp3", @"C:\é0-0.mp3" });
    Check("ajout sans doublon, visible au retour", await Until(() => got!.Cats[0].Sounds.Count == 51) && got!.Cats[0].Sounds[^1].Label == "é9-9");
    bool? moved = null; c1.Move("Cat2", "Cat3", @"C:\é2-7.mp3", "é2-7", ok => moved = ok);
    Check("son déplacé", await Until(() => moved != null) && moved == true && !board[2].Item2.Contains("é2-7") && board[3].Item2.Contains("é2-7") && board[2].Item2.Count == 49, string.Join(' ', log.TakeLast(4)));
    moved = null; c1.Move("", "Cat4", @"C:\é2-8.mp3", "é2-8", ok => moved = ok);
    Check("son copié", await Until(() => moved != null) && moved == true && board[2].Item2.Contains("é2-8") && board[4].Item2.Contains("é2-8"));
    string? said = null; c1.Failed += x => said = x; greedy = true; moved = null; c1.Move("Cat2", "Cat5", @"C:\é2-9.mp3", "é2-9", ok => moved = ok);
    Check("retrait trop large : annulé et dit", await Until(() => moved != null) && moved == false && board[2].Item2.Contains("é2-9") && board[5].Item2.Contains("é2-9") && said!.Contains("annulé"), said);
    live!.Dispose();
    Check("reconnexion", await Until(() => lost == 1 && links == 2), $"{lost} {links}");
    c1.Dispose();
}
Console.WriteLine($"{count - fails}/{count} vérifications réussies");
return fails == 0 ? 0 : 1;

sealed class Fake : IOutput
{
    public string? Played, Selected; public int Plays, Stops, Muted; public bool Forced; public string Last = "";
    public void Show(object m) => Last = m.ToString()!;
    public void Play(Profile p, string l) { Played = p.cat + "/" + l; Plays++; }
    public void StopSounds() => Stops++;
    public void SelectCategory(string c) => Selected = c;
    public void SystemMute() => Muted++;
    public void SelectorOpen(bool o) { }
    public void ForceRelease() => Forced = true;
    public void ActiveChanged() { }
    public void ToggleQuiet() { }
    public int Pins; public void TogglePin() => Pins++;
    public static List<Profile> Profiles(int n) => Enumerable.Range(0, n).Select(k => new Profile { id = k, n = "P" + k, cat = "Cat" + k, s = Enumerable.Range(1, 9).Select(q => "son" + q).ToArray() }).ToList();
}
