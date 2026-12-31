using System.Text.Json;
using System.Text.Json.Serialization;

namespace SoundKnob;

/// <summary>Réglages, avec les mêmes noms courts que dans ui/index.html.</summary>
public sealed class Settings
{
    // apparence et affichage (utilisés par l'interface)
    public string style { get; set; } = "vitre";
    public string layout { get; set; } = "band";
    public string pos { get; set; } = "4";
    public string padPos { get; set; } = "4";
    public string padMode { get; set; } = "hold";   // hold | flash | always | never
    public double padTime { get; set; } = 1500;
    public string accent { get; set; } = "#dc2638";
    public double size { get; set; } = 110;
    public double padSize { get; set; } = 120;
    public double op { get; set; } = 86;
    public double r { get; set; } = 50;
    public double t { get; set; } = 140;
    public string ease { get; set; } = "glisse";
    public bool hide { get; set; } = true;
    public string visual { get; set; } = "image";
    public bool nm { get; set; } = true;
    public bool ct { get; set; } = true;
    public double dim { get; set; } = 0;
    public bool quiet { get; set; }                  // mode discret
    public string qpos { get; set; } = "1";
    public double qsize { get; set; } = 100;
    public string where { get; set; } = "jeu";      // jeu | second | deux

    // course du knob
    public int crans { get; set; } = 3;
    public double gap { get; set; } = 120;
    public bool burst { get; set; }
    public double forget { get; set; } = 800;
    public bool lean { get; set; } = true;
    public double perTurn { get; set; } = 24;
    public bool loop { get; set; } = true;
    public bool inv { get; set; }
    public double dwell { get; set; } = 700;

    // volume ou profils
    public string mode { get; set; } = "press";     // press | hold | click | always
    public string hold { get; set; } = "Ctrl droit"; // libellé affiché
    public string holdC { get; set; } = "ControlRight";
    public bool rel { get; set; } = true;            // valider au relâchement
    public string click { get; set; } = "valide";   // valide | annule | muet

    // tenir cette touche et tourner : volume des sons (vide : pas de touche)
    public string vol { get; set; } = "";            // libellé affiché
    public string volC { get; set; } = "";

    public string tap { get; set; } = "rien";        // appui court : rien | muet | stop

    public string dbl { get; set; } = "pin";         // double appui : pin (affiche la soundboard) | rien

    // touches et sons
    public Dictionary<string, string> fn { get; set; } = new() { ["0"] = "mute", ["."] = "dice", ["+"] = "again" };
    public List<ExtraKey> extra { get; set; } = new();
    public string padOn { get; set; } = "off";      // Verr Num : off | on | always | never
    public string @out { get; set; } = "both";      // both | speakers | mic
    /// <summary>Touches cachées au jeu, une par une. Le pavé l'est au départ : Verr Num éteint, il enverrait des flèches.</summary>
    public Dictionary<string, bool> block { get; set; } = "0123456789.+-*/e".ToDictionary(c => c.ToString(), _ => true);

    public bool re { get; set; }                     // réappuyer sur la touche d'un son l'arrête
    public bool say { get; set; }                    // montrer le nom du son joué

    public bool back { get; set; } = true;           // en quittant un jeu, revenir à la soundboard d'avant

    // sans Soundpad
    public string src { get; set; } = "pad";         // pad : synchronisé avec Soundpad | solo : SoundKnob seul
    public string cable { get; set; } = "";          // sortie qui va vers les amis quand SoundKnob joue lui-même
    public int myVol { get; set; } = 80;             // volume du casque quand SoundKnob joue lui-même

    // apparence sur mesure
    public string bgi { get; set; } = "";            // image de fond du sélecteur
    public double veil { get; set; } = 45;           // assombrit cette image
    public double ring { get; set; } = 2;            // contour coloré
    public string font { get; set; } = "";
    public string css { get; set; } = "";

    // synchro Soundpad
    public string padExe { get; set; } = "";         // Soundpad.exe, chemin complet ou par rapport à SoundKnob
    public bool autoKnob { get; set; }               // mettre les nouvelles catégories sur le knob
    public bool fill { get; set; } = true;           // remplir les touches vides
    public bool keys { get; set; } = true;           // reprendre les touches du pavé déjà réglées dans Soundpad
    public bool follow { get; set; } = true;         // sélectionner la catégorie dans Soundpad

    [JsonExtensionData] public Dictionary<string, JsonElement>? Other { get; set; }
}

public sealed class ExtraKey { public string id { get; set; } = ""; public string l { get; set; } = ""; }

