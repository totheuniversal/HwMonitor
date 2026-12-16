using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace HwMonitor.Controls;

/// <summary>Apple-style 270° ring gauge with rounded caps and a smooth animated value.</summary>
public sealed class RingGauge : FrameworkElement
{
    // Must be declared before the DependencyProperty fields that use it (static init order)
    private static readonly Brush DefaultTrack = Frozen(Color.FromArgb(0x22, 0x80, 0x80, 0x80));
    private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(RingGauge), new PropertyMetadata(0.0, OnValueChanged));

    private static readonly DependencyProperty DisplayValueProperty = DependencyProperty.Register(
        "DisplayValue", typeof(double), typeof(RingGauge),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(RingGauge),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(RingGauge),
        new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(RingGauge),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(RingGauge),
        new FrameworkPropertyMetadata(DefaultTrack, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>When true the arc colour goes green → yellow → orange → red with the value (temperatures).</summary>
    public static readonly DependencyProperty HeatColorsProperty = DependencyProperty.Register(
        nameof(HeatColors), typeof(bool), typeof(RingGauge),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public Brush Brush { get => (Brush)GetValue(BrushProperty); set => SetValue(BrushProperty, value); }
    public Brush TrackBrush { get => (Brush)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public bool HeatColors { get => (bool)GetValue(HeatColorsProperty); set => SetValue(HeatColorsProperty, value); }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var anim = new DoubleAnimation((double)e.NewValue, TimeSpan.FromMilliseconds(650))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        ((RingGauge)d).BeginAnimation(DisplayValueProperty, anim);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        double t = Thickness;
        if (size <= t * 2) return;

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        double r = (size - t) / 2;
        const double start = 135, sweep = 270;

        var track = new Pen(TrackBrush, t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, track, Arc(center, r, start, sweep));

        double max = Maximum <= 0 ? 100 : Maximum;
        double frac = Math.Clamp((double)GetValue(DisplayValueProperty) / max, 0, 1);
        if (frac < 0.004) return;

        Brush brush = HeatColors ? new SolidColorBrush(Heat(frac)) : Brush;
        var pen = new Pen(brush, t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, pen, Arc(center, r, start, sweep * frac));
    }

    private static Geometry Arc(Point c, double r, double startDeg, double sweepDeg)
    {
        sweepDeg = Math.Min(sweepDeg, 359.9);
        Point P(double deg)
        {
            double rad = deg * Math.PI / 180;
            return new Point(c.X + r * Math.Cos(rad), c.Y + r * Math.Sin(rad));
        }
        var fig = new PathFigure { StartPoint = P(startDeg), IsClosed = false, IsFilled = false };
        fig.Segments.Add(new ArcSegment(P(startDeg + sweepDeg), new Size(r, r), 0, sweepDeg > 180,
            SweepDirection.Clockwise, true));
        var g = new PathGeometry();
        g.Figures.Add(fig);
        g.Freeze();
        return g;
    }

    // Apple system colours: green, yellow, orange, red
    private static readonly (double At, Color C)[] HeatStops =
    [
        (0.00, Color.FromRgb(0x30, 0xD1, 0x58)),
        (0.55, Color.FromRgb(0x30, 0xD1, 0x58)),
        (0.70, Color.FromRgb(0xFF, 0xD6, 0x0A)),
        (0.82, Color.FromRgb(0xFF, 0x9F, 0x0A)),
        (0.92, Color.FromRgb(0xFF, 0x45, 0x3A)),
        (1.00, Color.FromRgb(0xFF, 0x45, 0x3A)),
    ];

    private static Color Heat(double f)
    {
        for (int i = 1; i < HeatStops.Length; i++)
        {
            if (f <= HeatStops[i].At)
            {
                var (a0, c0) = HeatStops[i - 1];
                var (a1, c1) = HeatStops[i];
                double k = a1 > a0 ? (f - a0) / (a1 - a0) : 0;
                return Color.FromRgb(
                    (byte)(c0.R + (c1.R - c0.R) * k),
                    (byte)(c0.G + (c1.G - c0.G) * k),
                    (byte)(c0.B + (c1.B - c0.B) * k));
            }
        }
        return HeatStops[^1].C;
    }
}
