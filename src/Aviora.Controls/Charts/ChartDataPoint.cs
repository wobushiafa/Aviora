using Avalonia.Media;
using Aviora.Core.Charts;

namespace Aviora.Controls;

/// <summary>
/// Describes the minimum data contract required by a chart.
/// </summary>
public interface IChartDataPoint : IChartPoint
{
    /// <summary>Gets a stable identifier for the data point.</summary>
    new object? Key { get; }

    /// <summary>Gets the category label shown on the horizontal axis.</summary>
    new string? Label { get; }

    /// <summary>Gets the numeric value represented by the data point.</summary>
    new double Value { get; }

    /// <summary>Gets an optional per-point brush.</summary>
    IBrush? Brush { get; }

    /// <summary>Gets an optional full-height background brush for this column.</summary>
    IBrush? ColumnBackgroundBrush => null;

    /// <summary>Gets optional text shown by the default Tooltip.</summary>
    new string? ToolTip { get; }
}

/// <summary>
/// Default observable data point implementation for chart bindings.
/// Mutating properties raises <see cref="System.ComponentModel.INotifyPropertyChanged.PropertyChanged"/>
/// so attached charts automatically refresh.
/// </summary>
public class ChartDataPoint : ChartPoint, IChartDataPoint
{
    private IBrush? _brush;
    private IBrush? _columnBackgroundBrush;
    private bool _isSelected;
    private object? _tag;

    /// <inheritdoc />
    public virtual IBrush? Brush
    {
        get => _brush;
        set => SetField(ref _brush, value);
    }

    /// <inheritdoc />
    public virtual IBrush? ColumnBackgroundBrush
    {
        get => _columnBackgroundBrush;
        set => SetField(ref _columnBackgroundBrush, value);
    }

    /// <summary>Gets or sets whether this data point is marked as selected.</summary>
    public virtual bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }

    /// <summary>Gets or sets arbitrary application metadata associated with this data point.</summary>
    public virtual object? Tag
    {
        get => _tag;
        set => SetField(ref _tag, value);
    }
}
