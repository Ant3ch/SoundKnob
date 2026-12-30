using System.Collections.Concurrent;
using System.Diagnostics;
using Concentus;
using Concentus.Oggfile;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace SoundKnob;

/// <summary>
/// Joue les sons sans Soundpad : dans le casque et, si une sortie est choisie, dans un câble audio virtuel pour les amis.
/// Un seul son à la fois, comme Soundpad. Windows met parfois une demi-seconde à ouvrir une sortie : elle reste donc
/// prête un moment après un son, puis se ferme pour ne rien consommer.
/// </summary>
sealed class Player : IDisposable
{
    const int KeepSeconds = 90;
    static readonly WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
    static readonly ConcurrentDictionary<string, string> ids = new(); // nom -> identifiant : lire les noms est lent

    static long listed = -60000;                     // dernière lecture des noms

    readonly BlockingCollection<Action> jobs = new();
    readonly Dictionary<string, Line> lines = new();
    readonly Stopwatch idle = Stopwatch.StartNew();
    float level = .64f;
    volatile string? current;
    /// <summary>Le fichier en train de jouer.</summary>
    public string? Current => current;
    public event Action<string>? Failed;
    public event Action<string>? Ended;              // pour les essais

    public Player() => new Thread(Run) { IsBackground = true, Name = "Lecteur" }.Start();

    void Run()
    {
        while (!jobs.IsCompleted)
        {
            try
            {
                if (jobs.TryTake(out var job, lines.Count > 0 ? 5000 : -1)) job();
                if (lines.Values.Any(l => l.Busy)) idle.Restart();
                else if (idle.Elapsed.TotalSeconds > KeepSeconds) Close();
            }
            catch (Exception e) { Journal.Add("lecteur : " + e.Message); Close(); Failed?.Invoke("Ce son ne peut pas être lu."); }
        }
        Close();
    }

    /// <summary>0 à 100, dans le casque seulement.</summary>
    public int Volume { set { var v = Math.Clamp(value, 0, 100) / 100f; Do(() => { level = v * v; foreach (var l in lines.Values.Where(l => !l.Cable)) l.Volume = level; }); } }

    /// <summary>Ouvre les sorties d'avance, pour que le prochain son parte sans attendre.</summary>
    public void Warm(bool toHeadset, string cable) => Do(() => { idle.Restart(); Lines(toHeadset, cable, null); });

    public void Play(string path, string label, bool toHeadset, string cable) { current = path; Do(() => Start(path, label, toHeadset, cable)); } // noté tout de suite : ouvrir la sortie peut prendre du temps

    void Start(string path, string label, bool toHeadset, string cable)
    {
        idle.Restart();
        foreach (var l in lines.Values) l.Set(null);
        if (!File.Exists(path)) { current = null; Failed?.Invoke($"Fichier introuvable : {label}"); return; }
        Lines(toHeadset, cable, l => l.Set(new Track(path)));
        if (!lines.Values.Any(l => l.Busy)) current = null;
    }

    public void Stop() { current = null; Do(() => { foreach (var l in lines.Values) l.Set(null); }); }