public sealed class Profile
{
    public int id { get; set; }
    public string n { get; set; } = "";
    public string i { get; set; } = "star";
    public string c { get; set; } = "#f2c21a";
    public string cat { get; set; } = "";
    public string[] s { get; set; } = Empty9();
    public Dictionary<string, string> m { get; set; } = new();
    public double x { get; set; } = 50;
    public double y { get; set; } = 50;
    public double z { get; set; } = 100;
    [JsonPropertyName("as")] public double Aspect { get; set; } = 1.5;
    public string img { get; set; } = "";
    public bool off { get; set; }                    // retiré du knob par l'utilisateur
    public bool top { get; set; }                    // « Les plus joués », refaite à chaque lancement
    public List<string> g { get; set; } = new();     // jeux qui la mettent en place, par nom de programme
    // entretenu par la synchro
    public List<string>? own { get; set; }           // soundboard personnalisée : ses fichiers, dans l'ordre
    public List<string> add { get; set; } = new();   // fichiers ajoutés ici, pas encore vus dans Soundpad
    public bool cc { get; set; }                     // couleur choisie par l'utilisateur
    public string up { get; set; } = "";             // catégorie parente dans Soundpad
    public bool miss { get; set; }                   // catégorie absente de Soundpad
    public List<string> all { get; set; } = new();
    public Dictionary<string, string> urls { get; set; } = new();
    public string sp { get; set; } = "";             // icône de la catégorie dans Soundpad
    public Dictionary<string, string> hk { get; set; } = new(); // son -> touche du pavé vue dans Soundpad
    public int t => all.Count;

    public static string[] Empty9() => Enumerable.Repeat("", 9).ToArray();

    public string? SoundOn(string key) =>
        key.Length == 1 && key[0] is >= '1' and <= '9' ? s[key[0] - '1'] : m.GetValueOrDefault(key);
}

public sealed class Config
{
    public const int Current = 3;
    public int Ver { get; set; }                     // 0 : fichier d'avant la 1.1
    public Settings S { get; set; } = new();
    public List<Profile> P { get; set; } = new();
    public Dictionary<string, int> Plays { get; set; } = new(); // fichier -> nombre de fois joué
    public List<string> Seen { get; set; } = new();
    public bool Done { get; set; }                   // accueil terminé
    public int NextId { get; set; }
    public int Act { get; set; } = -1;               // id du dernier profil actif
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    public static string Write(object o) => JsonSerializer.Serialize(o, Options);
    public static T? Read<T>(string s) => JsonSerializer.Deserialize<T>(s, Options);
}

public sealed class Store(string folder)
{
    string FilePath => Path.Combine(folder, "reglages.json");

    public Config Load()
    {
        foreach (var path in new[] { FilePath, FilePath + ".bak" })
        {
            try
            {
                if (!File.Exists(path)) continue;
                var c = Json.Read<Config>(File.ReadAllText(path));
                if (c == null) continue;
                foreach (var p in c.P) if (p.s.Length != 9) p.s = p.s.Concat(Profile.Empty9()).Take(9).ToArray();
                return Upgrade(c);
            }
            catch (Exception e) when (e is JsonException or IOException)
            {
                // Fichier abîmé : on le garde de côté et on essaie la sauvegarde.
                try { File.Copy(path, path + ".abime", true); } catch (IOException) { }
            }
        }
        return new Config { Ver = Config.Current };
    }

    /// <summary>Remplace les anciens réglages de départ par les nouveaux, sans toucher à ceux qui ont été changés.</summary>
    static Config Upgrade(Config c)
    {
        if (c.Ver < 2)
        {
            if (c.S.padMode == "flash") c.S.padMode = "hold";
            if (c.S.padTime == 3000) c.S.padTime = 1500;
            if (c.S.size == 130) c.S.size = 110;
            if (c.S.dim == 20) c.S.dim = 0;
        }
        if (c.Ver < 3 && c.S.fn.GetValueOrDefault("e") == "hide") c.S.fn.Remove("e"); // le pavé n'est plus dessiné
        c.Ver = Config.Current;
        return c;
    }

    public static void Export(string path, Config c) => File.WriteAllText(path, Json.Write(c));

    /// <summary>Lit un fichier exporté ; nul s'il n'est pas à nous ou s'il est abîmé.</summary>
    public static Config? Import(string path)
    {
        try
        {
            var text = File.ReadAllText(path);
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("S", out _) || !doc.RootElement.TryGetProperty("P", out _)) return null;
            var c = Json.Read<Config>(text);
            if (c?.S == null || c.P == null || c.Plays == null || c.P.Any(p => p?.s == null || p.m == null || p.add == null || p.urls == null || p.hk == null)) return null;
            foreach (var p in c.P) p.s = p.s.Concat(Profile.Empty9()).Take(9).ToArray();
            return Upgrade(c);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }

    public void Save(Config c)
    {
        Directory.CreateDirectory(folder);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, Json.Write(c));
        if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak");
        else File.Move(tmp, FilePath);
    }
}
