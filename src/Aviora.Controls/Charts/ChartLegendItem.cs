using System.ComponentModel;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Represents one legend entry supplied as the data context to <see cref="CartesianChart.LegendItemTemplate"/>.
/// </summary>
public sealed class ChartLegendItem : INotifyPropertyChanged
{
    private bool _isVisible;

    /// <summary>Initializes a new <see cref="ChartLegendItem"/> instance.</summary>
    public ChartLegendItem(
        int seriesIndex,
        string title,
        IBrush brush,
        bool isVisible,
        ChartSeries? series)
    {
        SeriesIndex = seriesIndex;
        Title = title;
        Brush = brush;
        _isVisible = isVisible;
        Series = series;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets the zero-based series index.</summary>
    public int SeriesIndex { get; }

    /// <summary>Gets the resolved series title.</summary>
    public string Title { get; }

    /// <summary>Gets the swatch brush for this series.</summary>
    public IBrush Brush { get; }

    /// <summary>Gets or sets whether the associated series is currently visible.</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible == value)
            {
                return;
            }

            _isVisible = value;
            if (Series != null && Series.IsVisible != value)
            {
                Series.SetCurrentValue(ChartSeries.IsVisibleProperty, value);
            }

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
        }
    }

    /// <summary>Gets the associated <see cref="ChartSeries"/>, if any.</summary>
    public ChartSeries? Series { get; }
}
