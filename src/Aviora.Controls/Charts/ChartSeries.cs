using System.Collections;
using Avalonia;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Provides the unified, composable base class for named data series in a <see cref="CartesianChart"/>.
/// Inherit from <see cref="ChartSeries"/> and override <see cref="RenderSeries"/> and <see cref="HitTestSeries"/>
/// to implement custom series visualizations.
/// </summary>
public abstract class ChartSeries : StyledElement
{
    /// <summary>Defines the <see cref="Title"/> property.</summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<ChartSeries, string?>(nameof(Title));

    /// <summary>Defines the <see cref="ItemsSource"/> property.</summary>
    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<ChartSeries, IEnumerable?>(nameof(ItemsSource));

    /// <summary>Defines the <see cref="Values"/> property.</summary>
    public static readonly StyledProperty<IEnumerable<double>?> ValuesProperty =
        AvaloniaProperty.Register<ChartSeries, IEnumerable<double>?>(nameof(Values));

    /// <summary>Defines the <see cref="DataSource"/> property.</summary>
    public static readonly StyledProperty<IChartDataSource?> DataSourceProperty =
        AvaloniaProperty.Register<ChartSeries, IChartDataSource?>(nameof(DataSource));

    /// <summary>Defines the <see cref="ValueSelector"/> property.</summary>
    public static readonly StyledProperty<Func<object, double>?> ValueSelectorProperty =
        AvaloniaProperty.Register<ChartSeries, Func<object, double>?>(nameof(ValueSelector));

    /// <summary>Defines the <see cref="LabelSelector"/> property.</summary>
    public static readonly StyledProperty<Func<object, string?>?> LabelSelectorProperty =
        AvaloniaProperty.Register<ChartSeries, Func<object, string?>?>(nameof(LabelSelector));

    /// <summary>Defines the <see cref="KeySelector"/> property.</summary>
    public static readonly StyledProperty<Func<object, object?>?> KeySelectorProperty =
        AvaloniaProperty.Register<ChartSeries, Func<object, object?>?>(nameof(KeySelector));

    /// <summary>Defines the <see cref="ToolTipSelector"/> property.</summary>
    public static readonly StyledProperty<Func<object, string?>?> ToolTipSelectorProperty =
        AvaloniaProperty.Register<ChartSeries, Func<object, string?>?>(nameof(ToolTipSelector));

    /// <summary>Defines the <see cref="BrushSelector"/> property.</summary>
    public static readonly StyledProperty<Func<object, IBrush?>?> BrushSelectorProperty =
        AvaloniaProperty.Register<ChartSeries, Func<object, IBrush?>?>(nameof(BrushSelector));

    /// <summary>Defines the <see cref="IsVisible"/> property.</summary>
    public static readonly StyledProperty<bool> IsVisibleProperty =
        AvaloniaProperty.Register<ChartSeries, bool>(nameof(IsVisible), true);

    /// <summary>Defines the <see cref="YAxisKey"/> property.</summary>
    public static readonly StyledProperty<string?> YAxisKeyProperty =
        AvaloniaProperty.Register<ChartSeries, string?>(nameof(YAxisKey));

    /// <summary>Defines the <see cref="Brush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BrushProperty =
        AvaloniaProperty.Register<ChartSeries, IBrush?>(nameof(Brush));

    /// <summary>Gets or sets the name used to identify this series in legends and tooltips.</summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// Gets or sets the data items in this series. Accepts either <see cref="IChartDataPoint"/> items
    /// or arbitrary objects adapted via <see cref="ValueSelector"/>.
    /// </summary>
    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    /// <summary>Gets or sets simple numeric values used when <see cref="DataSource"/> and <see cref="ItemsSource"/> are not set.</summary>
    public IEnumerable<double>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    /// <summary>Gets or sets an extensible <see cref="IChartDataSource"/> supplying points for this series.</summary>
    public IChartDataSource? DataSource
    {
        get => GetValue(DataSourceProperty);
        set => SetValue(DataSourceProperty, value);
    }

    /// <summary>Gets or sets a selector that extracts numeric values from objects in <see cref="ItemsSource"/>.</summary>
    public Func<object, double>? ValueSelector
    {
        get => GetValue(ValueSelectorProperty);
        set => SetValue(ValueSelectorProperty, value);
    }

    /// <summary>Gets or sets an optional selector that extracts category labels from objects in <see cref="ItemsSource"/>.</summary>
    public Func<object, string?>? LabelSelector
    {
        get => GetValue(LabelSelectorProperty);
        set => SetValue(LabelSelectorProperty, value);
    }

    /// <summary>Gets or sets an optional selector that extracts stable keys from objects in <see cref="ItemsSource"/>.</summary>
    public Func<object, object?>? KeySelector
    {
        get => GetValue(KeySelectorProperty);
        set => SetValue(KeySelectorProperty, value);
    }

    /// <summary>Gets or sets an optional selector that extracts tooltip text from objects in <see cref="ItemsSource"/>.</summary>
    public Func<object, string?>? ToolTipSelector
    {
        get => GetValue(ToolTipSelectorProperty);
        set => SetValue(ToolTipSelectorProperty, value);
    }

    /// <summary>Gets or sets an optional selector that extracts per-point brushes from objects in <see cref="ItemsSource"/>.</summary>
    public Func<object, IBrush?>? BrushSelector
    {
        get => GetValue(BrushSelectorProperty);
        set => SetValue(BrushSelectorProperty, value);
    }

    /// <summary>Gets or sets whether this series is visible.</summary>
    public bool IsVisible
    {
        get => GetValue(IsVisibleProperty);
        set => SetValue(IsVisibleProperty, value);
    }

    /// <summary>
    /// Gets or sets the optional key identifying which <see cref="ChartAxis"/> in <see cref="CartesianChart.YAxes"/>
    /// scales this series. <see langword="null"/> binds to the primary Y axis.
    /// </summary>
    public string? YAxisKey
    {
        get => GetValue(YAxisKeyProperty);
        set => SetValue(YAxisKeyProperty, value);
    }

    /// <summary>Gets or sets the primary brush for this series.</summary>
    public IBrush? Brush
    {
        get => GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    /// <summary>Gets the brush shown for this series in legends and shared tooltips.</summary>
    public virtual IBrush? LegendBrush => Brush;

    /// <summary>
    /// Renders a custom series visualization inside the clipped plot region.
    /// </summary>
    /// <param name="context">The Avalonia drawing context.</param>
    /// <param name="plotContext">Plot bounds, active axis scale, and coordinate mapping helpers.</param>
    /// <param name="points">The resolved data points belonging to this series.</param>
    public virtual void RenderSeries(
        DrawingContext context,
        ChartPlotContext plotContext,
        IReadOnlyList<IChartDataPoint> points)
    {
    }

    /// <summary>
    /// Performs hit-testing for a custom series and returns the zero-based point index within <paramref name="points"/>,
    /// or <c>-1</c> if no point was hit.
    /// </summary>
    /// <param name="point">The pointer position in chart coordinates.</param>
    /// <param name="plotContext">Plot bounds, active axis scale, and coordinate mapping helpers.</param>
    /// <param name="points">The resolved data points belonging to this series.</param>
    public virtual int HitTestSeries(
        Point point,
        ChartPlotContext plotContext,
        IReadOnlyList<IChartDataPoint> points) => -1;
}
