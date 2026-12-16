using System.Windows;
using System.Windows.Media;

namespace HwMonitor.Controls;

/// <summary>Area chart of recent values (newest on the right), like Activity Monitor's graphs.</summary>
public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Top of the scale. 0 = auto (largest value, at least <see cref="MinScale"/>).</summary>
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(Sparkline),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MinScaleProperty = DependencyProperty.Register(
        nameof(MinScale), typeof(double), typeof(Sparkline),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values { get => (IReadOnlyList<double>?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double MinScale { get => (double)GetValue(MinScaleProperty); set => SetValue(MinScaleProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var v = Values;
        double w = ActualWidth, h = ActualHeight;
        if (v is null || v.Count < 2 || w <= 0 || h <= 0) return;

        double max = Maximum > 0 ? Maximum : Math.Max(MinScale, v.Max());
        double step = w / (v.Count - 1);
        const double pad = 2; // keep the 2px line inside the box
        double Y(double val) => pad + (h - 2 * pad) * (1 - Math.Clamp(val / max, 0, 1));

        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(new Point(0, Y(v[0])), false, false);
            for (int i = 1; i < v.Count; i++) ctx.LineTo(new Point(i * step, Y(v[i])), true, true);
        }
        line.Freeze();

        if (Fill is not null)
        {
            var area = new StreamGeometry();
            using (var ctx = area.Open())
            {
                ctx.BeginFigure(new Point(0, h), true, true);
                for (int i = 0; i < v.Count; i++) ctx.LineTo(new Point(i * step, Y(v[i])), true, true);
                ctx.LineTo(new Point(w, h), true, true);
            }
            area.Freeze();
            dc.DrawGeometry(Fill, null, area);
        }

        dc.DrawGeometry(null, new Pen(Stroke, 2) { LineJoin = PenLineJoin.Round }, line);
    }
}
