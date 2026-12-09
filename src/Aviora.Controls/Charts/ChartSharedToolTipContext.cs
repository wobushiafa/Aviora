using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Represents one visible series entry inside a <see cref="ChartSharedToolTipContext"/>.
/// </summary>
public sealed class ChartSharedToolTipItem
{
    /// <summary>Initializes a new <see cref="ChartSharedToolTipItem"/> instance.</summary>
    public ChartSharedToolTipItem(
        int seriesIndex,
        string seriesTitle,
        IBrush brush,
        double value,
        string formattedValue,
        IChartDataPoint dataPoint,
        ChartSeries? series = null)
    {
        SeriesIndex = seriesIndex;
        SeriesTitle = seriesTitle;
        Brush = brush;
        Value = value;
        FormattedValue = formattedValue;
        DataPoint = dataPoint;
        Series = series;
    }

    /// <summary>Gets the zero-based index of the series.</summary>
    public int SeriesIndex { get; }

    /// <summary>Gets the resolved display title of the series.</summary>
    public string SeriesTitle { get; }

    /// <summary>Gets the swatch brush associated with the series.</summary>
    public IBrush Brush { get; }

    /// <summary>Gets the numeric value at the hovered category.</summary>
    public double Value { get; }

    /// <summary>Gets the formatted value text for display.</summary>
    public string FormattedValue { get; }

    /// <summary>Gets the underlying data point for this series at the hovered category.</summary>
    public IChartDataPoint DataPoint { get; }

    /// <summary>Gets the originating <see cref="ChartSeries"/>, if any.</summary>
    public ChartSeries? Series { get; }
}

/// <summary>
/// Describes the aggregated values for all visible series at a hovered category,
/// passed to <see cref="CartesianChart.SharedToolTipTemplate"/> (or <see cref="CartesianChart.ToolTipTemplate"/>)
/// in <see cref="ChartToolTipMode.SharedCategory"/> mode.
/// </summary>
public sealed class ChartSharedToolTipContext
{
    /// <summary>Initializes a new <see cref="ChartSharedToolTipContext"/> instance.</summary>
    public ChartSharedToolTipContext(
        int categoryIndex,
        string? categoryLabel,
        IReadOnlyList<ChartSharedToolTipItem> items)
    {
        CategoryIndex = categoryIndex;
        CategoryLabel = categoryLabel;
        Items = items;
    }

    /// <summary>Gets the zero-based hovered category index.</summary>
    public int CategoryIndex { get; }

    /// <summary>Gets the resolved label of the hovered category.</summary>
    public string? CategoryLabel { get; }

    /// <summary>Gets the ordered series entries at the hovered category.</summary>
    public IReadOnlyList<ChartSharedToolTipItem> Items { get; }
}
