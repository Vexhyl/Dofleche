using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dofleche;

/// <summary>La flèche et ses infos, utilisées par l'overlay et par l'aperçu des réglages.</summary>
public partial class ArrowView : UserControl
{
    private static readonly Brush PanelBackground = new SolidColorBrush(Color.FromArgb(0xB0, 0x14, 0x18, 0x20));
    private bool _movable;
    private bool _arrowOnly;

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
        Info.Visibility = arrowOnly ? Visibility.Collapsed : Visibility.Visible;
        UpdatePanel();
    }

    // Le fond revient pendant le déplacement : Windows ne transmet pas les clics sur un pixel transparent.
    private void UpdatePanel() => Panel.Background = _arrowOnly && !_movable ? Brushes.Transparent : PanelBackground;

    public void Render(Route route)
    {
        var heading = route.Heading;
        var showArrow = !route.Finished && !heading.IsZero;
        Arrow.Visibility = showArrow ? Visibility.Visible : Visibility.Collapsed;
        Symbol.Text = showArrow ? "" : route.Finished ? "✓" : "●";
        Rotation.Angle = heading.Angle;
        Distance.Text = route.Finished ? "Arrivée" : heading.Text;
        var shown = route.Target ?? route.Current;
        Target.Text = shown.ToString();
        Note.Text = shown.Note;
        Note.Visibility = shown.Note.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Progress.Text = $"Étape {route.Index} / {route.Steps.Count - 1}";
    }
}
