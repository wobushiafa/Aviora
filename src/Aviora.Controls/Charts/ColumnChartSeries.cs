using Avalonia;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>Describes one named column data series in a <see cref="CartesianChart"/> or <see cref="ColumnChart"/>.</summary>
public class ColumnChartSeries : ChartSeries
{
    /// <summary>Defines the <see cref="SelectedBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SelectedBrushProperty =
        AvaloniaProperty.Register<ColumnChartSeries, IBrush?>(nameof(SelectedBrush));

    /// <summary>Defines the <see cref="CornerRadius"/> property.</summary>
    public static readonly StyledProperty<CornerRadius?> CornerRadiusProperty =
        AvaloniaProperty.Register<ColumnChartSeries, CornerRadius?>(nameof(CornerRadius));

    /// <summary>Gets or sets the brush used when a bar in this series is selected.</summary>
    public IBrush? SelectedBrush
    {
        get => GetValue(SelectedBrushProperty);
        set => SetValue(SelectedBrushProperty, value);
    }

    /// <summary>Gets or sets an optional corner radius override for bars in this series.</summary>
    public CornerRadius? CornerRadius
    {
        get => GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }
}
