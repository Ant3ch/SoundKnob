using System.Globalization;
using System.Text.RegularExpressions;

// Rejoue un journal réel dans KnobGate, sans toucher au clavier.
static class Replay
{
    public static string Run(string path)
    {
        var gate = new KnobGate();
        int blocked = 0, missed = 0, passed = 0, wrong = 0, leaked = 0;
        foreach (var line in File.ReadLines(path))
        {
            var time = Regex.Match(line, @"([\d,]+) ms");
            if (!time.Success) continue;
            double t = double.Parse(time.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            leaked += gate.TakeExpired(t).Count;
            var raw = Regex.Match(line, @"rapport 03-(\w\w)-00 \[MSI\]");
            if (raw.Success) gate.OnMsiReport(Convert.ToInt32(raw.Groups[1].Value, 16), t);
            var h = Regex.Match(line, @"HOOK  (Volume\w+)\s+(appuyée|relâchée) injectée=(\w+)");
            if (!h.Success) continue;
            bool injected = h.Groups[3].Value == "True";
            bool stop = gate.ShouldBlock((int)Enum.Parse<Keys>(h.Groups[1].Value), h.Groups[2].Value == "appuyée", injected, t);
            if (injected) { if (stop) blocked++; else missed++; } else { if (stop) wrong++; else passed++; }
        }
        // Un autre clavier USB (ordre injecté sans rapport MSI) doit passer.
        leaked += gate.TakeExpired(double.MaxValue).Count;
        gate.Reset();
        gate.ShouldBlock(0xAF, true, true, 1); gate.ShouldBlock(0xAF, false, true, 2);
        bool tap = gate.TakeExpired(100) is [(0xAF, true)];
        gate.ShouldBlock(0xAF, true, true, 200);
        bool hold = gate.TakeExpired(300) is [(0xAF, false)] && !gate.ShouldBlock(0xAF, false, true, 400);
        // Ordre inversé : hook avant rapport, relâchement avant ou après.
        gate.Reset();
        gate.ShouldBlock(0xAF, true, true, 1); gate.OnMsiReport(0xE9, 14);
        bool late = gate.ShouldBlock(0xAF, false, true, 20) && gate.TakeExpired(500).Count == 0;
        gate.ShouldBlock(0xAF, true, true, 600); gate.ShouldBlock(0xAF, false, true, 605); gate.OnMsiReport(0xE9, 614);
        late &= gate.TakeExpired(1000).Count == 0;
        return $"knob bloqué={blocked} raté={missed} | touches PC passées={passed} bloquées à tort={wrong} | fuites du knob={leaked} | autre clavier USB : appui={tap} maintien={hold} | ordre inversé={late}";
    }
}
