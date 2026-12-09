using Avalonia;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Specifies how values are scaled and formatted along a <see cref="ChartAxis"/>.
/// </summary>
public enum ChartAxisScaleMode
{
    /// <summary>Values map linearly between the axis minimum and maximum.</summary>
    Linear,

    /// <summary>Positive values map using base-10 logarithmic coordinates.</summary>
    Logarithmic,

    /// <summary>Points are distributed evenly across discrete categories.</summary>
    Category,

    /// <summary>Values or category keys represent timestamps formatted with <see cref="ChartAxis.DateTimeFormat"/>.</summary>
    DateTime,
}

/// <summary>
/// Specifies which edge of the plot region hosts a <see cref="ChartAxis"/>.
/// </summary>
public enum ChartAxisPosition
{
    /// <summary>Renders the axis along the left edge of the plot.</summary>
    Left,

    /// <summary>Renders the axis along the right edge of the plot.</summary>
    Right,

    /// <summary>Renders the axis along the top edge of the plot.</summary>
    Top,

    /// <summary>Renders the axis along the bottom edge of the plot.</summary>
    Bottom,
}

/// <summary>
/// Configures a composable, data-bindable X or Y axis on a <see cref="CartesianChart"/>.
/// </summary>
public class ChartAxis : StyledElement
{
    /// <summary>Defines the <see cref="Key"/> property.</summary>
    public static readonly StyledProperty<string?> KeyProperty =
        AvaloniaProperty.Register<ChartAxis, string?>(nameof(Key));

    /// <summary>Defines the <see cref="Title"/> property.</summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<ChartAxis, string?>(nameof(Title));

    /// <summary>Defines the <see cref="Minimum"/> property.</summary>
    public static readonly StyledProperty<double> MinimumProperty =
        AvaloniaProperty.Register<ChartAxis, double>(nameof(Minimum), 0.0);

    /// <summary>Defines the <see cref="Maximum"/> property.</summary>
    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<ChartAxis, double>(nameof(Maximum), 100.0);

    /// <summary>Defines the <see cref="AutoRange"/> property.</summary>
    public static readonly StyledProperty<bool> AutoRangeProperty =
        AvaloniaProperty.Register<ChartAxis, bool>(nameof(AutoRange), true);

    /// <summary>Defines the <see cref="IncludeZero"/> property.</summary>
    public static readonly StyledProperty<bool> IncludeZeroProperty =
        AvaloniaProperty.Register<ChartAxis, bool>(nameof(IncludeZero), false);

    /// <summary>Defines the <see cref="ScaleMode"/> property.</summary>
    public static readonly StyledProperty<ChartAxisScaleMode> ScaleModeProperty =
        AvaloniaProperty.Register<ChartAxis, ChartAxisScaleMode>(nameof(ScaleMode), ChartAxisScaleMode.Linear);

    /// <summary>Defines the <see cref="Position"/> property.</summary>
    public static readonly StyledProperty<ChartAxisPosition> PositionProperty =
        AvaloniaProperty.Register<ChartAxis, ChartAxisPosition>(nameof(Position), ChartAxisPosition.Left);

    /// <summary>Defines the <see cref="LabelFormatter"/> property.</summary>
    public static readonly StyledProperty<Func<double, string>?> LabelFormatterProperty =
        AvaloniaProperty.Register<ChartAxis, Func<double, string>?>(nameof(LabelFormatter));

    /// <summary>Defines the <see cref="LabelRotation"/> property.</summary>
    public static readonly StyledProperty<double> LabelRotationProperty =
        AvaloniaProperty.Register<ChartAxis, double>(nameof(LabelRotation), 0.0, validate: double.IsFinite);

    /// <summary>Defines the <see cref="ShowTicks"/> property.</summary>
    public static readonly StyledProperty<bool> ShowTicksProperty =
        AvaloniaProperty.Register<ChartAxis, bool>(nameof(ShowTicks), true);

    /// <summary>Defines the <see cref="ShowMinorGridLines"/> property.</summary>
    public static readonly StyledProperty<bool> ShowMinorGridLinesProperty =
        AvaloniaProperty.Register<ChartAxis, bool>(nameof(ShowMinorGridLines), false);

    /// <summary>Defines the <see cref="IsInverted"/> property.</summary>
    public static readonly StyledProperty<bool> IsInvertedProperty =
        AvaloniaProperty.Register<ChartAxis, bool>(nameof(IsInverted), false);

    /// <summary>Defines the <see cref="IsVisible"/> property.</summary>
    public static readonly StyledProperty<bool> IsVisibleProperty =
        AvaloniaProperty.Register<ChartAxis, bool>(nameof(IsVisible), true);

    /// <summary>Defines the <see cref="TickCount"/> property.</summary>
    public static readonly StyledProperty<int> TickCountProperty =
        AvaloniaProperty.Register<ChartAxis, int>(nameof(TickCount), 5, validate: value => value > 0);

