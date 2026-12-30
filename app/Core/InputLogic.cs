namespace SoundKnob;

public enum InputKind { Notch, Click, Release, Mode, Key, Peek, Volume }
public readonly record struct InputEvent(InputKind Kind, int Dir = 0, bool Held = false, string Key = "");

/// <summary>Ce que le fil d'entrée doit savoir ; remplacé d'un bloc à chaque changement.</summary>
public sealed record InputConfig(string Mode, string HoldCode, string Click, string PadOn, HashSet<string> Bound, HashSet<string> Hidden, bool Peek = false, bool OwnClick = false, string VolCode = "")
{
    public static readonly InputConfig Empty = new("press", "ControlRight", "valide", "off", new(), new());
}

/// <summary>Traduit les signaux du knob et du clavier en évènements, et décide ce qui est caché à Windows. Sans appel système.</summary>
public sealed class InputLogic(Action<InputEvent> emit)
{
    /// <summary>Knob gardé appuyé sans tourner : on montre les sons.</summary>
    public const double PeekMs = 350;
    double pressedAt;
    bool peeking;
    readonly KnobGate gate = new();
    readonly HashSet<int> eaten = new(), down = new();
    bool pressed, rotated, lastWasTurn, clickIsOurs, holdDown, holdTurned, volDown, ctrl, alt, shift;
    public volatile InputConfig Config = InputConfig.Empty;
    public volatile bool SelectorOpen, Paused;
    public bool NumLock { get; set; }
    public bool ProfileMode { get; private set; }    // mode « clic »

    bool Turning => volDown || Config.Mode switch
    {
        "always" => true,
        "hold" => holdDown,
        "click" => ProfileMode,
        _ => pressed,
    };
    bool WantClick => Config.OwnClick || Config.Mode is "press" or "click" || Config.Peek || SelectorOpen && Config.Click != "muet";

    /// <summary>Rapport du clavier MSI : E9 droite, EA gauche, E2 appui, 0 fin.</summary>
    public void OnReport(int usage, double now)
    {
        switch (usage)
        {
            case 0xE9 or 0xEA:
                lastWasTurn = true;
                if (!Turning) return;
                gate.OnMsiReport(usage, now);
                peeking = false;
                if (volDown) { if (pressed) clickIsOurs = false; emit(new(InputKind.Volume, usage == 0xE9 ? 1 : -1)); return; }
                if (pressed) rotated = true;
                if (holdDown) holdTurned = true;
                emit(new(InputKind.Notch, usage == 0xE9 ? 1 : -1, Config.Mode == "press" || Config.Mode == "hold"));
                break;
            case 0xE2:
                pressed = true;
                pressedAt = now;
                peeking = false;
                rotated = lastWasTurn = false;
                clickIsOurs = WantClick;
                if (clickIsOurs) gate.OnMsiReport(usage, now);
                break;
            case 0:
                // Tourner knob enfoncé envoie aussi une fin après chaque cran : seule la suivante est le relâchement.
                if (lastWasTurn) { lastWasTurn = false; return; }
                EndPress();
                break;
        }
    }

    void EndPress()
    {
        if (!pressed) return;
        pressed = false;
        if (peeking) { peeking = false; emit(new(InputKind.Peek)); return; }
        if (Config.Mode == "press" && rotated) emit(new(InputKind.Release));
        else if (clickIsOurs && !rotated)
        {
            if (Config.Mode == "click") { ProfileMode = !ProfileMode; emit(new(InputKind.Mode, ProfileMode ? 1 : 0)); }
            else emit(new(InputKind.Click));
        }
    }

    public void Tick(double now)
    {
        if (!pressed || rotated || peeking || !Config.Peek || !clickIsOurs || SelectorOpen || now - pressedAt < PeekMs) return;
        peeking = true;
        emit(new(InputKind.Peek, 1));
    }

    /// <summary>Filet de sécurité si le clavier n'a jamais envoyé la fin de l'appui.</summary>
    public void ForceRelease() { pressed = false; lastWasTurn = false; }

    /// <summary>Vrai si la touche doit être cachée à Windows et au jeu.</summary>
    public bool OnKey(int vk, int scan, bool ext, bool isDown, bool injected, double now)
    {
        if (vk is >= 0xAD and <= 0xAF)
        {
            bool ours = vk == 0xAD ? WantClick || pressed && clickIsOurs : Turning;
            if (isDown && !ours) return false;
            return gate.ShouldBlock(vk, isDown, injected, now);
        }
        if (vk is 0x11 or 0xA2 or 0xA3) ctrl = isDown;
        if (vk is 0x12 or 0xA4 or 0xA5) alt = isDown;
        if (vk is 0x10 or 0xA0 or 0xA1) shift = isDown;
        int id = scan | (ext ? 0x100 : 0);
        bool first = isDown ? down.Add(id) : down.Remove(id);
        if (vk == 0x90 && isDown && first) NumLock = !NumLock;

        var code = Keys.CodeOf(scan, ext);
        if (Keys.Same(code, Config.VolCode) && first) { volDown = isDown; return false; }
        if (Config.Mode == "hold" && Keys.Same(code, Config.HoldCode) && first)
        {
            holdDown = isDown;
            if (!isDown && holdTurned) emit(new(InputKind.Release));
            holdTurned = false;
            return false;
        }
        if (!isDown) return eaten.Remove(id);
        if (eaten.Contains(id)) return true;         // répétition automatique
        if (Paused || code == "") return false;

        var key = Find(code, scan, ext);
        if (key == null) return false;
        if (first) emit(new(InputKind.Key, Key: key));
        if (!Config.Hidden.Contains(key)) return false;
        eaten.Add(id);
        return true;
    }

