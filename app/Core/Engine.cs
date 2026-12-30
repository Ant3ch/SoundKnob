namespace SoundKnob;

/// <summary>Ce que le moteur demande au reste de l'application.</summary>
public interface IOutput
{
    void Show(object message);                       // vers l'affichage en jeu
    void Play(Profile p, string label);
    void StopSounds();
    void SelectCategory(string category);
    void SystemMute();
    void SelectorOpen(bool open);
    void ForceRelease();
    void ActiveChanged();
    void ToggleQuiet();
    void TogglePin();                                // garder la soundboard affichée, ou la ranger
}

/// <summary>Course du knob, validation et rôle des touches. Le temps est fourni par l'appelant.</summary>
public sealed class Engine(IOutput output)
{
    const double StuckMs = 4000, DoubleMs = 400;
    double lastClick = double.NegativeInfinity;
    Settings s = new();
    List<Profile> list = new();
    readonly Random random = new();
    int turn, acc;
    double lastNotch = double.NegativeInfinity, lastStep = double.NegativeInfinity, validateAt = double.PositiveInfinity, calmAt = double.PositiveInfinity;
    bool used, moved, stuckGuard;
    string? last;

    public int Sel { get; private set; }
    public int Act { get; private set; }
    public bool Open { get; private set; }
    public IReadOnlyList<Profile> Profiles => list;
    public Profile? Active => Act < list.Count ? list[Act] : null;
    public bool Busy => Open || calmAt < double.PositiveInfinity;

    public void Configure(Settings settings, List<Profile> profiles, int activeId)
    {
        s = settings;
        int id = Active?.id ?? activeId;
        list = profiles;
        Act = Math.Max(0, list.FindIndex(p => p.id == id));
        Sel = Act;
        turn = Act;
        acc = 0;
        Close();
    }

    void Close()
    {
        Open = false;
        validateAt = double.PositiveInfinity;
        output.SelectorOpen(false);
    }

    /// <param name="held">Le knob ou la touche est tenu : la validation attend le relâchement.</param>
    public void Notch(int d, bool held, double now)
    {
        if (list.Count == 0) { output.Show(new { t = "empty" }); return; }
        if (s.inv) d = -d;
        if (now - lastNotch > 300) used = false;
        if (now - lastNotch > s.forget || Math.Sign(acc) == -d) acc = 0;
        lastNotch = now;
        int need = Math.Max(1, s.crans);
        if (!(s.burst && used))
        {
            acc += d;
            if (Math.Abs(acc) >= need)
            {
                if (now - lastStep < s.gap) acc = d * need;
                else
                {
                    int next = Sel + d;
                    acc = 0;
                    used = true;
                    lastStep = now;
                    if (s.loop || next >= 0 && next < list.Count)
                    {
                        turn += d;
                        Sel = (next + list.Count) % list.Count;
                        moved = true;
                    }
                }
            }
        }
        if (!Open) { Open = true; output.SelectorOpen(true); }
        stuckGuard = held && s.rel;
        validateAt = now + (stuckGuard ? StuckMs : s.dwell);
        calmAt = now + Math.Min(s.forget, s.dwell);
        output.Show(new { t = "turn", sel = Sel, dir = d, turn, acc, held = stuckGuard });
    }

    public void Release()
    {
        if (Open && s.rel) Validate();
    }

    /// <summary>Appui court. Juste après un choix, c'est presque toujours une validation arrivée trop tard : on l'ignore.</summary>
    public void Click(double now)
    {
        if (!Open)
        {
            if (now - lastNotch < s.dwell + 1000) return;
            if (s.dbl == "pin" && now - lastClick < DoubleMs)
            {
                lastClick = double.NegativeInfinity;
                if (s.tap == "muet") output.SystemMute(); // annule le muet du premier appui
                output.TogglePin();
                return;
            }
            lastClick = now;
            if (s.tap == "muet") output.SystemMute();
            else if (s.tap == "stop") output.StopSounds();
        }
        else if (s.click == "muet") output.SystemMute();
        else if (s.click == "annule") Cancel();
        else Validate();
    }

