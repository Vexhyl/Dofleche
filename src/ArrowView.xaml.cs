using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dofleche;

/// <summary>La flèche et ses infos, utilisées par l'overlay et par l'aperçu des réglages.</summary>
public partial class ArrowView : UserControl
{
    private static readonly Brush PanelBackground = new SolidColorBrush(Color.FromArgb(0xB0, 0x14, 0x18, 0x20));
    private static readonly Brush ProgressColor = new SolidColorBrush(Color.FromRgb(0xA8, 0xB0, 0xBD));
    private bool _movable;
    private bool _arrowOnly;
    private bool _noBackground;
    private Route? _route;

    public ArrowView() => InitializeComponent();

    public void SetMovable(bool movable)
    {
        _movable = movable;
        Panel.BorderBrush = movable ? Brushes.DeepSkyBlue : Brushes.Transparent;
        UpdatePanel();
    }

    public void SetLook(Color color, bool outline, bool arrowOnly, bool noBackground)
    {
        Arrow.Fill = new SolidColorBrush(color);
        Arrow.StrokeThickness = outline ? 4 : 0;
        Mount.SetLook(color, outline);
        _arrowOnly = arrowOnly;
        _noBackground = arrowOnly || noBackground;
        // Sans fond, le texte blanc serait illisible sur une carte claire.
        foreach (var text in new[] { Symbol, Streak, Distance, Position, Note, NextNote, Progress }) text.Outlined = _noBackground;
        Progress.Fill = _noBackground ? Brushes.White : ProgressColor;
        UpdateInfo();
        UpdatePanel();
    }

    // Le fond revient pendant le déplacement : Windows ne transmet pas les clics sur un pixel transparent.
    private void UpdatePanel() => Panel.Background = _noBackground && !_movable ? Brushes.Transparent : PanelBackground;

    /// <summary>« Flèche seule » garde le trajet quand la prochaine étape n'est pas la carte voisine.</summary>
    private void UpdateInfo()
    {
        if (_route is null) return;
        Distance.Visibility = Shown(_arrowOnly ? _route.Heading.Distance > 1 : _route.Heading.Distance != 1);
        Streak.Visibility = Shown(_arrowOnly && _route.Streak.Total > 1);
        Position.Visibility = Progress.Visibility = Shown(!_arrowOnly);
        Note.Visibility = Shown(!_arrowOnly && Note.Text.Length > 0);
        NextNote.Visibility = Shown(!_arrowOnly && NextNote.Text.Length > 0);
    }

    private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

    public void Render(Route route)
    {
        _route = route;
        var heading = route.Heading;
        // Au-delà d'une carte, une flèche unique serait en diagonale ou trompeuse : la dragodinde la remplace.
        Arrow.Visibility = Shown(heading.Distance == 1);
        MountBox.Visibility = Shown(heading.Distance > 1);
        if (heading.Dx != 0) Mount.Face(left: heading.Dx < 0); // garde son sens sur un trajet vertical
        Symbol.Text = !heading.IsZero ? "" : route.Finished ? "✓" : "●";
        Rotation.Angle = heading.Angle;
        Distance.Text = route.Finished ? "Arrivée" : heading.Text;
        Streak.Text = $"({route.Streak.Rank}/{route.Streak.Total})";
        Position.Text = route.PositionText;
        Note.Text = route.Current.Note;
        NextNote.Text = route.NextNoteText;
        Progress.Text = $"Étape {route.Index + 1} / {route.Steps.Count}";
        UpdateInfo();
    }
}
