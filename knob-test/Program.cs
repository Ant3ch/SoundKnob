using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

// Testeur : montre ce que le knob envoie, par quel clavier, et dans quel ordre
// (Raw Input = identifie le clavier ; hook = peut bloquer la touche).
// Seules les touches de volume/média et le clavier MSI sont journalisés.
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        int i = Array.IndexOf(args, "--replay");
        if (i >= 0) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "replay.txt"), Replay.Run(args[i + 1])); return; }
        ApplicationConfiguration.Initialize();
        Application.Run(new TestForm(args.Contains("--selftest")));
    }
}

sealed class TestForm : Form
{
    const string Msi = "VID_0DB0&PID_6643";
    static readonly string[] Steps =
    {
        "1. Tourne le knob de 3 crans à DROITE",
        "2. Tourne le knob de 3 crans à GAUCHE",
        "3. Appuie 2 fois sur le knob",
        "4. Garde le knob ENFONCÉ, tourne-le de 2 crans, puis relâche",
        "5. Knob bloqué : tourne-le et appuie dessus, le volume ne doit PAS bouger",
        "6. Knob toujours bloqué : touches de volume du PC, le volume DOIT bouger",
        "Terminé ! Ferme la fenêtre et préviens Claude.",
    };

    readonly ListBox list = new() { Dock = DockStyle.Fill, Font = new Font("Consolas", 10), IntegralHeight = false };
    readonly Label step = new() { Dock = DockStyle.Top, Height = 64, Font = new Font("Segoe UI", 14, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 10, 0) };
    readonly CheckBox block = new() { Text = "Bloquer uniquement le knob MSI (automatique aux étapes 5 et 6)", AutoSize = true, TabStop = false };
    readonly Button next = new() { Text = "Étape suivante", AutoSize = true, TabStop = false };
    readonly Button restart = new() { Text = "Recommencer", AutoSize = true, TabStop = false };
    static readonly IntPtr Tag = 0x4B4E4F42; // « KNOB »
    readonly System.Windows.Forms.Timer release = new() { Interval = 15 };
    readonly KnobGate gate = new();
    readonly Dictionary<IntPtr, string> names = new();
    readonly StreamWriter log;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly HookProc proc;
    readonly bool selfTest;
    readonly bool canFocus = Environment.GetCommandLineArgs().Contains("--focus");
    readonly bool rawKeyboard = !Environment.GetCommandLineArgs().Contains("--no-raw-kbd");
    IntPtr hook;
    int index;