    /// <summary>Defines the <see cref="AxisLineBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> AxisLineBrushProperty =
        AvaloniaProperty.Register<ChartAxis, IBrush?>(nameof(AxisLineBrush));

    /// <summary>Defines the <see cref="LabelBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> LabelBrushProperty =
        AvaloniaProperty.Register<ChartAxis, IBrush?>(nameof(LabelBrush));

    /// <summary>Defines the <see cref="GridLineBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> GridLineBrushProperty =
        AvaloniaProperty.Register<ChartAxis, IBrush?>(nameof(GridLineBrush));

    /// <summary>Defines the <see cref="DateTimeFormat"/> property.</summary>
    public static readonly StyledProperty<string?> DateTimeFormatProperty =
        AvaloniaProperty.Register<ChartAxis, string?>(nameof(DateTimeFormat));

    /// <summary>Gets or sets the optional key referenced by <see cref="ChartSeries.YAxisKey"/>.</summary>
    public string? Key
    {
        get => GetValue(KeyProperty);
        set => SetValue(KeyProperty, value);
    }

    /// <summary>Gets or sets the optional title rendered alongside the axis.</summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the manual minimum value used when <see cref="AutoRange"/> is <see langword="false"/>.</summary>
    public double Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    /// <summary>Gets or sets the manual maximum value used when <see cref="AutoRange"/> is <see langword="false"/>.</summary>
    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Gets or sets whether the axis range is automatically computed from bound series values.</summary>
    public bool AutoRange
    {
        get => GetValue(AutoRangeProperty);
        set => SetValue(AutoRangeProperty, value);
    }

    /// <summary>Gets or sets whether automatic ranging always includes zero.</summary>
    public bool IncludeZero
    {
        get => GetValue(IncludeZeroProperty);
        set => SetValue(IncludeZeroProperty, value);
    }

    /// <summary>Gets or sets the scaling and formatting mode for this axis.</summary>
    public ChartAxisScaleMode ScaleMode
    {
        get => GetValue(ScaleModeProperty);
        set => SetValue(ScaleModeProperty, value);
    }

    /// <summary>Gets or sets the plot edge where this axis is rendered.</summary>
    public ChartAxisPosition Position
    {
        get => GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <summary>Gets or sets an optional custom formatter for numeric axis tick labels.</summary>
    public Func<double, string>? LabelFormatter
    {
        get => GetValue(LabelFormatterProperty);
        set => SetValue(LabelFormatterProperty, value);
    }

    /// <summary>Gets or sets the rotation angle in degrees applied when drawing tick labels.</summary>
    public double LabelRotation
    {
        get => GetValue(LabelRotationProperty);
        set => SetValue(LabelRotationProperty, value);
    }

    /// <summary>Gets or sets whether short tick marks are drawn along the axis line.</summary>
    public bool ShowTicks
    {
        get => GetValue(ShowTicksProperty);
        set => SetValue(ShowTicksProperty, value);
    }

    /// <summary>Gets or sets whether subtle minor grid lines are drawn between major ticks.</summary>
    public bool ShowMinorGridLines
    {
        get => GetValue(ShowMinorGridLinesProperty);
        set => SetValue(ShowMinorGridLinesProperty, value);
    }

    /// <summary>Gets or sets whether the axis direction is inverted.</summary>
    public bool IsInverted
    {
        get => GetValue(IsInvertedProperty);
        set => SetValue(IsInvertedProperty, value);
    }

    /// <summary>Gets or sets whether this axis is rendered and reserves layout space.</summary>
    public bool IsVisible
    {
        get => GetValue(IsVisibleProperty);
        set => SetValue(IsVisibleProperty, value);
    }

    /// <summary>Gets or sets the desired number of major ticks on this axis.</summary>
    public int TickCount
    {
        get => GetValue(TickCountProperty);
        set => SetValue(TickCountProperty, value);
    }

    /// <summary>Gets or sets an optional brush override for the axis line and ticks.</summary>
    public IBrush? AxisLineBrush
    {
        get => GetValue(AxisLineBrushProperty);
        set => SetValue(AxisLineBrushProperty, value);
    }

    /// <summary>Gets or sets an optional brush override for axis labels and title.</summary>
    public IBrush? LabelBrush
    {
        get => GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    /// <summary>Gets or sets an optional brush override for grid lines associated with this axis.</summary>
    public IBrush? GridLineBrush
    {
        get => GetValue(GridLineBrushProperty);
        set => SetValue(GridLineBrushProperty, value);
    }

    /// <summary>
    /// Gets or sets the date/time format string (such as <c>"MM-dd"</c> or <c>"HH:mm"</c>) used when
    /// <see cref="ScaleMode"/> is <see cref="ChartAxisScaleMode.DateTime"/> and <see cref="LabelFormatter"/> is not set.
    /// </summary>
    public string? DateTimeFormat
    {
        get => GetValue(DateTimeFormatProperty);
        set => SetValue(DateTimeFormatProperty, value);
    }
}
