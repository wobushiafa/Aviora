namespace Aviora.Controls;

/// <summary>
/// Specifies how a <see cref="DialGauge"/> colors its ticks.
/// </summary>
public enum DialGaugeTickColorMode
{
    /// <summary>Colors all ticks uniformly with <see cref="GaugeBase.TickBrush"/>.</summary>
    Uniform,

    /// <summary>Colors ticks by low, medium, and high range brushes across the scale.</summary>
    Range,
}
