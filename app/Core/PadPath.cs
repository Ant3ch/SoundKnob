namespace SoundKnob;

/// <summary>Où se trouve Soundpad.exe. Rangé avec SoundKnob (même dossier ou dossier voisin), son chemin est noté par rapport à lui : l'ensemble peut changer de lecteur ou de PC.</summary>
public static class PadPath
{
    public static string Keep(string path, string home)
    {
        home = Path.TrimEndingDirectorySeparator(Path.GetFullPath(home));
        var near = Path.GetRelativePath(Path.GetDirectoryName(home) ?? home, path);
        bool outside = Path.IsPathRooted(near) || near == ".." || near.StartsWith(".." + Path.DirectorySeparatorChar);
        return outside ? path : Path.GetRelativePath(home, path);
    }

    /// <summary>Chemin complet, vide si rien n'est choisi.</summary>
    public static string Full(string kept, string home) => kept == "" ? "" : Path.GetFullPath(kept, Path.GetFullPath(home));
}