    public TestForm(bool selfTest)
    {
        this.selfTest = selfTest;
        proc = OnHook;
        Text = "Test du knob MSI";
        ClientSize = new Size(1050, 600);
        StartPosition = FormStartPosition.CenterScreen;
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8) };
        bar.Controls.AddRange(new Control[] { next, restart, block });
        Controls.AddRange(new Control[] { list, step, bar });

        var path = Path.Combine(AppContext.BaseDirectory, selfTest ? "selftest.log" : "knob.log");
        log = new StreamWriter(path, false, Encoding.UTF8) { AutoFlush = true };
        next.Click += (_, _) => { if (index < Steps.Length - 1) { index++; ShowStep(); } };
        restart.Click += (_, _) => { list.Items.Clear(); index = 0; gate.Reset(); Add("##### RECOMMENCÉ"); ShowStep(); };
        release.Tick += (_, _) => Release();
        block.CheckedChanged += (_, _) => { gate.Reset(); release.Enabled = block.Checked; Add($"BLOCAGE {(block.Checked ? "ON" : "OFF")}"); };
        ShowStep();
    }

    // Sans focus, comme le futur bandeau : la fenêtre ne doit jamais voler le clavier au jeu.
    protected override bool ShowWithoutActivation => !canFocus;
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; if (!canFocus) p.ExStyle |= 0x08000008; return p; } // NOACTIVATE | TOPMOST
    }

    void ShowStep() { step.Text = Steps[index]; next.Enabled = index < Steps.Length - 1; Add("=== " + Steps[index]); block.Checked = index is 4 or 5; }

    void Add(string text)
    {
        var line = $"{clock.Elapsed.TotalMilliseconds,10:F2} ms  {text}";
        log.WriteLine(line);
        list.Items.Add(line);
        list.TopIndex = list.Items.Count - 1;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        const uint sink = 0x100; // RIDEV_INPUTSINK : reçoit aussi hors focus
        var devices = new RAWINPUTDEVICE[]
        {
            new() { Page = 0x0C, Usage = 0x01, Flags = sink, Target = Handle },
            new() { Page = 0x01, Usage = 0x06, Flags = sink, Target = Handle },
            new() { Page = 0xFFFF, Usage = 0x01, Flags = sink, Target = Handle },
        };
        if (!rawKeyboard) devices = devices.Where(d => d.Page != 0x01).ToArray();
        bool raw = RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
        Add(raw ? "Raw Input : OK" : $"Raw Input : ERREUR {Marshal.GetLastWin32Error()}");
        hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
        Add(hook != IntPtr.Zero ? "Hook clavier : OK" : $"Hook clavier : ERREUR {Marshal.GetLastWin32Error()}");
        Add($"Interfaces du clavier MSI trouvées : {CountMsi()}");
        if (selfTest)
        {
            // F24 est inoffensive : vérifie hook + Raw Input sans toucher au volume.
            block.Checked = true;
            Add($"Fenêtre au premier plan : {GetForegroundWindow() == Handle}");
            keybd_event(0x87, 0, 0, UIntPtr.Zero);
            keybd_event(0x87, 0, 2, UIntPtr.Zero);
            var t = new System.Windows.Forms.Timer { Interval = 1500 };
            t.Tick += (_, _) => { using var b = new Bitmap(Width, Height); DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(Path.Combine(AppContext.BaseDirectory, "selftest.png")); Close(); };
            t.Start();
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
        log.Dispose();
        base.OnFormClosed(e);
    }

    void Release()
    {
        foreach (var (vk, up) in gate.TakeExpired(clock.Elapsed.TotalMilliseconds))
        {
            keybd_event((byte)vk, 0, 0, (UIntPtr)(nuint)(nint)Tag);
            if (up) keybd_event((byte)vk, 0, 2, (UIntPtr)(nuint)(nint)Tag);
        }
    }

    static bool IsMedia(int vk) => vk is >= 0xAD and <= 0xB7;

    IntPtr OnHook(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            int vk = Marshal.ReadInt32(l), flags = Marshal.ReadInt32(l, 8);
            if (IsMedia(vk) || (selfTest && vk == 0x87))
            {
                bool own = Marshal.ReadIntPtr(l, 16) == Tag; // réémis par nous
                bool stop = block.Checked && !own && (vk is >= 0xAD and <= 0xAF || vk == 0x87)
                    && gate.ShouldBlock(vk, (flags & 0x80) == 0, (flags & 0x10) != 0, clock.Elapsed.TotalMilliseconds);
                Add($"HOOK  {(Keys)vk,-14} {((flags & 0x80) != 0 ? "relâchée" : "appuyée")} injectée={(flags & 0x10) != 0}{(stop ? "  -> BLOQUÉE" : own ? "  -> RÉÉMISE" : "")}");
                if (stop) return 1;
            }
        }
        return CallNextHookEx(hook, code, w, l);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x00FF) OnRaw(m.LParam);
        base.WndProc(ref m);
    }

    void OnRaw(IntPtr handle)
    {
        uint header = (uint)(8 + 2 * IntPtr.Size), size = 0;
        GetRawInputData(handle, 0x10000003, IntPtr.Zero, ref size, header);
        if (size == 0) return;
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(handle, 0x10000003, buf, ref size, header) != size) return;
            int type = Marshal.ReadInt32(buf);
            string name = NameOf(Marshal.ReadIntPtr(buf, 8));
            bool msi = name.Contains(Msi, StringComparison.OrdinalIgnoreCase);
            string who = msi ? "MSI" : "autre";
            int d = (int)header;
            if (type == 1)
            {
                int flags = (ushort)Marshal.ReadInt16(buf, d + 2), vk = (ushort)Marshal.ReadInt16(buf, d + 6);
                if (IsMedia(vk) || (selfTest && vk == 0x87))
                    Add($"RAW   {(Keys)vk,-14} {((flags & 1) != 0 ? "relâchée" : "appuyée")} [{who}] {Short(name)}");
            }
            else if (type == 2)
            {
                int len = Marshal.ReadInt32(buf, d) * Marshal.ReadInt32(buf, d + 4);
                if (len <= 0 || d + 8 + len > size) return;
                var data = new byte[len];
                Marshal.Copy(buf + d + 8, data, 0, len);
                if (msi && block.Checked && data is [0x03, _, 0x00]) gate.OnMsiReport(data[1], clock.Elapsed.TotalMilliseconds);
                Add($"RAW   rapport {BitConverter.ToString(data)} [{who}] {Short(name)}");
            }
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    static string Short(string n) { var p = n.Split('#'); return p.Length > 1 ? p[1] : n; }

    string NameOf(IntPtr device)
    {
        if (device == IntPtr.Zero) return "(simulée)";
        if (names.TryGetValue(device, out var known)) return known;
        uint size = 0;
        GetRawInputDeviceInfo(device, 0x20000007, null, ref size);
        var chars = new char[size + 1];
        GetRawInputDeviceInfo(device, 0x20000007, chars, ref size);
        return names[device] = new string(chars).TrimEnd('\0');
    }

    int CountMsi()
    {
        uint count = 0, item = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
        GetRawInputDeviceList(null, ref count, item);
        var all = new RAWINPUTDEVICELIST[count];
        GetRawInputDeviceList(all, ref count, item);
        return all.Count(d => NameOf(d.Device).Contains(Msi, StringComparison.OrdinalIgnoreCase));
    }

    delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICELIST { public IntPtr Device; public uint Type; }
    [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint header);
    [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "GetRawInputDeviceInfoW")] static extern uint GetRawInputDeviceInfo(IntPtr h, uint cmd, [Out] char[]? data, ref uint size);
    [DllImport("user32")] static extern uint GetRawInputDeviceList([Out] RAWINPUTDEVICELIST[]? list, ref uint count, uint size);
    [DllImport("user32", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? n);
}