    /// <summary>Le casque d'abord : chercher le câble ne doit jamais le retarder.</summary>
    void Lines(bool toHeadset, string cable, Action<Line>? play)
    {
        var to = new List<Line>();
        void Use(MMDevice d, bool isCable) { var l = Open(d, isCable); to.Add(l); play?.Invoke(l); }
        using var all = new MMDeviceEnumerator();
        string first = "";
        if (toHeadset)
        {
            if (!all.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) { if (play != null) Failed?.Invoke("Windows n’a aucune sortie audio."); }
            else { var d = all.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); first = d.ID; Use(d, false); }
        }
        if (cable != "")
        {
            var d = Find(all, cable);
            if (d == null && Environment.TickCount64 - listed > 60000) { Outputs(); d = Find(all, cable); }
            if (d == null) { if (play != null) Failed?.Invoke($"Sortie introuvable : {cable}"); }
            else if (d.ID != first) Use(d, true);
        }
        // sortie par défaut changée ou câble retiré : l'ancienne est fermée
        foreach (var (id, l) in lines.Where(x => !to.Contains(x.Value) && !x.Value.Busy).ToList()) { lines.Remove(id); l.Dispose(); }
    }

    static MMDevice? Find(MMDeviceEnumerator all, string name)
    {
        if (!ids.TryGetValue(name, out var id)) return null;
        try { var d = all.GetDevice(id); if (d.State == DeviceState.Active) return d; }
        catch (System.Runtime.InteropServices.COMException) { }
        ids.TryRemove(name, out _);
        return null;
    }

    Line Open(MMDevice device, bool cable)
    {
        if (lines.TryGetValue(device.ID, out var l) && l.Cable == cable) return l;
        l?.Dispose();
        var id = device.ID;
        var line = lines[id] = new Line(device, cable) { Volume = cable ? 1 : level };
        line.Finished += t => Do(() => { if (!lines.Values.Any(x => x.Busy) && jobs.Count == 0) current = null; Ended?.Invoke($"{(cable ? "amis" : "casque")} {t:0.0} s"); });
        line.Lost += e => Do(() => // casque débranché
        {
            if (!lines.TryGetValue(id, out var x) || x != line) return;
            lines.Remove(id);
            line.Dispose();
            if (e != null) Journal.Add("sortie perdue : " + e.Message);
        });
        return line;
    }

    void Close() { current = null; foreach (var l in lines.Values.ToList()) l.Dispose(); lines.Clear(); }
    void Do(Action job) { try { jobs.Add(job); } catch (InvalidOperationException) { } }

    /// <summary>Sorties du PC, par nom. Lent sur certains PC : à appeler hors de l'interface.</summary>
    public static List<string> Outputs()
    {
        using var all = new MMDeviceEnumerator();
        ids.Clear();
        foreach (var d in all.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)) ids[d.FriendlyName] = d.ID;
        listed = Environment.TickCount64;
        return ids.Keys.Order().ToList();
    }

    public void Dispose() => jobs.CompleteAdding();

    /// <summary>Une sortie ouverte : le son en cours, sinon du silence.</summary>
    sealed class Line : ISampleProvider, IDisposable
    {
        readonly WasapiOut output;
        readonly object gate = new();
        Track? track;
        long played;
        public readonly bool Cable;
        public volatile float Volume = 1;
        public event Action<double>? Finished;
        public event Action<Exception?>? Lost;
        public WaveFormat WaveFormat => Format;
        public bool Busy => track != null;

        public Line(MMDevice device, bool cable)
        {
            Cable = cable;
            output = new WasapiOut(device, AudioClientShareMode.Shared, true, 50);
            output.PlaybackStopped += (_, e) => Lost?.Invoke(e.Exception);
            output.Init(this);
            output.Play();
        }

        public void Set(Track? next) { lock (gate) { track?.Dispose(); track = next; played = 0; } }

        public int Read(float[] buffer, int offset, int count)
        {
            Array.Clear(buffer, offset, count);
            lock (gate)
            {
                if (track == null) return count;
                int n = 0;
                try { n = track.Samples.Read(buffer, offset, count); }
                catch (Exception e) { Journal.Add("lecture : " + e.Message); }
                played += n;
                var v = Volume;
                for (int k = 0; k < n; k++) buffer[offset + k] *= v;
                if (n == 0) { Finished?.Invoke(played / 96000.0); track.Dispose(); track = null; }
            }
            return count;
        }

        public void Dispose() { Lost = null; Set(null); output.Dispose(); }
    }

    /// <summary>Un fichier ouvert, ramené au format commun. Windows ne lit pas partout ogg et opus : ils sont décodés ici.</summary>
    sealed class Track : IDisposable
    {
        readonly IDisposable file;
        public readonly ISampleProvider Samples;

        public Track(string path)
        {
            ISampleProvider s;
            if (Path.GetExtension(path).ToLowerInvariant() is ".ogg" or ".opus")
            {
                var stream = File.OpenRead(path);
                try
                {
                    var head = new byte[64];
                    int n = stream.Read(head);
                    stream.Position = 0;
                    s = head.AsSpan(0, n).IndexOf("OpusHead"u8) >= 0 ? new Opus(stream) : new Vorbis(stream);
                    file = stream;
                }
                catch { stream.Dispose(); throw; }
            }
            else
            {
                var reader = new MediaFoundationReader(path);
                file = reader;
                s = reader.ToSampleProvider();
            }
            if (s.WaveFormat.Channels == 1) s = new MonoToStereoSampleProvider(s);
            else if (s.WaveFormat.Channels > 2) s = new MultiplexingSampleProvider(new[] { s }, 2);
            if (s.WaveFormat.SampleRate != Format.SampleRate) s = new WdlResamplingSampleProvider(s, Format.SampleRate);
            Samples = s;
        }
        public void Dispose() => file.Dispose();
    }

    sealed class Vorbis(Stream stream) : ISampleProvider
    {
        readonly NVorbis.VorbisReader reader = new(stream, false);
        public WaveFormat WaveFormat => field ??= WaveFormat.CreateIeeeFloatWaveFormat(reader.SampleRate, reader.Channels);
        public int Read(float[] buffer, int offset, int count) => reader.ReadSamples(buffer, offset, count - count % reader.Channels);
    }

    sealed class Opus(Stream stream) : ISampleProvider
    {
        readonly OpusOggReadStream reader = new(OpusCodecFactory.CreateDecoder(48000, 2), stream);
        short[] packet = Array.Empty<short>();
        int at;
        public WaveFormat WaveFormat => Format;
        public int Read(float[] buffer, int offset, int count)
        {
            int n = 0;
            while (n < count)
            {
                if (at == packet.Length)
                {
                    if (!reader.HasNextPacket) break;
                    packet = reader.DecodeNextPacket() ?? Array.Empty<short>();
                    at = 0;
                    continue;
                }
                buffer[offset + n++] = packet[at++] / 32768f;
            }
            return n;
        }
    }
}
