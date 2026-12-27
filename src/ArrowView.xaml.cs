using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Dofleche;

/// <summary>La flèche et ses infos, utilisées par l'overlay et par l'aperçu des réglages.</summary>
public partial class ArrowView : UserControl
{
    private static readonly Brush PanelBackground = new SolidColorBrush(Color.FromArgb(0xB0, 0x14, 0x18, 0x20));
    private bool _movable;
    private bool _arrowOnly;
    private Route? _route;

    public ArrowView() => InitializeComponent();

    public void SetMovable(bool movable)
    {
        _movable = movable;
        Panel.BorderBrush = movable ? Brushes.DeepSkyBlue : Brushes.Transparent;
        UpdatePanel();
    }

    public void SetLook(Color color, bool outline, bool arrowOnly)
    {
        Arrow.Fill = new SolidColorBrush(color);
        Arrow.StrokeThickness = outline ? 4 : 0;
        _arrowOnly = arrowOnly;
        // Sans fond, le texte blanc serait illisible sur une carte claire.
        // Deux ombres superposées : une seule reste trop pâle.
        Distance.Effect = arrowOnly ? Halo() : null;
        DistanceHalo.Effect = arrowOnly ? Halo() : null;
        UpdateInfo();
        UpdatePanel();
    }

    // Le fond revient pendant le déplacement : Windows ne transmet pas les clics sur un pixel transparent.
    private void UpdatePanel() => Panel.Background = _arrowOnly && !_movable ? Brushes.Transparent : PanelBackground;

    /// <summary>« Flèche seule » garde le trajet quand la prochaine étape n'est pas la carte voisine.</summary>
    private void UpdateInfo()
    {
        if (_route is null) return;
        Distance.Visibility = Shown(!_arrowOnly || _route.Heading.Distance > 1);
        Target.Visibility = Progress.Visibility = Shown(!_arrowOnly);
        Note.Visibility = Shown(!_arrowOnly && Note.Text.Length > 0);
    }

    private static DropShadowEffect Halo() => new() { Color = Colors.Black, ShadowDepth = 0, BlurRadius = 4 };

    private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

    public void Render(Route route)
    {
        _route = route;
        var heading = route.Heading;
        var showArrow = !route.Finished && !heading.IsZero;
        Arrow.Visibility = Shown(showArrow);
        Symbol.Text = showArrow ? "" : route.Finished ? "✓" : "●";
        Rotation.Angle = heading.Angle;
        Distance.Text = route.Finished ? "Arrivée" : heading.Text;
        var shown = route.Target ?? route.Current;
        Target.Text = shown.ToString();
        Note.Text = shown.Note;
        Progress.Text = $"Étape {route.Index} / {route.Steps.Count - 1}";
        UpdateInfo();
    }
}
