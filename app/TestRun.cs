using Microsoft.Web.WebView2.Core;
using System.Drawing.Imaging;

namespace SoundKnob;

/// <summary>Contrôle visuel dans un petit coin de l'écran, devant un fond neutre. Aucun son joué, focus jamais pris.</summary>
sealed class TestRun(string folder, App app, bool fake)
{
    static readonly Rectangle Zone = new(Screen.PrimaryScreen!.WorkingArea.Right - 740, Screen.PrimaryScreen.WorkingArea.Bottom - 470, 720, 450);
    public List<Rectangle> Areas { get; } = new() { Zone };

    [System.Runtime.InteropServices.DllImport("user32", EntryPoint = "keybd_event")] static extern void Keybd(byte vk, byte scan, uint flags, UIntPtr extra = default);

    sealed class Back : Form
    {
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000088; return p; } }
    }

    static async Task Loaded(WebWindow w) { for (int k = 0; k < 200 && !w.Ready; k++) await Task.Delay(50); await Task.Delay(600); }

    public async void Start()
    {
        Directory.CreateDirectory(folder);
        var log = new List<string>();
        using var back = new Back { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = Zone, BackColor = Color.FromArgb(58, 110, 92), ShowInTaskbar = false };
        try
        {
            for (int k = 0; k < (Environment.GetEnvironmentVariable("SK_PART") == "f" ? 10 : 100) && !(app.Linked && app.Config.P.Count > 0); k++) await Task.Delay(50);
            log.Add($"Soundpad relié : {app.Linked}, {app.Config.P.Count} catégories, sur le knob : {string.Join(", ", app.Config.P.Where(p => !p.off).Select(p => $"{p.n} ({p.t})"))}");
            if (fake) { await (Environment.GetEnvironmentVariable("SK_PART") switch { "c" => Moves(log), "d" => Extras(log), "e" => Alone(log), "f" => Late(log), _ => Many(log) }); goto end; }
            if (Environment.GetEnvironmentVariable("SK_PART") == "b") goto partB;
            var boot = System.Diagnostics.Stopwatch.StartNew();
            while (!app.Overlays[0].Warm && boot.ElapsedMilliseconds < 8000) await Task.Delay(20);
            log.Add($"prêt après {boot.ElapsedMilliseconds} ms");
            back.Show();
            var front = Native.GetForegroundWindow();
            void Shot(string name)
            {
                using var b = new Bitmap(Zone.Width, Zone.Height);
                using (var g = Graphics.FromImage(b)) g.CopyFromScreen(Zone.Location, Point.Empty, Zone.Size);
                b.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
            async Task Turn() { for (int k = 0; k < app.Config.S.crans; k++) { app.OnInput(new(InputKind.Notch, 1, true)); await Task.Delay(45); } }
            // Délai entre le premier cran et l'affichage, mesuré à l'écran.
            Color Pixel() { using var b = new Bitmap(1, 1); using var g = Graphics.FromImage(b); g.CopyFromScreen(Zone.X + Zone.Width / 2, Zone.Y + Zone.Height / 2 + 30, 0, 0, new Size(1, 1)); return b.GetPixel(0, 0); }
            async Task<double> Delay()
            {
                var before = Pixel(); var sw = System.Diagnostics.Stopwatch.StartNew();
                app.OnInput(new(InputKind.Notch, 1, true));
                while (Pixel() == before && sw.ElapsedMilliseconds < 3000) await Task.Delay(1);
                return sw.Elapsed.TotalMilliseconds;
            }
            app.Config.S.padMode = "never"; app.Republish(); await Task.Delay(300);
            var times = new List<double>();
            for (int k = 0; k < 5; k++) { times.Add(await Delay()); app.OnInput(new(InputKind.Release)); await Task.Delay(1300); }
            log.Add("délai d'apparition : " + string.Join(", ", times.Select(x => $"{x:F0} ms")));
            app.Config.S.padMode = "hold"; app.Republish(); await Task.Delay(300);
            // le mouvement, image par image, puis l'aperçu en gardant le knob appuyé
            app.OnInput(new(InputKind.Notch, 1, true)); await Task.Delay(90); Shot("a1");
            app.OnInput(new(InputKind.Notch, 1, true)); app.OnInput(new(InputKind.Notch, 1, true)); await Task.Delay(35); Shot("a2"); await Task.Delay(400); Shot("a3");
            app.OnInput(new(InputKind.Release)); await Task.Delay(1000); Shot("a4"); log.Add($"après le choix, écran libre : {!app.Overlays[0].OnScreen}");
            app.OnInput(new(InputKind.Peek, 1)); await Task.Delay(400); Shot("a5"); app.OnInput(new(InputKind.Peek)); await Task.Delay(700); log.Add($"après l'aperçu, écran libre : {!app.Overlays[0].OnScreen}");
            app.Config.S.quiet = true; app.Republish(); await Task.Delay(900); await Turn(); await Task.Delay(350); Shot("a6"); app.OnInput(new(InputKind.Release)); await Task.Delay(700); app.Config.S.quiet = false; app.Republish(); await Task.Delay(900);
            log.Add($"profil actif : {app.Engine.Active?.n}, affichage caché ensuite : {!app.Overlays[0].OnScreen}, focus gardé : {front == Native.GetForegroundWindow()}");
            int n = 7;
            foreach (var (style, layout) in new[] { ("rythme", "band"), ("oblique", "band"), ("machine", "band"), ("gommettes", "band"), ("vitre", "wheel"), ("vitre", "list"), ("vitre", "caro"), ("rythme", "wheel"), ("oblique", "wheel") })
            {
                (app.Config.S.style, app.Config.S.layout) = (style, layout); app.Republish(); await Task.Delay(1000);
                await Turn(); await Task.Delay(400); Shot("a" + n++);
                app.OnInput(new(InputKind.Release)); await Task.Delay(550);
            }
            log.Add("erreurs affichage : " + await app.Overlays[0].Run("JSON.stringify(window.__err||[])"));
            (app.Config.S.style, app.Config.S.layout) = ("vitre", "band"); app.Republish();
            back.Hide();
            if (Environment.GetEnvironmentVariable("SK_PART") == "a") goto end;
            partB:
            // Vraie touche, sans effet dans les autres logiciels : F13 = profil suivant.
            app.Config.S.fn["F13"] = "next"; app.Config.S.block["F13"] = true; app.Republish();
            var was = app.Engine.Act;
            Keybd(0x7C, 0x64, 0); Keybd(0x7C, 0x64, 2); await Task.Delay(300);
            log.Add($"touche F13 réelle : profil {was} -> {app.Engine.Act}");
            var w = app.OpenSettings(quiet: true); await Loaded(w);
            n = 1;
            foreach (var js in new[]
            {
                "1", "document.querySelector('[data-do=next]').click()", "document.querySelector('[data-do=next]').click()", "document.querySelector('[data-do=next]').click()", "document.querySelector('[data-do=next]').click()",
                "document.querySelector('[data-cat=\"0\"]').click();document.querySelector('.kb').click()",
                "document.querySelector('[data-rekey]').click();document.dispatchEvent(new KeyboardEvent('keydown',{code:'F8',key:'F8',bubbles:true}));capture({l:p().all[1]})",
                "document.dispatchEvent(new KeyboardEvent('keydown',{code:'Numpad8',key:'8',bubbles:true}))",
                "document.querySelector('[data-view=regl]').click()",
                "document.querySelector('[data-pg=ecran]').click()", "document.querySelector('[data-step=\"1\"]').click()", "document.querySelector('[data-pg=touches]').click()", "document.querySelector('[data-pg=app]').click()",
            })
            {
                await w.Run(js); await Task.Delay(450);
                using var f = File.Create(Path.Combine(folder, $"b{n++}.png"));
                await w.Snapshot(f);
            }
            await w.Run("document.querySelector('[data-pg=knob]').click();let r=document.querySelector('[data-s=crans]');r.value=7;r.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('[data-pg=ecran]').click();let q=document.querySelector('[data-s=ease]');q.value='ressort';q.dispatchEvent(new Event('change',{bubbles:true}))");
            await Task.Delay(1000);
            var disk = new Store(app.DataFolder).Load();
            log.Add($"réglages enregistrés : animation {disk.S.ease}, course {disk.S.crans}, touche 8 : {disk.P[0].s[7]}, accueil fini : {disk.Done}, profils {string.Join(", ", disk.P.Select(p => p.cat + (p.miss ? " PERDU" : "")))}");
            log.Add("erreurs réglages : " + await w.Run("JSON.stringify(window.__err||[])"));
        end:;
        }
        catch (Exception e) { log.Add("ERREUR " + e); }
        File.WriteAllLines(Path.Combine(folder, "test.txt"), log);
        app.ExitThread();
    }

    /// <summary>50 catégories et version payante, avec un faux Soundpad.</summary>
    async Task Many(List<string> log)
    {
        var w = app.OpenSettings(quiet: true); await Loaded(w);
        int n = 1;
        async Task Do(string js, int wait = 350)
        {
            await w.Run(js); await Task.Delay(wait);
            using var f = File.Create(Path.Combine(folder, $"b{n++}.png"));
            await w.Snapshot(f);
        }
        const string next = "document.querySelector('[data-do=next]').click();";
        string Type(string id, string v) => $"{{const e=document.querySelector('#{id}');e.value='{v}';e.dispatchEvent(new Event('input',{{bubbles:true}}))}}";
        await Do(next);
        await Do(Type("hfind", "rage") + "document.querySelectorAll('#hello [data-h]')[0].click();document.querySelectorAll('#hello [data-h]')[2].click();" + Type("hfind", "") + "document.querySelectorAll('#hello [data-h]')[0].click()", 600);
        log.Add("choisies : " + string.Join(", ", app.Config.P.Where(p => !p.off).Select(p => p.n)) + " ; défilent : " + app.Engine.Profiles.Count);
        await w.Run("document.querySelector('[data-do=skip]').click()");
        await Do("document.querySelector('[data-cat=\"0\"]').click()");
        await Do("document.querySelector('[data-do=new]').click();" + Type("sfind", "films son"));
        await Do(Type("sname", "Best of") + "document.querySelectorAll('#sheet [data-u]')[1].click();" + Type("sfind", "rage son 11-") + "document.querySelectorAll('#sheet [data-u]')[2].click()");
        await Do("document.querySelector('#sheet [data-do=ok]').click()", 700);
        var own = app.Config.P.Single(p => p.n == "Best of");
        log.Add($"perso : {string.Join(", ", own.all)} ; sur le knob : {!own.off} ; dans Soundpad : {own.own == null}");
        await w.Run("document.querySelector('[data-menu]').click();document.querySelector('[data-b=mirror]').click()"); await Task.Delay(2500);
        log.Add($"après copie : liée à « {own.cat} », {own.t} sons, exemplaires : {app.Config.P.Count(p => p.n == "Best of")}");
        await w.Run("document.querySelector('[data-do=addto]').click();document.querySelectorAll('#sheet [data-u]')[5].click();document.querySelector('#sheet [data-do=ok]').click()");
        await Task.Delay(2500);
        await Do("1");
        log.Add($"son ajouté depuis SoundKnob : {own.t} sons, {own.all[^1]}");
        await w.Run("document.querySelector('[data-side=\"0\"]').click()"); await Task.Delay(500);
        log.Add("après retrait du knob : " + string.Join(", ", app.Config.P.Where(p => !p.off).Select(p => p.n)));
        // vérification du clavier, avec de faux signaux
        await w.Run("checkStart();post({t:'checking',on:false})"); await Task.Delay(300);
        await Do("var F=(k,o)=>IN.check({k,...o}),V=(v,m)=>F('vol',{v,mute:!!m}),K=u=>F('knob',{u});V(40);K(0xE9);V(42);K(0xE9);V(44);K(0xE9);V(46)", 1700);
        await w.Run("V(46);K(0xE2);K(0xE9);K(0xE9);K(0xE9);IN.live({k:'ok',id:0})"); await Task.Delay(1700);
        await w.Run("K(0xE2);for(let i=0;i<20;i++)K(0xEA);V(44);IN.live({k:'ok',id:0})"); await Task.Delay(1700);
        await w.Run("K(0xE2);V(44,1);K(0xE2);V(44,0)"); await Task.Delay(1200);
        await w.Run("IN.live({k:'play',label:'essai'})"); await Task.Delay(1800);
        await Do("dispatchEvent(new KeyboardEvent('keydown',{code:'Numpad5',key:'5'}))", 1200);
        log.Add("vérification : " + await w.Run("JSON.stringify(ck_.res)") + " (attendu : tout vrai sauf la rotation rapide, dont le volume a bougé)");
        await w.Run("checkStop()");
        var vol = Volume.Read(); log.Add($"volume lu : {(vol == null ? "NON" : "oui")}");
        // l'état d'un verrou est-il lisible après coup ? (Arrêt défil, remis aussitôt)
        bool Lock() => (Native.GetKeyState(0x91) & 1) != 0;
        bool l0 = Lock(); Keybd(0x91, 0x46, 0); Keybd(0x91, 0x46, 2); await Task.Delay(400); bool l1 = Lock(); Keybd(0x91, 0x46, 0); Keybd(0x91, 0x46, 2); await Task.Delay(400);
        log.Add($"verrou relu : {l1 != l0 && Lock() == l0}");
        app.Report(Path.Combine(folder, "diag.zip"));
        using (var z = System.IO.Compression.ZipFile.OpenRead(Path.Combine(folder, "diag.zip"))) log.Add("diagnostic : " + string.Join(", ", z.Entries.Select(e => $"{e.Name} {e.Length}")));
        var path = Path.Combine(folder, "essai.soundknob");
        Store.Export(path, app.Config); app.Config.S.crans = 11; app.Config.P.Clear();
        bool read = app.Import(path); await Task.Delay(800);
        log.Add($"export puis import : {read}, course {app.Config.S.crans}, sur le knob : {string.Join(", ", app.Config.P.Where(p => !p.off).Select(p => p.n))}, copie de sécurité : {File.Exists(Path.Combine(app.DataFolder, "avant-import.soundknob"))}");
        log.Add("erreurs : " + await w.Run("JSON.stringify(window.__err||[])"));
    }

    /// <summary>Sous-catégories, sélection + touche, touche pour y aller, glisser, knob vide.</summary>
    async Task Moves(List<string> log)
    {
        app.Config.Done = true; app.Republish();
        var w = app.OpenSettings(quiet: true); await Loaded(w);
        int n = 1;
        async Task Do(string js, int wait = 400) { await w.Run(js); await Task.Delay(wait); using var f = File.Create(Path.Combine(folder, $"b{n++}.png")); await w.Snapshot(f); }
        string Cat(string name) => $"document.querySelector(`[data-row=\"${{P.findIndex(q=>q.n=='{name}')}}\"]`)";
        const string key = "var KD=(code,key)=>document.body.dispatchEvent(new KeyboardEvent('keydown',{code,key,bubbles:true,cancelable:true}));";
        Profile Of(string name) => app.Config.P.Single(p => p.n == name);
        await Do(key + $"{Cat("Memes")}.querySelector('.go').click()");
        app.OnInput(new(InputKind.Notch, 1, false)); await Task.Delay(500);
        log.Add($"knob vide, à l'écran : {await app.Overlays[0].Run("document.querySelector('.touches').innerText")} ; visible : {app.Overlays[0].OnScreen}");
        await Task.Delay(2600); log.Add($"puis écran libre : {!app.Overlays[0].OnScreen}");
        await Do($"document.querySelector('.note .btn').click();{Cat("Films 1")}.querySelector('.side').click()", 600);
        // un son choisi puis une touche
        await Do("document.querySelectorAll('.snd .n')[1].click()");
        await Do("KD('KeyK','k')", 500);
        log.Add($"sélection + K : {Of("Memes").m.GetValueOrDefault("KeyK")} ; touches retenues : {app.Engine.BoundKeys().Contains("KeyK")}");
        await w.Run("document.querySelectorAll('.snd .n')[1].click();KD('Delete','Delete')"); await Task.Delay(500);
        log.Add($"Suppr retire la touche : {!Of("Memes").m.ContainsKey("KeyK")}");
        // touche pour y aller
        await w.Run($"{Cat("Films 1")}.querySelector('.go').click();document.querySelector('[data-menu]').click()"); await Do("1");
        await Do("document.querySelector('#pop [data-cap]').click()"); await Do("KD('F14','F14')", 600);
        await Task.Delay(300); Keybd(0x7D, 0x65, 0); Keybd(0x7D, 0x65, 2); await Task.Delay(500);
        log.Add($"touche F14 réelle : {app.Engine.Active?.n}"); await Do("1");
        // glisser, avec de vrais évènements de la page
        string Drag(string label, string to, bool ctrl = false) => $"{{const dt=new DataTransfer(),s=[...document.querySelectorAll('.snd')].find(x=>p().all[x.dataset.l]=='{label}'),c={Cat(to)};const ev=(e,t)=>e.dispatchEvent(new DragEvent(t,{{bubbles:true,cancelable:true,dataTransfer:dt,ctrlKey:{(ctrl ? "true" : "false")}}}));ev(s,'dragstart');ev(c,'dragover');ev(c,'drop');}}";
        await w.Run($"{Cat("Memes")}.querySelector('.go').click()"); await Task.Delay(300);
        await Do(Drag("Memes son 0-4", "Films 1"), 1800);
        log.Add($"déplacé vers la sous-catégorie : source {Of("Memes").all.Contains("Memes son 0-4")}, arrivée {Of("Films 1").all.Contains("Memes son 0-4")} (attendu False, True)");
        await w.Run(Drag("Memes son 0-6", "Rage", true)); await Task.Delay(1500);
        log.Add($"copié avec Ctrl : source {Of("Memes").all.Contains("Memes son 0-6")}, arrivée {Of("Rage").all.Contains("Memes son 0-6")} (attendu True, True)");
        await w.Run("post({t:'new',name:'Perso A',urls:[LIB[0][0],LIB[1][0]],mirror:false});post({t:'new',name:'Perso B',urls:[LIB[2][0]],mirror:false})"); await Task.Delay(900);
        await w.Run($"{Cat("Perso A")}.querySelector('.go').click()"); await Task.Delay(300);
        await w.Run("var LL=p().all[0]"); await w.Run(Drag("LL", "Perso B").Replace("=='LL'", "==LL")); await Task.Delay(700);
        log.Add($"entre personnalisées : A {Of("Perso A").t}, B {Of("Perso B").t} (attendu 1, 2)");
        await Do("TRIAL=true;" + Drag("x", "Rage").Replace("=='x'", "==p().all[0]"), 300);
        await w.Run("document.querySelector('[data-view=regl]').click()"); await Do("document.querySelector('[data-pg=knob]').click()");
        log.Add("erreurs : " + await w.Run("JSON.stringify(window.__err||[])") + await app.Overlays[0].Run("JSON.stringify(window.__err||[])"));
    }

    /// <summary>Mot d'accueil, volume des sons, soundboard par jeu, jeu en administrateur.</summary>
    async Task Extras(List<string> log)
    {
        File.WriteAllText(Path.Combine(app.DataFolder, "mot.txt"), "Salut l’ami\n\nPremière ligne <b>du mot</b>.\nDeuxième ligne.");
        var w = app.OpenSettings(quiet: true); await Loaded(w);
        int n = 1;
        async Task Do(string js, int wait = 400) { await w.Run(js); await Task.Delay(wait); using var f = File.Create(Path.Combine(folder, $"b{n++}.png")); await w.Snapshot(f); }
        async Task Over(string name) { using var f = File.Create(Path.Combine(folder, name)); await app.Overlays[0].Snapshot(f); }
        Task<string> Text() => app.Overlays[0].Run("document.querySelector('#pad').innerText");
        const string key = "var KD=(code,key)=>document.body.dispatchEvent(new KeyboardEvent('keydown',{code,key,bubbles:true,cancelable:true}));";
        await Do(key);
        log.Add("mot d'accueil : " + await w.Run("document.querySelector('.word').innerText"));
        await Do("document.querySelector('[data-do=wordok]').click()");
        log.Add("puis accueil normal : " + await w.Run("document.querySelector('#hello h2').innerText") + ", fenêtre fermée " + await w.Run("document.querySelector('#sheet').hidden"));
        await w.Run("document.querySelector('[data-do=skip]').click();P.slice(0,3).forEach(q=>q.off=false);save();sons()"); await Task.Delay(600);
        await Do("document.querySelector('[data-view=regl]').click();document.querySelector('[data-pg=info]').click()");
        await Do("document.querySelector('[data-do=word]').click()");
        log.Add("rouvert depuis À propos : " + await w.Run("document.querySelector('.word h2').innerText"));
        await w.Run("document.body.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',code:'Escape',bubbles:true}))"); log.Add("fermé avec Échap : " + await w.Run("document.querySelector('#sheet').hidden")); await w.Run("document.querySelector('[data-pg=knob]').click()");
        // volume
        await Do("document.querySelector('[data-view=regl]').click();document.querySelector('[data-hold=vol]').click()");
        await Do("KD('AltRight','AltGraph')");
        log.Add($"touche du volume : {app.Config.S.vol} ({app.Config.S.volC})");
        int act = app.Engine.Act;
        for (int k = 0; k < 5; k++) app.OnInput(new(InputKind.Volume, 1));
        await Task.Delay(600);
        log.Add($"volume monté de 5 crans depuis 50 : {await Text()} ; soundboard inchangée : {app.Engine.Act == act} ; visible {app.Overlays[0].OnScreen}"); await Over("a1.png");
        for (int k = 0; k < 30; k++) app.OnInput(new(InputKind.Volume, -1));
        await Task.Delay(400); log.Add("volume au minimum : " + await Text());
        await Task.Delay(1900); log.Add($"puis écran libre : {!app.Overlays[0].OnScreen}");
        app.OnInput(new(InputKind.Peek, 1)); await Task.Delay(500); log.Add("les touches reviennent : " + (await Text()).Contains(app.Engine.Active!.n)); app.OnInput(new(InputKind.Peek, 0)); await Task.Delay(500);
        // jeu
        var board = app.Engine.Profiles[2];
        await w.Run($"document.querySelector('[data-view=sons]').click();cur=P.findIndex(q=>q.id=={board.id});sons();document.querySelector('#list [data-menu]').click()"); await Task.Delay(700);
        log.Add($"fenêtres proposées : {await w.Run("APPS.length")}");
        await w.Run("IN.apps({list:[{n:'JeuTest',w:'Mon jeu de test'}]})"); await Do("1");
        await Do("{const e=document.querySelector('[data-game]');e.value='JeuTest';e.dispatchEvent(new Event('change',{bubbles:true}))}", 700);
        log.Add($"jeu lié : {string.Join(",", board.g)} ; enregistré après relecture : {string.Join(",", app.Config.P.Single(p => p.id == board.id).g)}");
        app.OnFront(new(10, "Autre")); log.Add($"autre programme : {app.Engine.Active!.n} (inchangé)");
        app.OnFront(new(11, "jeutest", Full: true)); await Task.Delay(500); log.Add($"jeu devant : {app.Engine.Active!.n} (attendu {board.n})");
        app.Engine.Choose(app.Engine.Profiles[0].id); app.OnFront(new(10, "Autre")); app.OnFront(new(11, "JeuTest", Full: true)); log.Add($"retour au jeu après un choix au knob : {app.Engine.Active!.n} (attendu {app.Engine.Profiles[0].n})");
        app.OnFront(new(12, "JeuTest", Full: true)); log.Add($"jeu relancé : {app.Engine.Active!.n} (attendu {board.n})");
        await w.Run("document.querySelector('[data-gout]').click()"); await Task.Delay(500); log.Add($"jeu retiré : {app.Config.P.Single(p => p.id == board.id).g.Count == 0}");
        // administrateur
        await Task.Delay(1200);
        app.OnFront(new(13, "PetiteFenetre", true, false)); await Task.Delay(300); log.Add($"fenêtre administrateur qui n'est pas un jeu : {(app.Overlays[0].OnScreen ? "ALERTE" : "rien")}");
        app.OnFront(new(14, "JeuAdmin", true, true)); await Task.Delay(700); log.Add("jeu administrateur : " + await Text()); await Over("a2.png");
        await Do("closePop();document.querySelector('[data-view=regl]').click();document.querySelector('[data-pg=app]').click()");
        log.Add("bouton proposé : " + await w.Run("!!document.querySelector('[data-do=admin]')"));
        log.Add($"nos propres droits lus : {Foreground.IsElevated(Environment.ProcessId)} (attendu {Environment.IsPrivilegedProcess}) ; programmes administrateur vus : {string.Join(", ", System.Diagnostics.Process.GetProcesses().Where(p => p.SessionId > 0 && Foreground.IsElevated(p.Id)).Select(p => p.ProcessName).Distinct().Take(8))}");
        log.Add("erreurs : " + await w.Run("JSON.stringify(window.__err||[])") + await app.Overlays[0].Run("JSON.stringify(window.__err||[])"));
    }

    /// <summary>Sans Soundpad : lecteur, dépôt de fichiers, retour de la synchro, apparence sur mesure. Casque à zéro.</summary>
    async Task Alone(List<string> log)
    {
        var sounds = Environment.GetEnvironmentVariable("SK_SONS")!;
        var ended = new List<string>(); app.Player.Ended += x => { lock (ended) ended.Add(x); }; app.Player.Failed += x => { lock (ended) ended.Add("ÉCHEC " + x); };
        string Heard() { lock (ended) { var x = string.Join(" ; ", ended); ended.Clear(); return x == "" ? "rien" : x; } }
        app.Config.S.myVol = 0; app.Player.Volume = 0; app.Config.S.@out = "both"; app.Republish();
        var w = app.OpenSettings(quiet: true); await Loaded(w);
        int n = 1;
        async Task Do(string js, int wait = 500) { await w.Run(js); await Task.Delay(wait); using var f = File.Create(Path.Combine(folder, $"b{n++:00}.png")); await w.Snapshot(f); }
        async Task Over(string name) { app.OnInput(new(InputKind.Notch, 1, Held: true)); await Task.Delay(500); using (var f = File.Create(Path.Combine(folder, name))) await app.Overlays[0].Snapshot(f); app.OnInput(new(InputKind.Release)); await Task.Delay(700); }
        Task<string> Q(string js) => w.Run(js);
        Task Drop(string selector, params string[] files) => this.Drop(w, selector, files);
        await Do("wordShut();document.querySelector('[data-do=skip]').click();P.slice(0,3).forEach(q=>q.off=false);save();sons()", 800);
        var files = Directory.GetFiles(sounds).Where(f => !f.EndsWith(".png")).Order().ToArray();
        log.Add("fichiers : " + string.Join(", ", files.Select(Path.GetFileName)));

        log.Add("— SoundKnob seul, Soundpad ouvert");
        await Do("document.querySelector('[data-view=regl]').click();document.querySelector('[data-pg=sons]').click()", 700);
        await Do("{const e=document.querySelector('[data-s=src]');e.value='solo';e.dispatchEvent(new Event('change',{bubbles:true}))}", 900);
        log.Add($"mode {app.Config.S.src}, état affiché {await Q("document.querySelector('#link').textContent")}, soundboards gardées {app.Config.P.Count(p => !p.miss)}, sorties proposées {await Q("OUTS.length")}");
        await Q("document.querySelector('[data-view=sons]').click();cur=0;sons()");
        await Drop("#list", files[0], files[1]);
        var cat = app.Config.P[0];
        log.Add($"dépôt sur « {cat.n} » : ajoutés {string.Join(", ", cat.add.Select(Path.GetFileName))}, sons {cat.t}");
        await Drop("#cats .new", files);
        var own = app.Config.P.FirstOrDefault(p => p.own != null);
        log.Add($"dépôt sur « Nouvelle soundboard » : {own?.n}, {own?.t} sons, touches {string.Join("|", own?.s ?? [])}"); await Do("1");
        await Q("closePop()");
        await Drop("#cats .new", sounds);
        log.Add("dépôt d'un dossier : " + (app.Config.P.LastOrDefault(p => p.own != null && p != own) is { } d ? $"{d.n}, {d.t} sons" : "rien")); await Q("closePop()");
        if (own == null) return;
        foreach (var label in own.all.ToList()) { app.Play(own, label); await Task.Delay(1300); log.Add($"  lu « {label} » : {Heard()}"); }

        log.Add("— envoi vers les amis");
        var cable = Player.Outputs().LastOrDefault(x => x.Contains("Voicemeeter Input") || x.Contains("CABLE Input")) ?? "";
        if (cable != "")
        {
            app.Config.S.cable = cable;
            float peak = 0; using var all = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            using var dev = all.EnumerateAudioEndPoints(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.DeviceState.Active).First(x => x.FriendlyName == cable);
            app.Play(own, own.all[0]);
            for (int k = 0; k < 24; k++) { await Task.Delay(50); peak = Math.Max(peak, dev.AudioMeterInformation.MasterPeakValue); }
            log.Add($"{cable} : niveau mesuré {peak:0.000}, {Heard()}");
            app.Config.S.cable = "Sortie débranchée"; app.Play(own, own.all[0]); await Task.Delay(1300); log.Add("sortie disparue : " + Heard()); app.Config.S.cable = "";
        }
        app.Play(own, own.all[0]); await Task.Delay(150); app.Play(own, own.all[1]); await Task.Delay(1300); log.Add("son relancé pendant un autre : " + Heard());
        app.Play(own, own.all[0]); await Task.Delay(200); app.StopSounds(); await Task.Delay(1200); log.Add("tout couper : " + Heard());
        var gone = own.all[0]; var kept = own.urls[gone]; own.urls[gone] = @"C:\ancien dossier\" + Path.GetFileName(kept); app.Play(own, gone); await Task.Delay(1300); log.Add("fichier déplacé, retrouvé par son nom : " + Heard()); own.urls[gone] = kept;
        own.urls["Perdu"] = @"C:\nulle part\perdu.mp3"; app.Play(own, "Perdu"); await Task.Delay(300); log.Add("fichier perdu : " + Heard()); own.urls.Remove("Perdu");
        for (int k = 0; k < 3; k++) app.OnInput(new(InputKind.Volume, 1));
        log.Add($"volume sans Soundpad : {app.Config.S.myVol}"); app.Config.S.myVol = 0; app.Player.Volume = 0; app.Republish();

        log.Add("— retour de la synchro");
        await Q("S.src='pad';save()"); await Task.Delay(3500);
        log.Add($"mode {app.Config.S.src} ; « {cat.n} » : {cat.t} sons, en attente {cat.add.Count} ; « {own.n} » : {own.t} sons, en attente {own.add.Count}, noms {string.Join(", ", own.all)}, touches {string.Join("|", own.s)}");
        await Q($"cur=P.findIndex(q=>q.id=={cat.id});sons()"); await Drop("#list", files[2]); await Task.Delay(2500);
        log.Add($"dépôt avec Soundpad ouvert : {cat.t} sons, en attente {cat.add.Count}"); await Do("$('#rows').scrollTop=9999");

        log.Add("— apparence");
        var png = Directory.GetFiles(sounds, "*.png")[0];
        await Drop("#list", png); log.Add($"image déposée sur « {cat.n} » : {cat.img.Length > 100}"); await Do("document.querySelector('#list [data-menu]').click()"); await Q("closePop()");
        await Do("document.querySelector('[data-view=regl]').click();document.querySelector('[data-pg=ecran]').click()", 700);
        await Over("a01.png");
        await Q("document.querySelector('[data-acc=\"#3fb950\"]').click()"); await Task.Delay(500); await Over("a02.png");
        await Q("S.quiet=true;save()"); await Task.Delay(500); await Over("a03.png"); await Q("S.quiet=false;save()");
        await Drop("#form", png); log.Add($"image de fond : {app.Config.S.bgi.Length > 100}"); await Over("a04.png");
        await Q("S.bgi='';save();regl();cssOpen=true;regl()");
        int c = 5;
        foreach (var name in new[] { "Néon", "Dégradé", "Papier", "Images rondes", "Sans fond" })
        {
            await Q($"{{const e=document.querySelector('[data-cssx]');e.value='{name}';e.dispatchEvent(new Event('change',{{bubbles:true}}))}}"); await Task.Delay(500); await Over($"a{c++:00}.png");
        }
        await Do("document.querySelector('#form').scrollTop=9999");
        await Q("S.css='} .pane { color: ';save()"); await Task.Delay(400); app.OnInput(new(InputKind.Notch, 1, Held: true)); await Task.Delay(400); log.Add("CSS cassé, sélecteur toujours visible : " + app.Overlays[0].OnScreen); app.OnInput(new(InputKind.Release));
        await Q("S.css='';S.style='rythme';S.layout='band';save()"); await Task.Delay(500); await Drop("#form", png); await Over("a10.png");
        log.Add("erreurs : " + await Q("JSON.stringify(window.__err||[])") + await app.Overlays[0].Run("JSON.stringify(window.__err||[])"));
    }

    /// <summary>Vrai dépôt, avec de vrais chemins, comme depuis l'Explorateur.</summary>
    async Task Drop(SettingsWindow w, string selector, params string[] files)
        {
            var at = System.Text.Json.JsonDocument.Parse(await w.Run($"(()=>{{const r=document.querySelector({Json.Write(selector)}).getBoundingClientRect();return[r.x+r.width/2,r.y+r.height/2]}})()")).RootElement;
            foreach (var type in new[] { "dragEnter", "dragOver", "drop" })
                await w.Cdp("Input.dispatchDragEvent", Json.Write(new { type, x = at[0].GetDouble(), y = at[1].GetDouble(), data = new { items = Array.Empty<object>(), files, dragOperationsMask = 1 } }));
            await Task.Delay(900);
        }

    /// <summary>Premier lancement sans Soundpad, puis il s'ouvre, puis il se ferme.</summary>
    async Task Late(List<string> log)
    {
        var ended = new List<string>(); app.Player.Ended += x => { lock (ended) ended.Add(x); }; app.Player.Failed += x => { lock (ended) ended.Add("ÉCHEC " + x); };
        string Heard() { lock (ended) { var x = string.Join(" ; ", ended); ended.Clear(); return x == "" ? "rien" : x; } }
        app.Config.S.myVol = 0; app.Player.Volume = 0; app.Republish();
        var w = app.OpenSettings(quiet: true); await Loaded(w);
        int n = 1;
        async Task Shot() { using var f = File.Create(Path.Combine(folder, $"b{n++:00}.png")); await w.Snapshot(f); }
        var files = Directory.GetFiles(Environment.GetEnvironmentVariable("SK_SONS")!).Where(f => !f.EndsWith(".png")).Order().ToArray();
        log.Add("accueil : " + await w.Run("document.querySelector('#hello').innerText")); await Shot();
        if (await w.Run("wordShut()") == "true") { log.Add("message affiché puis fermé"); await Task.Delay(300); await Shot(); }
        await Drop(w, "#hello", files[..3]); await Shot();
        var own = app.Config.P.Single();
        log.Add($"dépôt pendant l'accueil : {own.n}, {own.t} sons ; étape {await w.Run("step")} ; mode {app.Config.S.src}");
        await w.Run("document.querySelector('[data-do=skip]').click()"); await Task.Delay(400); await Shot();
        app.OnInput(new(InputKind.Key, Key: "1")); await Task.Delay(2500); log.Add("touche 1 : " + Heard());
        await w.Run("S.src='pad';save()"); await Task.Delay(500); log.Add("état : " + await w.Run("document.querySelector('#link').textContent"));
        for (int k = 0; k < 400 && !app.Linked; k++) await Task.Delay(50);
        await Task.Delay(3500);
        log.Add($"Soundpad ouvert : {await w.Run("document.querySelector('#link').textContent")}, {app.Config.P.Count} soundboards, la mienne {own.t} sons, en attente {own.add.Count}, touches {string.Join("|", own.s)}, encore sur le knob {!own.off}"); await Shot();
        app.OnInput(new(InputKind.Key, Key: "2")); await Task.Delay(1300); log.Add("touche 2, jouée par Soundpad seulement : " + Heard());
        for (int k = 0; k < 600 && app.Linked; k++) await Task.Delay(50);
        await Task.Delay(500);
        log.Add($"Soundpad fermé : {await w.Run("document.querySelector('#link').textContent")}, {app.Config.P.Count(p => !p.miss)} soundboards, la mienne {own.t} sons");
        app.OnInput(new(InputKind.Key, Key: "3")); await Task.Delay(1700); log.Add("touche 3, jouée par SoundKnob : " + Heard());
        log.Add("erreurs : " + await w.Run("JSON.stringify(window.__err||[])"));
    }
}
