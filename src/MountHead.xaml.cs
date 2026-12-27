using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Dofleche;

/// <summary>Tête de dragodinde, teintée avec la couleur choisie.</summary>
public partial class MountHead : UserControl
{
    private static readonly Brush OutlineBrush = new SolidColorBrush(Color.FromRgb(0x2A, 0x17, 0x12));

    public MountHead() => InitializeComponent();

    public void SetLook(Color color, bool outline)
    {
        var main = new SolidColorBrush(color);
        var dark = new SolidColorBrush(Mix(color, Color.FromRgb(0x20, 0x10, 0x10), 0.32));
        var light = new SolidColorBrush(Mix(color, Colors.White, 0.45));
        foreach (Shape part in Drawing.Children)
        {
            var tag = part.Tag as string ?? "";
            if (tag.StartsWith("Main")) part.Fill = main;
            else if (tag.StartsWith("Dark")) part.Fill = dark;
            else if (tag.StartsWith("Light")) part.Fill = light;
            part.Stroke = OutlineBrush;
            part.StrokeLineJoin = PenLineJoin.Round;
            part.StrokeStartLineCap = part.StrokeEndLineCap = PenLineCap.Round;
            part.StrokeThickness = tag == "Line" ? 1.4 : outline && !tag.EndsWith("Flat") ? 2 : 0;
        }
    }

    public void Face(bool left) => Mirror.ScaleX = left ? -1 : 1;

    private static Color Mix(Color from, Color to, double part)
    {
        byte Channel(byte a, byte b) => (byte)(a + (b - a) * part);
        return Color.FromRgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
    }
}
