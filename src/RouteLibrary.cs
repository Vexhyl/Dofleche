using System.IO;

namespace Dofleche;

/// <summary>Une route du dossier choisi. Le métier est le nom de son sous-dossier.</summary>
public sealed record RouteFile(string Path, string Name, string Job)
{
    public const string NoJob = "Général";

    /// <summary>Texte affiché dans la liste et lu par les lecteurs d'écran.</summary>
    public override string ToString() => Name;
}

public static class RouteLibrary
{
    /// <summary>
    /// Enregistre une nouvelle route sans jamais remplacer un fichier. Renvoie son chemin.
    /// Lève ArgumentException, avec un message pour le joueur, si le nom ne convient pas.
    /// </summary>
    public static string SaveNew(string folder, string job, string name, string text)
    {
        name = name.Trim();
        if (name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        CheckName(name, "le nom de la route");
        job = job.Trim();
        if (job != RouteFile.NoJob)
        {
            CheckName(job, "la catégorie");
            folder = Path.Combine(folder, job);
        }
        var path = Path.Combine(folder, name + ".txt");
        if (File.Exists(path)) throw new ArgumentException($"« {name} » existe déjà dans cette catégorie : choisis un autre nom.");
        Directory.CreateDirectory(folder);
        using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew));
        writer.Write(text);
        return path;
    }

    private static void CheckName(string name, string what)
    {
        if (name.Length == 0) throw new ArgumentException($"Écris {what}.");
        // Windows réserve aussi quelques noms, comme CON ou NUL, et retire un point final.
        var device = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.') || name.StartsWith('.') || name.Length > 100
            || device is "CON" or "PRN" or "AUX" or "NUL" || device.Length == 4 && device[..3] is "COM" or "LPT" && char.IsDigit(device[3]))
            throw new ArgumentException($"Windows n'accepte pas ce nom : change {what}.");
    }

    /// <summary>Les fichiers .txt du dossier et de ses sous-dossiers directs, triés par métier. Ceux hors sous-dossier (« Général ») sont au début.</summary>
    public static List<RouteFile> List(string folder)
    {
        // Un seul niveau de sous-dossiers : choisir un disque entier ne doit pas bloquer la fenêtre.
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true };
        return Directory.EnumerateFiles(folder, "*.txt", options)
            .Select(path =>
            {
                var job = Path.GetDirectoryName(Path.GetRelativePath(folder, path));
                return new RouteFile(path, Path.GetFileNameWithoutExtension(path), string.IsNullOrEmpty(job) ? RouteFile.NoJob : job);
            })
            .OrderBy(r => r.Job != RouteFile.NoJob)
            .ThenBy(r => r.Job, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
