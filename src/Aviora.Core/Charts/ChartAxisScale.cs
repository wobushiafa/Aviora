namespace Aviora.Core.Charts;

/// <summary>
/// Describes a normalized numeric axis range and its tick values.
/// </summary>
/// <param name="Minimum">The lower bound of the axis range.</param>
/// <param name="Maximum">The upper bound of the axis range.</param>
/// <param name="Ticks">The ordered tick values along the axis.</param>
public readonly record struct ChartAxisScale(
    double Minimum,
    double Maximum,
    IReadOnlyList<double> Ticks)
{
    /// <summary>Gets the distance between the maximum and minimum values.</summary>
    public double Range => Maximum - Minimum;
}
