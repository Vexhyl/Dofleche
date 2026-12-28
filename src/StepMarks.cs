using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Dofleche;

/// <summary>Numérote les étapes dans la marge de l'itinéraire et surligne celle en cours, sans toucher au texte.</summary>
public sealed class StepMarks : Adorner
{
    private readonly TextBox _box;
    private readonly Brush _accent;
    private readonly Brush _muted;
    private readonly Brush _fill;
    private int? _line;

    /// <summary>Double-clic sur un numéro de la marge.</summary>
    public event Action<int>? StepChosen;

    public StepMarks(TextBox box, Brush accent, Brush muted) : base(box)
    {
        _box = box;
        _accent = accent;
        _muted = muted;
        _fill = accent.Clone();
        _fill.Opacity = 0.18;
        IsHitTestVisible = false;
        box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => InvalidateVisual()));
        box.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount != 2 || NumberAt(e.GetPosition(box)) is not { } number) return;
            e.Handled = true; // sinon le double-clic sélectionne un mot
            StepChosen?.Invoke(number);
        };
        box.AddHandler(Mouse.QueryCursorEvent, new QueryCursorEventHandler((_, e) =>
        {
            if (NumberAt(e.GetPosition(box)) is null) return;
            e.Cursor = Cursors.Hand;
            e.Handled = true;
        }), handledEventsToo: true);
        // Changer d'onglet retire le champ de la fenêtre, et WPF supprime alors ce calque : on le remet à chaque retour.
        box.Loaded += (_, _) => Attach();
        Attach();
    }

    private void Attach()
    {
        if (AdornerLayer.GetAdornerLayer(_box) is not { } layer) return;
        if (layer.GetAdorners(_box)?.Contains(this) != true) layer.Add(this);
        Show(_line);
    }

    /// <summary>Redessine la marge, en surlignant la ligne donnée.</summary>
    public void Show(int? line)
    {
        _line = line;
        InvalidateVisual();
        // Après un changement de texte, les lignes ne sont connues qu'une fois la mise en page refaite.
        Dispatcher.BeginInvoke(InvalidateVisual, DispatcherPriority.Loaded);
    }

    // Le modèle du champ applique la marge intérieure deux fois : autour de la zone défilante, puis dedans.
    private double MarginLeft => _box.Padding.Left * 2;
    private double MarginTop => _box.Padding.Top * 2;

    private int? NumberAt(Point point)
    {
        if (point.X < 0 || point.X >= MarginLeft || point.Y < MarginTop || point.Y > ActualHeight - MarginTop) return null;
        int first = _box.GetFirstVisibleLineIndex(), last = _box.GetLastVisibleLineIndex();
        if (first < 0 || last >= _box.LineCount) return null;
        var numbers = RouteParser.NumberLines(_box.Text);
        for (var line = first; line <= last && line < numbers.Count; line++)
        {
            var text = _box.GetRectFromCharacterIndex(_box.GetCharacterIndexFromLineIndex(line));
            if (point.Y >= text.Top && point.Y < text.Bottom) return numbers[line];
        }
        return null;
    }

    protected override void OnRender(DrawingContext drawing)
    {
        int first = _box.GetFirstVisibleLineIndex(), last = _box.GetLastVisibleLineIndex();
        if (first < 0 || last < first || last >= _box.LineCount) return; // mise en page pas encore prête
        var numbers = RouteParser.NumberLines(_box.Text);
        var typeface = new Typeface(_box.FontFamily, _box.FontStyle, _box.FontWeight, _box.FontStretch);
        double left = MarginLeft, top = MarginTop;
        drawing.PushClip(new RectangleGeometry(new Rect(2, top, Math.Max(0, ActualWidth - 4), Math.Max(0, ActualHeight - top * 2))));
        for (var line = first; line <= last && line < numbers.Count; line++)
        {
            var start = _box.GetCharacterIndexFromLineIndex(line);
            var text = start < 0 ? Rect.Empty : _box.GetRectFromCharacterIndex(start);
            if (text.IsEmpty) continue;
            var current = line == _line;
            if (current)
            {
                drawing.DrawRectangle(_fill, null, new Rect(2, text.Top, Math.Max(0, ActualWidth - 4), text.Height));
                drawing.DrawRectangle(_accent, null, new Rect(2, text.Top, 4, text.Height));
            }
            if (numbers[line] is not { } number) continue;
            var label = new FormattedText($"{number}", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 12,
                current ? _accent : _muted, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            drawing.DrawText(label, new Point(left - 5 - label.Width, text.Top + (text.Height - label.Height) / 2));
        }
        drawing.Pop();
    }
}
