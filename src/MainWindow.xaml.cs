using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Dofleche;

public partial class MainWindow : Window
{
    private static readonly (string Name, string Code)[] Palette =
    [
        ("Jaune", Settings.DefaultArrowColor), ("Orange", "#FF7A1A"), ("Rouge", "#F03E3E"), ("Rose", "#FF5CC8"),
        ("Violet", "#9B5CFF"), ("Bleu", "#2F9BFF"), ("Vert", "#3DDC68"), ("Blanc", "#FFFFFF")
    ];

    private readonly Settings _settings = Settings.Load();
    private readonly OverlayWindow _overlay;
    private readonly bool _ready;
    private Hotkeys? _hotkeys;
    private StepMarks? _marks;
    private Route? _route;
    private bool _hotkeysOk;
    private string _savedText = "";
    private bool _listing;
    private List<RouteFile> _routes = [];
    private string? _job;
    private int _wheel;

    public MainWindow()
    {
        InitializeComponent();
        // Pas dans l'initialiseur du champ : la flèche deviendrait la fenêtre principale de l'application
        // et fermer cette fenêtre-ci n'arrêterait plus le programme.
        _overlay = new OverlayWindow();
        RouteBox.Text = _settings.RouteText;
        ScaleSlider.Value = _settings.Scale;
        OpacitySlider.Value = _settings.Opacity;
        ArrowOnlyBox.IsChecked = _settings.ArrowOnly;
        NoBackgroundBox.IsChecked = _settings.NoBackground;
        OutlineBox.IsChecked = _settings.Outline;
        Preview.Render(new Route([new(1, -18, ""), new(4, -18, "Banque")]));
        if (ParseColor(_settings.ArrowColor) is null) _settings.ArrowColor = Settings.DefaultArrowColor;
        ColorBox.Text = _settings.ArrowColor;
        AddSwatches();
        if (_settings.RouteFile is { } file && File.Exists(file)) TryFile(() => _savedText = File.ReadAllText(file));
        RefreshRoutes();
        _ready = true;
        ApplyLook();
        SetupKeyBox(NextKey, () => _settings.Next, v => _settings.Next = v);
        SetupKeyBox(PreviousKey, () => _settings.Previous, v => _settings.Previous = v);
        SetupKeyBox(ToggleKey, () => _settings.Toggle, v => _settings.Toggle = v);
        SourceInitialized += (_, _) => DarkTitleBar.Apply(new WindowInteropHelper(this).Handle);
        Loaded += OnLoaded;
        Closing += OnClosing;
        Activated += (_, _) => RefreshRoutes(); // au retour de l'Explorateur
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _marks = new StepMarks(RouteBox, (Brush)FindResource("Accent"), (Brush)FindResource("Muted"));
        _marks.StepChosen += number => ContinueRoute(number);
        RouteBox.TextChanged += (_, _) => HighlightStep(scroll: false);
        _overlay.Left = _settings.Left ?? (SystemParameters.PrimaryScreenWidth - 180) / 2;
        _overlay.Top = _settings.Top ?? 40;
        KeepOverlayOnScreen();
        _hotkeys = new Hotkeys(new WindowInteropHelper(this).Handle);
        SetStatus("Écris ou ouvre un itinéraire, puis démarre-le.");
        if (_settings.RouteText.Length > 0) StartRoute(_settings.Index);
        RegisterHotkeys();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _hotkeys?.Dispose();
        _settings.Left = _overlay.Left;
        _settings.Top = _overlay.Top;
        try { _settings.Save(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Réglages non enregistrés : {ex.Message}", "Dofleche");
        }
    }

    private void KeepOverlayOnScreen()
    {
        double left = SystemParameters.VirtualScreenLeft, top = SystemParameters.VirtualScreenTop;
        _overlay.Left = Math.Clamp(_overlay.Left, left, left + SystemParameters.VirtualScreenWidth - 100);
        _overlay.Top = Math.Clamp(_overlay.Top, top, top + SystemParameters.VirtualScreenHeight - 100);
    }

    private bool StartRoute(int index)
    {
        var (steps, errors) = RouteParser.Parse(RouteBox.Text);
        if (errors.Count > 0)
        {
            SetStatus(string.Join("\n", errors.Take(3)), error: true);
            return false;
        }
        _route = new Route(steps, index);
        _settings.RouteText = RouteBox.Text;
        _overlay.Show();
        Refresh();
        return true;
    }

    private void Refresh()
    {
        if (_route is null) return;
        _settings.Index = _route.Index;
        _overlay.View.Render(_route);
        ToggleButton.IsEnabled = true;
        PreviousButton.IsEnabled = _route.Index > 0;
        NextButton.IsEnabled = true;
        RouteProgress.Maximum = _route.Steps.Count - 1;
        RouteProgress.Value = _route.Index;
        HighlightStep(scroll: !RouteBox.IsKeyboardFocused);
        SetStatus(_route.Target is { } target
            ? $"Position supposée : {_route.Current}. Prochaine étape : {target} ({_route.Heading.Text})."
            : $"Itinéraire terminé en {_route.Current}. Valide encore pour revenir à l'étape 1.");
    }

    private void HighlightStep(bool scroll)
    {
        var line = _route is null ? null : RouteParser.LineOf(RouteBox.Text, _route.Index, _route.Current);
        _marks?.Show(line);
        if (scroll && line is { } shown && shown < RouteBox.LineCount) RouteBox.ScrollToLine(shown);
    }

    private void Next()
    {
        if (_route is null) return;
        var destination = _route.Advance();
        Refresh();
        if (destination is not null) CopyTravel(destination);
    }

    private void CopyTravel(Step target)
    {
        try
        {
            Clipboard.SetDataObject(target.TravelCommand, copy: true);
            SetStatus($"{Status.Text}\nCopié : {target.TravelCommand}");
        }
        catch (ExternalException) // une autre application occupe le presse-papiers
        {
            SetStatus($"{Status.Text}\nPresse-papiers occupé : {target.TravelCommand} n'a pas été copié.", error: true);
        }
    }

    private void Previous() { _route?.Back(); Refresh(); }

    private void Toggle()
    {
        if (_route is null) return;
        if (_overlay.IsVisible) _overlay.Hide(); else _overlay.Show();
    }

    private void SetStatus(string text, bool error = false)
    {
        Status.Text = text;
        Status.Foreground = (Brush)FindResource(error ? "Error" : "Text");
    }

    private void RegisterHotkeys()
    {
        if (_hotkeys is null) return;
        _hotkeys.Clear();
        var refused = new List<string>();
        foreach (var (spec, action) in new (HotkeySpec, Action)[]
                 { (_settings.Next, Next), (_settings.Previous, Previous), (_settings.Toggle, Toggle) })
            if (!_hotkeys.Register(spec, action)) refused.Add(spec.ToString());
        _hotkeysOk = refused.Count == 0;
        if (!_hotkeysOk)
            SetStatus($"Raccourci refusé ou déjà attribué à une autre action, choisis-en un autre : {string.Join(", ", refused)}", error: true);
    }

    private void SetupKeyBox(TextBox box, Func<HotkeySpec> get, Action<HotkeySpec> set)
    {
        box.Text = get().ToString();
        var capturing = false;
        void Capture()
        {
            capturing = true;
            // Suspend les raccourcis pendant la saisie, sinon Windows intercepterait les touches.
            _hotkeys?.Clear();
            box.Text = "Touche ou bouton de souris…";
        }
        // Pas sur la prise de focus : ouvrir l'onglet ou revenir à la fenêtre peut donner le focus au champ.
        // Différé : changer le texte pendant le clic laisse la souris capturée par le champ, et le clic suivant est perdu.
        box.PreviewMouseLeftButtonUp += (_, _) => Dispatcher.BeginInvoke(() => { if (box.IsKeyboardFocused) Capture(); });
        box.LostKeyboardFocus += (_, _) =>
        {
            if (!capturing) return;
            capturing = false;
            box.Text = get().ToString();
            RegisterHotkeys();
        };
        void Assign(HotkeySpec spec)
        {
            set(spec);
            Root.Focus(); // termine la saisie et réactive les raccourcis
            if (!_hotkeysOk) return;
            SetStatus(spec.BlocksOrdinaryKey
                ? $"Raccourci enregistré : {spec}. Attention : cette touche ne marchera plus ailleurs (chat compris) tant que Dofleche est ouvert."
                : $"Raccourci enregistré : {spec}.");
        }
        box.PreviewKeyDown += (_, e) =>
        {
            var key = RealKey(e);
            if (!capturing)
            {
                if (key is not (Key.Enter or Key.Space)) return;
                e.Handled = true;
                Capture();
                return;
            }
            e.Handled = true;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift
                or Key.RightShift or Key.LWin or Key.RWin) return;
            if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None) { Root.Focus(); return; }
            if (KeyInterop.VirtualKeyFromKey(key) == 0)
            {
                SetStatus("Windows ne reconnaît pas cette touche, choisis-en une autre.", error: true);
                return;
            }
            Assign(new HotkeySpec(Keyboard.Modifiers, key));
        };
        // Windows ne signale Impr. écran qu'au relâchement.
        box.PreviewKeyUp += (_, e) =>
        {
            if (!capturing || RealKey(e) != Key.PrintScreen) return;
            e.Handled = true;
            Assign(new HotkeySpec(Keyboard.Modifiers, Key.PrintScreen));
        };
        // Sur toute la fenêtre, au cas où la souris a quitté le champ.
        PreviewMouseDown += (_, e) =>
        {
            if (!capturing) return;
            // Le clic gauche seul reste nécessaire pour utiliser l'application.
            if (e.ChangedButton == MouseButton.Left && Keyboard.Modifiers == ModifierKeys.None) return;
            e.Handled = true;
            Assign(new HotkeySpec(Keyboard.Modifiers, Key.None, e.ChangedButton));
        };
    }

    private static Key RealKey(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey, // ^ et ¨ sur un clavier français
        _ => e.Key
    };

    private void ApplyLook()
    {
        _overlay.SetScale(_settings.Scale);
        _overlay.Opacity = _settings.Opacity;
        Preview.Opacity = _settings.Opacity;
        NoBackgroundBox.IsEnabled = !_settings.ArrowOnly; // « Flèche seule » retire déjà le fond
        if (ParseColor(_settings.ArrowColor) is not { } color) return;
        foreach (var view in new[] { _overlay.View, Preview })
            view.SetLook(color, _settings.Outline, _settings.ArrowOnly, _settings.NoBackground);
        foreach (Button swatch in Swatches.Children)
            swatch.BorderBrush = ((SolidColorBrush)swatch.Background).Color == color
                ? (Brush)FindResource("Text") : Brushes.Transparent;
    }

    private static Color? ParseColor(string? code) =>
        code is { Length: 7 } && code[0] == '#' &&
        int.TryParse(code.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb)
            ? Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : null;

    private void AddSwatches()
    {
        foreach (var (name, code) in Palette)
        {
            var button = new Button
            {
                Style = (Style)FindResource("Swatch"),
                Background = new SolidColorBrush(ParseColor(code)!.Value), ToolTip = name
            };
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            button.Click += (_, _) => ColorBox.Text = code;
            Swatches.Children.Add(button);
        }
    }

    private void Color_Changed(object sender, TextChangedEventArgs e)
    {
        var valid = ParseColor(ColorBox.Text) is not null;
        ColorBox.Foreground = (Brush)FindResource(valid ? "Text" : "Error");
        if (!_ready || !valid) return;
        _settings.ArrowColor = ColorBox.Text;
        ApplyLook();
    }

    private void Option_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _settings.ArrowOnly = ArrowOnlyBox.IsChecked == true;
        _settings.NoBackground = NoBackgroundBox.IsChecked == true;
        _settings.Outline = OutlineBox.IsChecked == true;
        ApplyLook();
    }

    private void Look_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_ready) return;
        _settings.Scale = ScaleSlider.Value;
        _settings.Opacity = OpacitySlider.Value;
        ApplyLook();
    }

    // Le joueur est au départ : choisir la route lui en a donné la commande.
    private void Start_Click(object sender, RoutedEventArgs e)
    {
        if (StartRoute(0)) CopyTravel(_route!.Target ?? _route.Current);
    }

    /// <summary>Affiche la route qui vient d'être choisie et copie la commande pour aller à son départ.</summary>
    private void GoToStart()
    {
        if (!StartRoute(0)) return;
        SetStatus($"Va au départ : {_route!.Current}. Une fois sur place, clique sur « Démarrer l'itinéraire ».");
        CopyTravel(_route.Current);
    }

    private void StepBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        _ = int.TryParse(StepBox.Text, out var number); // 0 si ce n'est pas un nombre
        if (ContinueRoute(number)) StepBox.Clear();
    }

    /// <summary>Reprend à l'étape donnée, comme si toutes les précédentes venaient d'être validées.</summary>
    private bool ContinueRoute(int number)
    {
        var (steps, errors) = RouteParser.Parse(RouteBox.Text);
        if (errors.Count == 0 && (number < 1 || number > steps.Count))
        {
            SetStatus($"Écris un numéro d'étape entre 1 et {steps.Count}.", error: true);
            return false;
        }
        if (!StartRoute(number - 1)) return false;
        if (_route!.Target is { } target) CopyTravel(target);
        return true;
    }

    private void Next_Click(object sender, RoutedEventArgs e) => Next();
    private void Previous_Click(object sender, RoutedEventArgs e) => Previous();
    private void Toggle_Click(object sender, RoutedEventArgs e) => Toggle();
    private void Move_Changed(object sender, RoutedEventArgs e) => _overlay.SetMovable(MoveBox.IsChecked == true);

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Itinéraire (*.txt)|*.txt", InitialDirectory = _settings.RoutesFolder };
        if (dialog.ShowDialog(this) == true) OpenRoute(dialog.FileName);
    }

    private void OpenRoute(string path)
    {
        if (CanReplaceText($"« {Path.GetFileNameWithoutExtension(path)} »"))
            TryFile(() =>
            {
                var text = File.ReadAllText(path);
                SetRouteFile(path, text);
                RouteBox.Text = text;
                GoToStart();
            });
        RefreshRoutes(); // remet la sélection sur la route affichée si l'ouverture n'a pas eu lieu
    }

    private void Share_Click(object sender, RoutedEventArgs e)
    {
        var window = new ShareWindow(RouteBox.Text, _settings.RoutesFolder, _routes.Select(r => r.Job), DisplayedRoute()?.Job) { Owner = this };
        if (window.ShowDialog() != true) return;
        if (window.ImportedPath is { } path) OpenRoute(path);
        else if (CanReplaceText("la route importée"))
        {
            _settings.RouteFile = null;
            _savedText = "";
            RouteBox.Text = window.ImportedText!;
            GoToStart();
            RefreshRoutes();
        }
    }

    private bool CanReplaceText(string route) =>
        !HasUnsavedText || MessageBox.Show(this, $"L'itinéraire affiché n'est pas enregistré. L'abandonner et ouvrir {route} ?",
            "Dofleche", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private bool HasUnsavedText =>
        !string.IsNullOrWhiteSpace(RouteBox.Text) && RouteBox.Text.ReplaceLineEndings() != _savedText.ReplaceLineEndings();

    private void SetRouteFile(string path, string text)
    {
        _settings.RouteFile = path;
        _savedText = text;
        _job = null; // la liste revient sur la catégorie de cette route
    }

    /// <summary>Relit le dossier des routes, puis sélectionne la catégorie choisie et la route affichée.</summary>
    private void RefreshRoutes()
    {
        if (JobList.IsDropDownOpen || RouteList.IsDropDownOpen) return;
        _routes = [];
        var hint = "Choisis ton dossier de routes dans l'onglet Options";
        if (_settings.RoutesFolder is { } folder)
            try
            {
                _routes = RouteLibrary.List(folder);
                hint = "Aucun fichier .txt dans le dossier des routes";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                hint = "Dossier des routes introuvable";
            }
        FolderText.Text = _settings.RoutesFolder ?? "Aucun dossier choisi";
        var jobs = _routes.Select(r => r.Job).Distinct().ToList();
        if (_job is null || !jobs.Contains(_job)) _job = DisplayedRoute()?.Job;
        _listing = true;
        SetItems(JobList, jobs);
        JobList.SelectedItem = _job;
        // Sans sous-dossier, il n'y a rien à séparer.
        JobList.Visibility = jobs.Any(j => j != RouteFile.NoJob) ? Visibility.Visible : Visibility.Collapsed;
        _listing = false;
        ShowJobRoutes(hint);
    }

    /// <summary>Remplit la liste des routes avec celles de la catégorie choisie.</summary>
    private void ShowJobRoutes(string emptyHint = "")
    {
        var separated = JobList.Visibility == Visibility.Visible;
        var routes = separated ? _routes.Where(r => r.Job == _job).ToList() : _routes;
        _listing = true;
        SetItems(RouteList, routes);
        RouteList.SelectedItem = DisplayedRoute() is { } shown && routes.Contains(shown) ? shown : null;
        RouteList.Tag = _routes.Count == 0 ? emptyHint : separated && _job is null ? "Choisis d'abord une catégorie" : "Choisis une route";
        RouteList.IsEnabled = routes.Count > 0;
        _listing = false;
    }

    private RouteFile? DisplayedRoute() =>
        _routes.Find(r => string.Equals(r.Path, _settings.RouteFile, StringComparison.OrdinalIgnoreCase));

    private static void SetItems<T>(ComboBox list, List<T> items)
    {
        if (list.ItemsSource is not List<T> shown || !shown.SequenceEqual(items)) list.ItemsSource = items;
    }

    private void JobList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_listing || JobList.SelectedItem is not string job) return;
        _job = job;
        ShowJobRoutes();
        // Choisie dans la liste ouverte : on enchaîne sur les routes.
        if (JobList.IsDropDownOpen) Dispatcher.BeginInvoke(() => RouteList.IsDropDownOpen = true, DispatcherPriority.Input);
    }

    private void RouteList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_listing && RouteList.SelectedItem is RouteFile route)
            Dispatcher.BeginInvoke(() => OpenRoute(route.Path)); // une fois la liste refermée
    }

    /// <summary>Un cran de molette fait défiler une ligne. Liste fermée, il changerait de route sans le vouloir : on l'ignore.</summary>
    private void List_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        var list = (ComboBox)sender;
        if (!list.IsDropDownOpen || list.Template.FindName("Scroll", list) is not ScrollViewer scroll) return;
        // Un pavé tactile envoie des fractions de cran.
        if (Math.Sign(e.Delta) != Math.Sign(_wheel)) _wheel = 0;
        _wheel += e.Delta;
        for (; _wheel >= Mouse.MouseWheelDeltaForOneLine; _wheel -= Mouse.MouseWheelDeltaForOneLine) scroll.LineUp();
        for (; _wheel <= -Mouse.MouseWheelDeltaForOneLine; _wheel += Mouse.MouseWheelDeltaForOneLine) scroll.LineDown();
    }

    // Survoler une ligne coupée en bas de la liste la ferait défiler toute seule. Au clavier, il faut garder ce défilement.
    private void ListItem_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e) => e.Handled = ((UIElement)sender).IsMouseOver;

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Dossier des routes", InitialDirectory = _settings.RoutesFolder };
        if (dialog.ShowDialog(this) != true) return;
        _settings.RoutesFolder = dialog.FolderName;
        RefreshRoutes();
        SetStatus($"Dossier des routes : {_routes.Count} route(s) trouvée(s).");
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "Itinéraire (*.txt)|*.txt", InitialDirectory = _settings.RoutesFolder };
        dialog.FileName = Path.GetFileName(_settings.RouteFile) ?? "itineraire.txt";
        if (_settings.RouteFile is { } current && Directory.Exists(Path.GetDirectoryName(current)))
            dialog.InitialDirectory = Path.GetDirectoryName(current);
        if (dialog.ShowDialog(this) == true)
            TryFile(() =>
            {
                File.WriteAllText(dialog.FileName, RouteBox.Text);
                SetRouteFile(dialog.FileName, RouteBox.Text);
                RefreshRoutes();
                SetStatus("Itinéraire enregistré.");
            });
    }

    private void TryFile(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus($"Fichier inaccessible : {ex.Message}", error: true);
        }
    }
}
