using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Dofleche.Updater;

public partial class MainWindow : Window
{
    private static readonly string Folder = AppContext.BaseDirectory;
    private static readonly string AppPath = Path.Combine(Folder, Installer.AppExe);
    private readonly GitHubClient _github = new();
    private Func<Task>? _action;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DarkTitleBar.Apply(new WindowInteropHelper(this).Handle);
        Loaded += async (_, _) => { Installer.CleanUp(Folder); await RunAsync(CheckAsync); };
        Closing += (_, e) => e.Cancel = _busy; // ne pas couper un remplacement de fichiers en cours
        Closed += (_, _) => _github.Dispose();
    }

    private static Version? InstalledVersion() =>
        File.Exists(AppPath) ? Installer.ParseVersion(FileVersionInfo.GetVersionInfo(AppPath).FileVersion) : null;

    private async Task CheckAsync()
    {
        SetStatus("Recherche de la dernière version…");
        var installed = InstalledVersion();
        Installed.Text = installed?.ToString() ?? "aucune";
        var release = await _github.GetLatestAsync();
        Latest.Text = release.Version.ToString();
        if (installed is not null && installed >= release.Version)
        {
            SetStatus("Dofleche est à jour.");
            Offer("Lancer Dofleche", LaunchAsync);
            return;
        }
        SetStatus("Une nouvelle version est disponible. Dofleche sera fermé pendant la mise à jour ; tes réglages sont conservés.");
        Offer(installed is null ? "Installer" : "Mettre à jour", () => UpdateAsync(release));
    }

    private async Task UpdateAsync(Release release)
    {
        var zip = Path.Combine(Path.GetTempPath(), $"Dofleche-{Guid.NewGuid():N}.zip");
        try
        {
            SetStatus("Téléchargement…");
            await _github.DownloadAsync(release, zip, new Progress<double>(v => Progress.Value = v));
            if (!await Task.Run(() => Installer.HashMatches(zip, release.Digest)))
                throw new UpdateException("Le fichier téléchargé est abîmé : rien n'a été modifié. Réessaie.");
            SetStatus("Installation…");
            await CloseAppAsync();
            await Task.Run(() => Installer.Apply(zip, Folder));
        }
        finally
        {
            File.Delete(zip);
        }
        Installed.Text = InstalledVersion()?.ToString() ?? "aucune";
        SetStatus("Mise à jour terminée.");
        Offer("Lancer Dofleche", LaunchAsync);
    }

    /// <summary>Ferme normalement le Dofleche de ce dossier, pour qu'il enregistre ses réglages.</summary>
    private static async Task CloseAppAsync()
    {
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Installer.AppExe)))
            using (process)
            {
                if (!AppPath.Equals(process.MainModule?.FileName, StringComparison.OrdinalIgnoreCase)) continue;
                process.CloseMainWindow();
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try { await process.WaitForExitAsync(limit.Token); }
                catch (OperationCanceledException) { throw new UpdateException("Dofleche ne se ferme pas. Ferme-le, puis réessaie."); }
            }
    }

    private Task LaunchAsync()
    {
        Process.Start(new ProcessStartInfo(AppPath) { WorkingDirectory = Folder })?.Dispose();
        Dispatcher.BeginInvoke(Close);
        return Task.CompletedTask;
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (_action is { } action) await RunAsync(action);
    }

    private async Task RunAsync(Func<Task> action)
    {
        _busy = true;
        ActionButton.IsEnabled = false;
        try { await action(); }
        catch (Exception e) when (e is UpdateException or HttpRequestException or TaskCanceledException or IOException
                                      or UnauthorizedAccessException or InvalidDataException or JsonException
                                      or KeyNotFoundException or System.ComponentModel.Win32Exception)
        {
            Progress.Value = 0;
            SetStatus(e switch
            {
                UpdateException => e.Message,
                HttpRequestException or TaskCanceledException => "Connexion à GitHub impossible. Vérifie ta connexion Internet.",
                _ => $"La mise à jour a échoué : {e.Message}"
            }, error: true);
            Offer("Réessayer", CheckAsync);
        }
        finally
        {
            _busy = false;
            ActionButton.IsEnabled = true;
        }
    }

    private void Offer(string label, Func<Task> action)
    {
        ActionButton.Content = label;
        _action = action;
    }

    private void SetStatus(string text, bool error = false)
    {
        Status.Text = text;
        Status.Foreground = (Brush)FindResource(error ? "Error" : "Text");
    }
}
