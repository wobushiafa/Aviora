namespace Aviora.Controls;

/// <summary>
/// Defines an extensible data provider for a <see cref="ChartSeries"/>.
/// </summary>
public interface IChartDataSource
{
    /// <summary>Occurs when the underlying data points have changed.</summary>
    event EventHandler? DataChanged;

    /// <summary>Returns the current sequence of data points for the series.</summary>
    IEnumerable<IChartDataPoint> GetDataPoints();
}