    string? Find(string code, int scan, bool ext)
    {
        var bound = Config.Bound;
        var pad = Keys.PadKey(scan, ext);
        bool padActive = Config.PadOn switch { "always" => true, "never" => false, "on" => NumLock, _ => !NumLock };
        var mods = (ctrl ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (shift ? "Maj+" : "");
        if (mods != "" && bound.Contains(mods + code)) return mods + code;
        // En jeu, Maj ou Ctrl sont souvent tenues (courir, s'accroupir) : le pavé et F1-F24 répondent quand même.
        if (pad != null) return padActive && bound.Contains(pad) ? pad : null;
        bool lenient = code.Length >= 2 && code[0] == 'F' && char.IsDigit(code[1]);
        return (mods == "" || lenient) && bound.Contains(code) ? code : null;
    }

    /// <summary>Rien en cours : le hook peut être réinstallé sans rien perdre.</summary>
    public bool Idle => down.Count == 0 && eaten.Count == 0 && !pressed && !holdDown && !volDown;

    public List<(int Vk, bool Up)> TakeExpired(double now) => gate.TakeExpired(now);
}

/// <summary>Codes physiques, mêmes noms que KeyboardEvent.code dans l'interface.</summary>
public static class Keys
{
    static readonly Dictionary<int, string> Codes = Build();

    static Dictionary<int, string> Build()
    {
        var d = new Dictionary<int, string>
        {
            [0x01] = "Escape", [0x0C] = "Minus", [0x0D] = "Equal", [0x0E] = "Backspace", [0x0F] = "Tab", [0x1A] = "BracketLeft", [0x1B] = "BracketRight",
            [0x1C] = "Enter", [0x1D] = "ControlLeft", [0x27] = "Semicolon", [0x28] = "Quote", [0x29] = "Backquote", [0x2A] = "ShiftLeft", [0x2B] = "Backslash",
            [0x33] = "Comma", [0x34] = "Period", [0x35] = "Slash", [0x36] = "ShiftRight", [0x37] = "NumpadMultiply", [0x38] = "AltLeft", [0x39] = "Space",
            [0x3A] = "CapsLock", [0x45] = "Pause", [0x46] = "ScrollLock", [0x47] = "Numpad7", [0x48] = "Numpad8", [0x49] = "Numpad9", [0x4A] = "NumpadSubtract",
            [0x4B] = "Numpad4", [0x4C] = "Numpad5", [0x4D] = "Numpad6", [0x4E] = "NumpadAdd", [0x4F] = "Numpad1", [0x50] = "Numpad2", [0x51] = "Numpad3",
            [0x52] = "Numpad0", [0x53] = "NumpadDecimal", [0x56] = "IntlBackslash", [0x57] = "F11", [0x58] = "F12", [0x76] = "F24",
            [0x11C] = "NumpadEnter", [0x11D] = "ControlRight", [0x135] = "NumpadDivide", [0x136] = "ShiftRight", [0x137] = "PrintScreen", [0x138] = "AltRight", [0x145] = "NumLock",
            [0x147] = "Home", [0x148] = "ArrowUp", [0x149] = "PageUp", [0x14B] = "ArrowLeft", [0x14D] = "ArrowRight", [0x14F] = "End", [0x150] = "ArrowDown",
            [0x151] = "PageDown", [0x152] = "Insert", [0x153] = "Delete", [0x15B] = "MetaLeft", [0x15C] = "MetaRight", [0x15D] = "ContextMenu",
        };
        for (int k = 0; k < 10; k++) { d[0x02 + k] = "Digit" + (k + 1) % 10; d[0x3B + k] = "F" + (k + 1); }
        for (int k = 0; k < 11; k++) d[0x64 + k] = "F" + (13 + k);
        void Row(int start, string letters) { for (int k = 0; k < letters.Length; k++) d[start + k] = "Key" + letters[k]; }
        Row(0x10, "QWERTYUIOP"); Row(0x1E, "ASDFGHJKL"); Row(0x2C, "ZXCVBNM");
        return d;
    }

    public static string CodeOf(int scan, bool ext) => Codes.GetValueOrDefault(scan | (ext ? 0x100 : 0), "");

    /// <summary>« Shift » accepte les deux côtés.</summary>
    public static bool Same(string code, string wanted) => code != "" && (code == wanted || wanted == "Shift" && code.StartsWith("Shift"));

    /// <summary>Nom court des touches du pavé. Le code physique ne change pas avec Verr Num.</summary>
    public static string? PadKey(int scan, bool ext) => CodeOf(scan, ext) switch
    {
        "NumpadDecimal" => ".", "NumpadAdd" => "+", "NumpadEnter" => "e", "NumpadDivide" => "/", "NumpadMultiply" => "*", "NumpadSubtract" => "-",
        var c when c.StartsWith("Numpad") && c.Length == 7 => c[6..],
        _ => null,
    };
}