    public void ModeToggled(bool profiles, double now = double.PositiveInfinity)
    {
        output.Show(new { t = "mode", on = profiles });
        // deux clics rapprochés reviennent au mode de départ : il ne reste que l'effet du double appui
        if (s.dbl == "pin" && now - lastClick < DoubleMs && now - lastNotch > DoubleMs) { lastClick = double.NegativeInfinity; output.TogglePin(); }
        else lastClick = now;
    }

    public void Tick(double now)
    {
        if (now >= calmAt) { calmAt = double.PositiveInfinity; if (acc != 0) { acc = 0; output.Show(new { t = "calm" }); } }
        if (now >= validateAt)
        {
            if (stuckGuard) output.ForceRelease();
            Validate();
        }
    }

    void Validate()
    {
        bool changed = Act != Sel;
        acc = 0;
        Act = Sel;
        Close();
        output.Show(new { t = "ok", act = Act, changed });
        if (changed || moved) output.ActiveChanged();
        moved = false;
        if (changed && s.follow && Active is { } p) output.SelectCategory(p.cat);
    }

    void Cancel()
    {
        turn += Act - Sel;
        Sel = Act;
        acc = 0;
        moved = false;
        Close();
        output.Show(new { t = "cancel", sel = Sel, turn });
    }

    /// <summary>Choisit une soundboard depuis la fenêtre, ou parce que son jeu est passé devant.</summary>
    public void Choose(int id)
    {
        int index = list.FindIndex(p => p.id == id);
        if (index >= 0) Pick(index);
    }

    void Pick(int index)
    {
        int d = index - Sel, n = list.Count;
        if (Math.Abs(d) * 2 > n) d -= Math.Sign(d) * n;
        turn += d;
        Sel = index;
        output.Show(new { t = "turn", sel = Sel, dir = d < 0 ? -1 : 1, turn, acc = 0, held = false });
        Validate();
    }

    public void Key(string key)
    {
        var p = Active;
        if (p == null) { output.Show(new { t = "empty" }); return; }
        if (!s.fn.TryGetValue(key, out var action)) { PlayOn(p, key); return; }
        switch (action)
        {
            case "mute": output.StopSounds(); break;
            case "again": if (last != null) PlayOn(p, last); break;
            case "dice":
                var keys = "123456789".Select(c => c.ToString()).Where(k => !s.fn.ContainsKey(k) && !string.IsNullOrEmpty(p.SoundOn(k))).ToList();
                if (keys.Count > 0) PlayOn(p, keys[random.Next(keys.Count)]);
                break;
            case "quiet": output.ToggleQuiet(); return;
            case "pin": output.TogglePin(); return;
            case "next": Pick((Sel + 1) % list.Count); break;
            case "prev": Pick((Sel + list.Count - 1) % list.Count); break;
            case var a when a.Length > 1 && a[0] == 'p' && int.TryParse(a[1..], out var id):
                int index = list.FindIndex(x => x.id == id);
                if (index >= 0) Pick(index);
                break;
        }
        output.Show(new { t = "act", k = key, f = action });
    }

    void PlayOn(Profile p, string key)
    {
        var label = p.SoundOn(key);
        if (string.IsNullOrEmpty(label)) return;
        last = key;
        output.Play(p, label);
        output.Show(new { t = "hit", k = key });
    }

    static bool IsBoard(string action) => action.Length > 1 && action[0] == 'p' && char.IsDigit(action[1]);

    /// <summary>Touches à intercepter pour le profil actif.</summary>
    public HashSet<string> BoundKeys()
    {
        var keys = s.fn.Where(f => f.Value != "none" && !(IsBoard(f.Value) && list.All(p => "p" + p.id != f.Value))).Select(f => f.Key).ToHashSet();
        if (Active is not { } p) return keys;
        for (int k = 1; k <= 9; k++) if (p.s[k - 1] != "" && !s.fn.ContainsKey(k.ToString())) keys.Add(k.ToString());
        foreach (var (k, v) in p.m) if (v != "" && !s.fn.ContainsKey(k)) keys.Add(k);
        return keys;
    }
}
