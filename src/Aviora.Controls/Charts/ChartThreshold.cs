using Avalonia;
using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

/// <summary>
/// Defines which side of a threshold represents increasing severity.
/// </summary>
public enum ThresholdDirection
{
    /// <summary>Higher values match progressively higher thresholds.</summary>
    HigherIsMoreSevere,

    /// <summary>Lower values match progressively lower thresholds.</summary>
    LowerIsMoreSevere,
}

/// <summary>
/// Defines a bindable value boundary, line styling, optional region band, and brush used after that boundary is crossed.
/// </summary>
public class ChartThreshold : StyledElement, IThresholdRule
{
    /// <summary>Defines the <see cref="Value"/> property.</summary>
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<ChartThreshold, double>(nameof(Value), 0.0);

    /// <summary>Defines the <see cref="Brush"/> property.</summary>
    public static readonly StyledProperty<IBrush> BrushProperty =
        AvaloniaProperty.Register<ChartThreshold, IBrush>(nameof(Brush), Brushes.Gray);

    /// <summary>Defines the <see cref="Label"/> property.</summary>
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<ChartThreshold, string?>(nameof(Label));

    /// <summary>Defines the <see cref="LabelBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> LabelBrushProperty =
        AvaloniaProperty.Register<ChartThreshold, IBrush?>(nameof(LabelBrush));

    /// <summary>Defines the <see cref="StrokeThickness"/> property.</summary>
    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<ChartThreshold, double>(nameof(StrokeThickness), 1.2);

    /// <summary>Defines the <see cref="DashArray"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> DashArrayProperty =
        AvaloniaProperty.Register<ChartThreshold, IReadOnlyList<double>?>(nameof(DashArray));

    /// <summary>Defines the <see cref="BandBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BandBrushProperty =
        AvaloniaProperty.Register<ChartThreshold, IBrush?>(nameof(BandBrush));

    /// <summary>Defines the <see cref="BandEndValue"/> property.</summary>
    public static readonly StyledProperty<double> BandEndValueProperty =
        AvaloniaProperty.Register<ChartThreshold, double>(nameof(BandEndValue), double.NaN);

    /// <summary>Defines the <see cref="Direction"/> property.</summary>
    public static readonly StyledProperty<ThresholdDirection?> DirectionProperty =
        AvaloniaProperty.Register<ChartThreshold, ThresholdDirection?>(nameof(Direction));

    /// <summary>Defines the <see cref="IsBand"/> property.</summary>
    public static readonly StyledProperty<bool> IsBandProperty =
        AvaloniaProperty.Register<ChartThreshold, bool>(nameof(IsBand), false);

    /// <summary>Defines the <see cref="YAxisKey"/> property.</summary>
    public static readonly StyledProperty<string?> YAxisKeyProperty =
        AvaloniaProperty.Register<ChartThreshold, string?>(nameof(YAxisKey));

    /// <summary>Gets or sets the numeric boundary.</summary>
    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the brush used for values matching this threshold.</summary>
    public IBrush Brush
    {
        get => GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    /// <summary>Gets or sets an optional semantic name, such as Normal or Danger.</summary>
    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets an optional label brush. The threshold brush is used when omitted.</summary>
    public IBrush? LabelBrush
    {
        get => GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    /// <summary>Gets or sets the stroke thickness of the threshold guide line.</summary>
    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>Gets or sets an optional dash pattern for the threshold guide line.</summary>
    public IReadOnlyList<double>? DashArray
    {
        get => GetValue(DashArrayProperty);
        set => SetValue(DashArrayProperty, value);
    }

    /// <summary>Gets or sets an optional brush used to shade the band starting at <see cref="Value"/>.</summary>
    public IBrush? BandBrush
    {
        get => GetValue(BandBrushProperty);
        set => SetValue(BandBrushProperty, value);
    }

    /// <summary>
    /// Gets or sets an optional upper or lower bound for the shaded band. When <see cref="double.NaN"/>,
    /// the band extends toward the extreme side indicated by <see cref="Direction"/> or the chart's <see cref="ThresholdDirection"/>.
    /// </summary>
    public double BandEndValue
    {
        get => GetValue(BandEndValueProperty);
        set => SetValue(BandEndValueProperty, value);
    }

    /// <summary>Gets or sets an optional direction override for this threshold's shaded band.</summary>
    public ThresholdDirection? Direction
    {
        get => GetValue(DirectionProperty);
        set => SetValue(DirectionProperty, value);
    }

    /// <summary>
    /// Gets or sets whether this threshold shades a region band even when <see cref="BandBrush"/> is omitted
    /// (falling back to <see cref="Brush"/>).
    /// </summary>
    public bool IsBand
    {
        get => GetValue(IsBandProperty);
        set => SetValue(IsBandProperty, value);
    }

    /// <summary>Gets or sets the optional Y-axis key against which this threshold is mapped.</summary>
    public string? YAxisKey
    {
        get => GetValue(YAxisKeyProperty);
        set => SetValue(YAxisKeyProperty, value);
    }
}
