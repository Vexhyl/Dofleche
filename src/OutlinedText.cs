using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Dofleche;

/// <summary>Texte avec un contour noir net. Une ombre (DropShadowEffect) rendrait le texte lui-même flou.</summary>
public sealed class OutlinedText : FrameworkElement
{
    private const double OutlineWidth = 1.5;

    private static readonly DependencyProperty TextProperty = Register(nameof(Text), "");
    private static readonly DependencyProperty SizeProperty = Register(nameof(Size), 13.0);
    private static readonly DependencyProperty BoldProperty = Register(nameof(Bold), false);
    private static readonly DependencyProperty FillProperty = Register<Brush>(nameof(Fill), Brushes.White);
    private static readonly DependencyProperty OutlinedProperty = Register(nameof(Outlined), false);

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public bool Bold { get => (bool)GetValue(BoldProperty); set => SetValue(BoldProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public bool Outlined { get => (bool)GetValue(OutlinedProperty); set => SetValue(OutlinedProperty, value); }

    private static DependencyProperty Register<T>(string name, T value) =>
        DependencyProperty.Register(name, typeof(T), typeof(OutlinedText), new FrameworkPropertyMetadata(value,
            FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private FormattedText Format(double width)
    {
        var typeface = new Typeface((FontFamily)GetValue(TextElement.FontFamilyProperty), FontStyles.Normal,
            Bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
        var text = new FormattedText(Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, Size, Fill,
            VisualTreeHelper.GetDpi(this).PixelsPerDip) { TextAlignment = TextAlignment.Center };
        if (double.IsFinite(width)) text.MaxTextWidth = Math.Max(1, width);
        return text;
    }

    protected override Size MeasureOverride(Size available)
    {
        var text = Format(available.Width);
        return new Size(Math.Ceiling(text.Width), Math.Ceiling(text.Height));
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var text = Format(ActualWidth);
        if (Outlined)
        {
            var pen = new Pen(Brushes.Black, OutlineWidth * 2) { LineJoin = PenLineJoin.Round };
            drawing.DrawGeometry(null, pen, text.BuildGeometry(new Point()));
        }
        drawing.DrawText(text, new Point());
    }
}
