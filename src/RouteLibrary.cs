using System.IO;

namespace Dofleche;

/// <summary>Une route du dossier choisi. Le métier est le nom de son sous-dossier.</summary>
public sealed record RouteFile(string Path, string Name, string Job)
{
    public const string NoJob = "Sans métier";

    public string Title => Job == NoJob ? Name : $"{Job} › {Name}";

    /// <summary>Texte lu par les lecteurs d'écran.</summary>
    public override string ToString() => Title;
}

public static class RouteLibrary
{
    /// <summary>Les fichiers .txt du dossier et de ses sous-dossiers directs, triés par métier. Ceux sans métier sont à la fin.</summary>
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
            .OrderBy(r => r.Job == RouteFile.NoJob)
            .ThenBy(r => r.Job, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
