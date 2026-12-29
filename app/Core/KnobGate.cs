namespace SoundKnob;

// Décide si un ordre de volume Windows vient du knob MSI (à bloquer) ou d'ailleurs (à laisser passer).
// Le rapport HID du clavier et l'ordre injecté par Windows arrivent à quelques ms d'écart, dans un ordre
// variable. Un ordre sans rapport connu est donc retenu un court instant : si le rapport MSI arrive,
// il est abandonné ; sinon il est réémis à l'identique.
public sealed class KnobGate
{
    const double ReportWindowMs = 250, DeferMs = 60;
    sealed class Deferred { public int Vk; public double Time; public bool Up; }
    readonly List<(int Vk, double Time)> pending = new();
    readonly List<Deferred> deferred = new();
    readonly HashSet<int> held = new();

    public static int VkOf(int usage) => usage switch { 0xE9 => 0xAF, 0xEA => 0xAE, 0xE2 => 0xAD, _ => 0 };

    public void OnMsiReport(int usage, double now)
    {
        int vk = VkOf(usage);
        if (vk == 0) return;
        var late = deferred.Find(d => d.Vk == vk);
        if (late == null) { pending.Add((vk, now)); return; }
        deferred.Remove(late);
        if (!late.Up) held.Add(vk);
    }

    /// <summary>Vrai si l'ordre doit être avalé (définitivement ou en attente).</summary>
    public bool ShouldBlock(int vk, bool down, bool injected, double now)
    {
        if (!injected) return false; // touches de volume du PC portable
        pending.RemoveAll(p => now - p.Time > ReportWindowMs);
        var waiting = deferred.FindLast(d => d.Vk == vk && !d.Up);
        if (!down)
        {
            if (held.Remove(vk)) return true;
            if (waiting == null) return false;
            waiting.Up = true;
            return true;
        }
        int i = pending.FindIndex(p => p.Vk == vk);
        if (i >= 0) { pending.RemoveAt(i); held.Add(vk); return true; }
        if (!held.Contains(vk) && waiting == null) deferred.Add(new Deferred { Vk = vk, Time = now });
        return true;
    }

    /// <summary>Ordres d'un autre appareil à réémettre (Up : relâchement compris).</summary>
    public List<(int Vk, bool Up)> TakeExpired(double now)
    {
        var due = deferred.Where(d => now - d.Time > DeferMs).ToList();
        deferred.RemoveAll(due.Contains);
        return due.Select(d => (d.Vk, d.Up)).ToList();
    }

    public void Reset() { pending.Clear(); deferred.Clear(); held.Clear(); }
}
