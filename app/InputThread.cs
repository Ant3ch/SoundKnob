using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SoundKnob;

/// <summary>
/// Écoute le knob (Raw Input) et les touches (hook) sur un fil à part : Windows retire un hook trop lent,
/// il ne doit donc jamais attendre l'affichage.
/// </summary>
sealed class InputThread : IDisposable
{
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Dictionary<IntPtr, bool> isKnob = new();
    readonly Native.HookProc proc;
    readonly Thread thread;
    readonly string device;
    IntPtr hook;
    Sink? sink;
    public InputLogic Logic { get; }
    public string? Error { get; private set; }

    public InputThread(Action<InputEvent> emit, string device = "VID_0DB0&PID_6643")
    {
        this.device = device;
        Logic = new InputLogic(emit);
        proc = OnHook;
        thread = new Thread(Run) { IsBackground = true, Name = "Entrées", Priority = ThreadPriority.AboveNormal };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    void Run()
    {
        sink = new Sink(this);
        // Consumer control seulement : inscrire aussi le clavier rendrait le hook muet quand notre fenêtre a le focus.
        var d = new Native.RAWINPUTDEVICE[] { new() { Page = 0x0C, Usage = 1, Flags = 0x100 | 0x2000, Target = sink.Handle } };
        if (!Native.RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf<Native.RAWINPUTDEVICE>())) Error = "Écoute du knob impossible";
        Logic.NumLock = (Native.GetKeyState(0x90) & 1) != 0;
        hook = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero) Error = "Écoute du clavier impossible";
        using var timer = new System.Windows.Forms.Timer { Interval = 15 };
        timer.Tick += (_, _) => { Logic.Tick(clock.Elapsed.TotalMilliseconds); foreach (var (vk, up) in Logic.TakeExpired(clock.Elapsed.TotalMilliseconds)) Native.Press(vk, up); };
        timer.Start();
        // Windows peut retirer un hook sans prévenir, et le dernier installé passe en premier :
        // on le repose souvent, pour rester devant Soundpad et revenir après une veille.
        using var again = new System.Windows.Forms.Timer { Interval = 10_000 };
        again.Tick += (_, _) => Rehook();
        again.Start();
        Application.Run();
        if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
        sink.DestroyHandle();
    }

    void Rehook()
    {
        if (!Logic.Idle) return;
        var fresh = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0);
        if (fresh == IntPtr.Zero) { Journal.Add("hook : réinstallation refusée"); return; }
        if (hook != IntPtr.Zero && !Native.UnhookWindowsHookEx(hook)) Journal.Add("hook : Windows l'avait retiré, il est de retour");
        hook = fresh;
        Logic.NumLock = (Native.GetKeyState(0x90) & 1) != 0;
    }

    /// <summary>Chaque signal du knob, même pour le volume (vérification du clavier).</summary>
    public event Action<int>? Report;

    IntPtr OnHook(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0 && Marshal.ReadIntPtr(l, 16) != Native.Tag)
        {
            int vk = Marshal.ReadInt32(l), scan = Marshal.ReadInt32(l, 4), f = Marshal.ReadInt32(l, 8);
            if (Logic.OnKey(vk, scan, (f & 1) != 0, (f & 0x80) == 0, (f & 0x10) != 0, clock.Elapsed.TotalMilliseconds)) return 1;
        }
        return Native.CallNextHookEx(hook, code, w, l);
    }

    void OnRaw(IntPtr handle)
    {
        uint header = (uint)(8 + 2 * IntPtr.Size), size = 0;
        Native.GetRawInputData(handle, 0x10000003, IntPtr.Zero, ref size, header);
        if (size == 0) return;
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (Native.GetRawInputData(handle, 0x10000003, buf, ref size, header) != size || Marshal.ReadInt32(buf) != 2) return;
            if (!IsKnob(Marshal.ReadIntPtr(buf, 8))) return;
            int one = Marshal.ReadInt32(buf, (int)header), n = Marshal.ReadInt32(buf, (int)header + 4);
            if (one < 3) return;
            for (int k = 0; k < n; k++)
            {
                int at = (int)header + 8 + k * one;
                if (Marshal.ReadByte(buf, at) == 3) 
                {
                    int usage = (ushort)Marshal.ReadInt16(buf, at + 1);
                    Logic.OnReport(usage, clock.Elapsed.TotalMilliseconds);
                    Report?.Invoke(usage);
                }
            }
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    void OnDevice(bool arrived, IntPtr h)
    {
        if (arrived) isKnob.Remove(h);
        bool ours = IsKnob(h);
        if (!arrived) { isKnob.Remove(h); if (ours) Logic.ForceRelease(); }
        if (ours) Journal.Add("clavier au knob " + (arrived ? "branché" : "débranché"));
    }

    bool IsKnob(IntPtr h)
    {
        if (h == IntPtr.Zero) return false;
        return isKnob.TryGetValue(h, out var known) ? known : isKnob[h] = Matches(h);
    }

    /// <summary>Le clavier au knob est-il branché ?</summary>
    public bool Present
    {
        get
        {
            uint count = 0, item = (uint)Marshal.SizeOf<Native.RAWINPUTDEVICELIST>();
            Native.GetRawInputDeviceList(null, ref count, item);
            var all = new Native.RAWINPUTDEVICELIST[count];
            Native.GetRawInputDeviceList(all, ref count, item);
            return all.Any(d => Matches(d.Device));
        }
    }

    bool Matches(IntPtr h)
    {
        uint size = 0;
        Native.GetRawInputDeviceInfo(h, 0x20000007, null, ref size);
        var chars = new char[size + 1];
        Native.GetRawInputDeviceInfo(h, 0x20000007, chars, ref size);
        return new string(chars).Contains(device, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose() { if (sink != null) sink.Quit(); thread.Join(1000); }

    sealed class Sink : NativeWindow
    {
        readonly InputThread owner;
        public Sink(InputThread owner) { this.owner = owner; CreateHandle(new CreateParams { Caption = "SoundKnob entrées", Parent = new IntPtr(-3) }); }
        [DllImport("user32")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        public void Quit() => PostMessage(Handle, 0x8001, 0, 0);
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_INPUT) owner.OnRaw(m.LParam);
            if (m.Msg == 0x8001) Application.ExitThread();
            if (m.Msg == 0x00FE) owner.OnDevice(m.WParam == 1, m.LParam);
            base.WndProc(ref m);
        }
    }
}
