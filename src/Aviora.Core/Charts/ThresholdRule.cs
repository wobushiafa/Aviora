namespace Aviora.Core.Charts;

/// <summary>
/// Defines a framework-independent value boundary with an optional semantic label.
/// </summary>
public interface IThresholdRule
{
    /// <summary>Gets the numeric boundary.</summary>
    double Value { get; }

    /// <summary>Gets an optional semantic label for the boundary.</summary>
    string? Label { get; }
}

/// <summary>
/// Default framework-independent implementation of <see cref="IThresholdRule"/>.
/// </summary>
public class ThresholdRule : IThresholdRule
{
    /// <inheritdoc />
    public virtual double Value { get; init; }

    /// <inheritdoc />
    public virtual string? Label { get; init; }
}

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
