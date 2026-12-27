using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Dofleche;

/// <summary>Surligne une ligne d'un champ de texte, sans toucher au texte ni à la sélection.</summary>
public sealed class LineHighlight : Adorner
{
    private readonly TextBox _box;
    private readonly Brush _bar;
    private readonly Brush _fill;
    private int? _line;

    public LineHighlight(TextBox box, Brush color) : base(box)
    {
        _box = box;
        _bar = color;
        _fill = color.Clone();
        _fill.Opacity = 0.18;
        IsHitTestVisible = false;
        box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => InvalidateVisual()));
    }

    public void Show(int? line)
    {
        _line = line;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (_line is not { } line || line >= _box.LineCount) return;
        var start = _box.GetCharacterIndexFromLineIndex(line);
        var text = start < 0 ? Rect.Empty : _box.GetRectFromCharacterIndex(start);
        if (text.IsEmpty) return;
        drawing.PushClip(new RectangleGeometry(new Rect(2, 4, Math.Max(0, ActualWidth - 4), Math.Max(0, ActualHeight - 8))));
        drawing.DrawRectangle(_fill, null, new Rect(2, text.Top, Math.Max(0, ActualWidth - 4), text.Height));
        drawing.DrawRectangle(_bar, null, new Rect(2, text.Top, 4, text.Height));
        drawing.Pop();
    }
}
