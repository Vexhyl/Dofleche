using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Dofleche;

public partial class OverlayWindow : Window
{
    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => SetMovable(false);
        MouseLeftButtonDown += (_, _) => DragMove();
    }

    public void SetMovable(bool movable)
    {
        WindowStyles.Apply(new WindowInteropHelper(this).EnsureHandle(), clickThrough: !movable);
        View.SetMovable(movable);
    }

    public void SetScale(double scale) => View.LayoutTransform = new ScaleTransform(scale, scale);
}
