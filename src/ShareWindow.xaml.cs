using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Dofleche;

/// <summary>Donne le code de la route affichée, et enregistre une route à partir d'un code.</summary>
public partial class ShareWindow : Window
{
    private const string NewCategory = "Nouvelle catégorie…";
    private readonly string _text;
    private readonly string? _folder;
    private string _longCode = "";

    /// <summary>Texte de la route importée, ou null.</summary>
    public string? ImportedText { get; private set; }
    /// <summary>Fichier de la route importée, ou null si aucun dossier de routes n'est choisi.</summary>
    public string? ImportedPath { get; private set; }

    public ShareWindow(string text, string? folder, IEnumerable<string> categories, string? category)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DarkTitleBar.Apply(new WindowInteropHelper(this).Handle);
        // L'aperçu agrandit la fenêtre : elle reste centrée au lieu de dépasser en bas de l'écran.
        MaxHeight = SystemParameters.WorkArea.Height;
        SizeChanged += (_, e) => { if (e.PreviousSize.Height > 0) Top -= (e.NewSize.Height - e.PreviousSize.Height) / 2; };
        _text = text;
        _folder = Directory.Exists(folder) ? folder : null;
        CategoryList.ItemsSource = categories.Prepend(RouteFile.NoJob).Distinct().Append(NewCategory).ToList();
        CategoryList.SelectedItem = category ?? RouteFile.NoJob;
        SavePanel.Visibility = _folder is null ? Visibility.Collapsed : Visibility.Visible;
        ImportButton.Content = _folder is null ? "Ouvrir la route" : "Importer la route";
        PrepareCode();
        _ = ShowImportAsync();
    }

    /// <summary>Prépare le code long. Il n'est envoyé nulle part.</summary>
    private void PrepareCode()
    {
        CodeBox.Clear();
        CopyStatus.Text = "Le code court est facile à donner, mais la route est envoyée en ligne. Le code long marche sans internet.";
        try
        {
            _longCode = RouteCode.Encode(_text, notes: PositionsOnlyBox.IsChecked != true);
            ShareHint.Text = "Donne un code à un autre joueur : il importera la route affichée, sans fichier.";
        }
        catch (RouteCodeException ex)
        {
            SharePanel.Visibility = Visibility.Collapsed;
            ShareHint.Text = $"La route affichée ne peut pas être partagée. {ex.Message}";
        }
    }

    private void PositionsOnly_Click(object sender, RoutedEventArgs e) => PrepareCode();

    private void Long_Click(object sender, RoutedEventArgs e) => Copy(_longCode, $"Code long copié ({_longCode.Length} caractères).");

    private async void Short_Click(object sender, RoutedEventArgs e)
    {
        SharePanel.IsEnabled = false;
        CopyStatus.Text = "Envoi de la route…";
        try { Copy(await RouteServer.ShareAsync(_longCode), "Code court copié."); }
        catch (RouteCodeException ex) { Copy(_longCode, $"{ex.Message} Le code long est copié à la place."); }
        finally { SharePanel.IsEnabled = true; }
    }

    private void Copy(string code, string done)
    {
        CodeBox.Text = code;
        try
        {
            Clipboard.SetDataObject(code, copy: true);
            CopyStatus.Text = done;
        }
        catch (ExternalException) // une autre application occupe le presse-papiers
        {
            CopyStatus.Text = "Presse-papiers occupé : copie le code toi-même, ou réessaie.";
        }
    }

    private async void ImportBox_TextChanged(object sender, TextChangedEventArgs e) => await ShowImportAsync();

    private async Task ShowImportAsync()
    {
        ImportPanel.Visibility = Visibility.Collapsed;
        var text = ImportBox.Text;
        var trimmed = text.Trim();
        if (trimmed.Length < 8 && trimmed.All(char.IsAsciiLetterOrDigit))
        {
            SetImportStatus("Colle ou écris ici le code qu'on t'a donné.");
            return;
        }
        try
        {
            var code = text;
            if (RouteServer.ReadShortCode(text) is { } shortCode)
            {
                SetImportStatus("Recherche de la route…");
                code = await RouteServer.FindAsync(shortCode);
                if (ImportBox.Text != text) return; // le code a changé pendant la recherche
            }
            PreviewBox.Text = RouteCode.Decode(code);
            var steps = RouteParser.Parse(PreviewBox.Text).Steps;
            SetImportStatus($"Route de {steps.Count} étapes, de {steps[0]} à {steps[^1]}."
                + (_folder is null ? " Pour l'enregistrer dans tes routes, choisis d'abord ton dossier dans l'onglet Options." : ""));
            ImportPanel.Visibility = Visibility.Visible;
        }
        catch (RouteCodeException ex) { if (ImportBox.Text == text) SetImportStatus(ex.Message, error: true); }
    }

    private void SetImportStatus(string text, bool error = false)
    {
        ImportStatus.Text = text;
        ImportStatus.Foreground = (Brush)FindResource(error ? "Error" : "Muted");
    }

    private void CategoryList_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        CategoryBox.Visibility = CategoryList.SelectedItem is NewCategory ? Visibility.Visible : Visibility.Hidden;

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_folder is not null)
            {
                var category = CategoryList.SelectedItem is string chosen && chosen != NewCategory ? chosen : CategoryBox.Text;
                ImportedPath = RouteLibrary.SaveNew(_folder, category, NameBox.Text, PreviewBox.Text);
            }
            ImportedText = PreviewBox.Text;
            DialogResult = true;
        }
        catch (ArgumentException ex) { SetImportStatus(ex.Message, error: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetImportStatus($"Fichier inaccessible : {ex.Message}", error: true);
        }
    }
}
