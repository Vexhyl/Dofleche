using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Dofleche.Updater;

public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Remplace les fichiers de l'application, et remet les anciens en place si une étape échoue.</summary>
public static class Installer
{
    public const string AppExe = "Dofleche.exe";
    private const string SettingsFile = "reglages.json";
    private const string StagingFolder = ".maj", BackupPrefix = ".ancien-";

    public static Version? ParseVersion(string? text) =>
        Version.TryParse(text?.TrimStart('v'), out var v) ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0)) : null;

    public static bool HashMatches(string file, string digest)
    {
        using var stream = File.OpenRead(file);
        return digest.Equals("sha256:" + Convert.ToHexString(SHA256.HashData(stream)), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Supprime les restes d'une mise à jour précédente, dont l'ancien Updater.exe alors en cours d'exécution.</summary>
    public static void CleanUp(string folder)
    {
        foreach (var old in Directory.GetDirectories(folder, BackupPrefix + "*").Append(Path.Combine(folder, StagingFolder)))
            try { if (Directory.Exists(old)) Directory.Delete(old, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* réessayé au prochain lancement */ }
    }

    public static void Apply(string zip, string folder)
    {
        var staging = Path.Combine(folder, StagingFolder);
        var backup = Path.Combine(folder, BackupPrefix + Guid.NewGuid().ToString("N"));
        if (Directory.Exists(staging)) Directory.Delete(staging, true);
        ZipFile.ExtractToDirectory(zip, staging);
        if (!File.Exists(Path.Combine(staging, AppExe)))
            throw new UpdateException($"L'archive ne contient pas {AppExe}.");

        var saved = new List<string>();
        var installed = new List<string>();
        try
        {
            foreach (var source in Directory.GetFiles(staging, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(staging, source);
                if (name.Equals(SettingsFile, StringComparison.OrdinalIgnoreCase)) continue;
                var target = Path.Combine(folder, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (File.Exists(target))
                {
                    var kept = Path.Combine(backup, name);
                    Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
                    // Windows permet de déplacer un programme en cours d'exécution, pas de l'écraser.
                    File.Move(target, kept);
                    saved.Add(name);
                }
                File.Move(source, target);
                installed.Add(name);
            }
        }
        catch
        {
            foreach (var name in installed) File.Delete(Path.Combine(folder, name));
            foreach (var name in saved) File.Move(Path.Combine(backup, name), Path.Combine(folder, name));
            CleanUp(folder);
            throw;
        }
        CleanUp(folder);
    }
}
