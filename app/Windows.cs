using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

namespace SoundKnob;

abstract class WebWindow : Form
{
    protected readonly WebView2 View = new() { Dock = DockStyle.Fill };
    readonly List<string> waiting = new();
    bool ready;
    public bool Ready => ready;
    public List<string> Dropped { get; private set; } = new(); // fichiers déposés avec le dernier message
    public event Action<string, JsonElement>? Received;

    protected async Task Open(Task<CoreWebView2Environment> environment, string mode)
    {
        await View.EnsureCoreWebView2Async(await environment);
        var core = View.CoreWebView2;
        core.SetVirtualHostNameToFolderMapping("soundknob.local", Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "ui")), CoreWebView2HostResourceAccessKind.DenyCors);
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        // L'interface est locale : aucune navigation ailleurs.
        core.NavigationStarting += (_, e) => e.Cancel = !e.Uri.StartsWith("https://soundknob.local/");
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.WebMessageReceived += (_, e) =>
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var kind = doc.RootElement.GetProperty("t").GetString()!;
            if (kind == "ready") { ready = true; Loaded(); foreach (var m in waiting) core.PostWebMessageAsJson(m); waiting.Clear(); }
            Dropped = kind == "drop" ? e.AdditionalObjects.OfType<CoreWebView2File>().Select(f => f.Path).ToList() : new();
            Received?.Invoke(kind, doc.RootElement);
        };
        core.Navigate("https://soundknob.local/" + mode + ".html");
    }

    protected virtual void Loaded() { }

    public void Send(object message)
    {
        var json = Json.Write(message);
        if (ready) View.CoreWebView2.PostWebMessageAsJson(json); else waiting.Add(json);
    }

    public Task Snapshot(Stream to) => View.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, to);
    public Task<string> Cdp(string method, string args) => View.CoreWebView2.CallDevToolsProtocolMethodAsync(method, args);
    public Task<string> Run(string script) => View.CoreWebView2.ExecuteScriptAsync(script);
}

/// <summary>Affichage en jeu : transparent, traversé par la souris, ne prend jamais le focus.</summary>
sealed class OverlayWindow : WebWindow
{
    bool shown;
    public bool Warm;                                // premier dessin terminé
    public Rectangle Area { get; private set; }

    public OverlayWindow(Task<CoreWebView2Environment> environment, Rectangle area)
    {
        Area = area;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        Bounds = area;
        View.DefaultBackgroundColor = Color.Transparent;
        Controls.Add(View);
        CreateControl();
        _ = Handle;
        var region = Native.CreateRectRgn(0, 0, -1, -1);
        var blur = new Native.BLURBEHIND { Flags = 3, Enable = 1, Region = region };
        Native.DwmEnableBlurBehindWindow(Handle, ref blur);
        Native.DeleteObject(region);
        Cloak(true);
        Show();
        _ = Open(environment, "overlay");
    }

    void Cloak(bool on) { int v = on ? 1 : 0; Native.DwmSetWindowAttribute(Handle, 13, ref v, 4); }
    public bool OnScreen => shown;

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80 | 0x8 | 0x20 | 0x80000; // NOACTIVATE, TOOLWINDOW, TOPMOST, TRANSPARENT, LAYERED
            return p;
        }
    }

    public void Place(Rectangle area)
    {
        if (area == Area) return;
        Area = area;
        Native.SetWindowPos(Handle, -1, area.X, area.Y, area.Width, area.Height, 0x10);
    }

    /// <summary>Visible seulement quand il y a quelque chose à montrer, pour ne rien coûter au jeu.</summary>
    public void Reveal(bool on)
    {
        // Masquée par le bureau (« cloak ») plutôt que fermée : la page reste prête et réapparaît aussitôt.
        if (on != shown) { shown = on; Cloak(!on); }
        if (on) Native.SetWindowPos(Handle, -1, Area.X, Area.Y, Area.Width, Area.Height, 0x10);
    }
}

sealed class SettingsWindow : WebWindow
{
    public bool Quiet;                               // contrôle visuel : sans prendre le focus
    protected override bool ShowWithoutActivation => Quiet;
    public SettingsWindow(Task<CoreWebView2Environment> environment, Icon icon)
    {
        Text = "SoundKnob";
        Icon = icon;
        bool dark = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
        BackColor = dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
        View.DefaultBackgroundColor = BackColor;
        var area = Screen.PrimaryScreen!.WorkingArea;
        ClientSize = new Size(Math.Min(LogicalToDeviceUnits(1080), area.Width - 40), Math.Min(LogicalToDeviceUnits(680), area.Height - 60));
        MinimumSize = new Size(LogicalToDeviceUnits(760), LogicalToDeviceUnits(520));
        StartPosition = FormStartPosition.CenterScreen;
        // Si la page prend le focus avant d'être chargée, WebView2 peut rester bloqué sur une page vide.
        View.Enabled = false;
        Controls.Add(View);
        int on = dark ? 1 : 0;
        Native.DwmSetWindowAttribute(Handle, 20, ref on, 4);
        _ = Open(environment, "index");
        late.Tick += (_, _) => { late.Stop(); if (!Ready) Stuck?.Invoke(); };
        late.Start();
    }

    readonly System.Windows.Forms.Timer late = new() { Interval = 6000 };
    /// <summary>La page n'est toujours pas là.</summary>
    public event Action? Stuck;

    protected override void Loaded()
    {
        late.Stop();
        View.Enabled = true;
        if (ActiveForm == this) View.Focus();
    }

    protected override void Dispose(bool disposing) { if (disposing) late.Dispose(); base.Dispose(disposing); }
}
