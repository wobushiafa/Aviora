using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace Aviora.Controls;

internal static class ChartDataPipeline
{
    internal sealed class SeriesDataPoint : IChartDataPoint
    {
        private readonly IChartDataPoint _inner;
        private readonly LineChartSeries? _lineSeries;
        private readonly ColumnChartSeries? _columnSeries;
        private readonly IBrush? _lineBrush;
        private readonly IBrush? _areaFillBrush;
        private readonly IBrush? _pointBrush;
        private readonly IBrush? _selectedBrush;

        public SeriesDataPoint(
            IChartDataPoint inner,
            int seriesIndex,
            int pointIndex,
            LineChartSeries series)
        {
            _inner = inner;
            SeriesIndex = seriesIndex;
            PointIndex = pointIndex;
            _lineSeries = series;
        }

        public SeriesDataPoint(
            IChartDataPoint inner,
            int seriesIndex,
            int pointIndex,
            ColumnChartSeries series)
        {
            _inner = inner;
            SeriesIndex = seriesIndex;
            PointIndex = pointIndex;
            _columnSeries = series;
        }

        public SeriesDataPoint(
            IChartDataPoint inner,
            int seriesIndex,
            int pointIndex,
            IBrush? lineBrush,
            IBrush? areaFillBrush,
            IBrush? pointBrush,
            IBrush? selectedBrush = null)
        {
            _inner = inner;
            SeriesIndex = seriesIndex;
            PointIndex = pointIndex;
            _lineBrush = lineBrush;
            _areaFillBrush = areaFillBrush;
            _pointBrush = pointBrush;
            _selectedBrush = selectedBrush;
        }

        public int SeriesIndex { get; }
        public int PointIndex { get; }
        public IChartDataPoint Source => _inner;
        public LineChartSeries? LineSeries => _lineSeries;
        public ColumnChartSeries? ColumnSeries => _columnSeries;
        public IBrush? LineBrush => _lineSeries != null
            ? _lineSeries.LineBrush
            : _columnSeries != null
                ? _columnSeries.Brush
                : _lineBrush;
        public IBrush? AreaFillBrush => _lineSeries != null ? _lineSeries.AreaFillBrush : _areaFillBrush;
        public IBrush? PointBrush => _lineSeries != null ? _lineSeries.PointBrush : _pointBrush;
        public IBrush? SelectedBrush => _columnSeries != null ? _columnSeries.SelectedBrush : _selectedBrush;
        public object? Key => _inner.Key;
        public string? Label => _inner.Label;
        public double Value => _inner.Value;
        public IBrush? Brush => _inner.Brush;
        public IBrush? ColumnBackgroundBrush => _inner.ColumnBackgroundBrush;
        public string? ToolTip => _inner.ToolTip;
    }

    internal sealed class AdaptedDataPoint : IChartDataPoint
    {
        public AdaptedDataPoint(
            object source,
            object? key,
            string? label,
            double value,
            string? toolTip,
            IBrush? brush)
        {
            Source = source;
            Key = key;
            Label = label;
            Value = value;
            ToolTip = toolTip;
            Brush = brush;
        }

        public object Source { get; }
        public object? Key { get; }
        public string? Label { get; }
        public double Value { get; }
        public IBrush? Brush { get; }
        public IBrush? ColumnBackgroundBrush => null;
        public string? ToolTip { get; }
    }

    internal sealed record ChartSeriesMeta(
        int SeriesIndex,
        string Title,
        IBrush Brush,
        bool IsVisible,
        AvaloniaObject? SeriesObject,
        LineChartSeries? LineSeries = null,
        ColumnChartSeries? ColumnSeries = null);

    public static List<IChartDataPoint> BuildSeriesItems(IEnumerable<LineChartSeries> series)
    {
        var result = new List<IChartDataPoint>();
        int seriesIndex = 0;
        foreach (LineChartSeries? definition in series)
        {
            if (definition == null)
            {
                seriesIndex++;
                continue;
            }

            if (definition.IsVisible)
            {
                int pointIndex = 0;
                foreach (IChartDataPoint item in BuildItems(definition.ItemsSource, definition.Values, null, null))
                {
                    result.Add(new SeriesDataPoint(
                        item,
                        seriesIndex,
                        pointIndex,
                        definition));
                    pointIndex++;
                }
            }

            seriesIndex++;
        }

        return result;
    }

    public static List<IChartDataPoint> BuildColumnSeriesItems(IEnumerable<ColumnChartSeries> series)
    {
        var result = new List<IChartDataPoint>();
        int seriesIndex = 0;
        foreach (ColumnChartSeries? definition in series)
        {
            if (definition == null)
            {
                seriesIndex++;
                continue;
            }

            if (definition.IsVisible)
            {
                int pointIndex = 0;
                foreach (IChartDataPoint item in BuildItems(definition.ItemsSource, definition.Values, null, null))
                {
                    result.Add(new SeriesDataPoint(
                        item,
                        seriesIndex,
                        pointIndex,
                        definition));
                    pointIndex++;
                }
            }

            seriesIndex++;
        }

        return result;
    }

    public static List<IChartDataPoint> BuildItems(
        IEnumerable<IChartDataPoint>? itemsSource,
        IEnumerable<double>? values,
        IEnumerable<string>? labelSource,
        string? fallbackLabels) =>
        BuildItems(
            itemsSource,
            dataSource: null,
            valueSelector: null,
            labelSelector: null,
            keySelector: null,
            toolTipSelector: null,
            brushSelector: null,
            values,
            labelSource,
            fallbackLabels);

    public static List<IChartDataPoint> BuildItems(
        IEnumerable<IChartDataPoint>? itemsSource,
        IEnumerable? dataSource,
        Func<object, double>? valueSelector,
        Func<object, string?>? labelSelector,
        Func<object, object?>? keySelector,
        Func<object, string?>? toolTipSelector,
        Func<object, IBrush?>? brushSelector,
        IEnumerable<double>? values,
        IEnumerable<string>? labelSource,
        string? fallbackLabels)
    {
        if (itemsSource != null)
        {
            if (itemsSource is ICollection<IChartDataPoint> col)
            {
                var list = new List<IChartDataPoint>(col.Count);
                foreach (IChartDataPoint item in col)
                {
                    if (item != null)
                    {
                        list.Add(item);
                    }
                }

                return list;
            }

            return itemsSource.Where(item => item != null).ToList();
        }

        if (dataSource != null && valueSelector != null)
        {
            List<string> labelsFallback = ResolveLabels(labelSource, fallbackLabels);
            var adapted = new List<IChartDataPoint>();
            int index = 0;
            foreach (object? entry in dataSource)
            {
                if (entry == null)
                {
                    continue;
                }

                string? label = labelSelector?.Invoke(entry);
                if (string.IsNullOrWhiteSpace(label))
                {
                    label = index < labelsFallback.Count && !string.IsNullOrWhiteSpace(labelsFallback[index])
                        ? labelsFallback[index]
                        : (index + 1).ToString(CultureInfo.InvariantCulture);
                }

                adapted.Add(new AdaptedDataPoint(
                    entry,
                    keySelector != null ? keySelector(entry) : entry,
                    label,
                    valueSelector(entry),
                    toolTipSelector?.Invoke(entry),
                    brushSelector?.Invoke(entry)));
                index++;
            }

            return adapted;
        }

        List<double> materializedValues = values?.ToList() ?? [];
        List<string> labels = ResolveLabels(labelSource, fallbackLabels);
        bool labelsMapOneToOne = labels.Count == materializedValues.Count;
        var items = new List<IChartDataPoint>(materializedValues.Count);
        for (int index = 0; index < materializedValues.Count; index++)
        {
            string label = labelsMapOneToOne && !string.IsNullOrWhiteSpace(labels[index])
                ? labels[index]
                : (index + 1).ToString(CultureInfo.InvariantCulture);
            items.Add(new ChartDataPoint
            {
                Key = index,
                Label = label,
                Value = materializedValues[index],
            });
        }

        return items;
    }

    public static List<string> ResolveLabels(IEnumerable<string>? source, string? fallback)
    {
        if (source != null)
        {
            return source.ToList();
        }

        return string.IsNullOrWhiteSpace(fallback)
            ? []
            : fallback.Split(',', StringSplitOptions.TrimEntries).ToList();
    }

    public static List<double> GetFiniteValues(IEnumerable<IChartDataPoint> items)
    {
        var list = items is ICollection<IChartDataPoint> col
            ? new List<double>(col.Count)
            : new List<double>();
        foreach (IChartDataPoint item in items)
        {
            list.Add(double.IsFinite(item.Value) ? item.Value : 0);
        }

        return list;
    }

    public static bool TryApplyIncrementalSingleSeries(
        List<IChartDataPoint> currentItems,
        object? sender,
        ChartDataObserver.CollectionChangeInfo change,
        IEnumerable<IChartDataPoint>? itemsSource,
        IEnumerable? dataSource,
        Func<object, double>? valueSelector,
        Func<object, string?>? labelSelector,
        Func<object, object?>? keySelector,
        Func<object, string?>? toolTipSelector,
        Func<object, IBrush?>? brushSelector,
        IEnumerable<double>? values,
        IEnumerable<string>? labelSource,
        string? fallbackLabels)
    {
        if (!change.IsIncremental || sender is not ICollection collection)
        {
            return false;
        }

        if (itemsSource != null)
        {
            return ReferenceEquals(sender, itemsSource) &&
                   TryApplyIncrementalItemsSource(currentItems, collection.Count, change);
        }

        if (dataSource != null && valueSelector != null)
        {
            return ReferenceEquals(sender, dataSource) &&
                   TryApplyIncrementalDataSource(
                       currentItems,
                       collection.Count,
                       change,
                       valueSelector,
                       labelSelector,
                       keySelector,
                       toolTipSelector,
                       brushSelector,
                       labelSource,
                       fallbackLabels);
        }

        if (values != null)
        {
            return ReferenceEquals(sender, values) &&
                   TryApplyIncrementalValues(
                       currentItems,
                       collection.Count,
                       change,
                       labelSource,
                       fallbackLabels);
        }

        return false;
    }

    public static bool TryApplyIncrementalLineSeries(
        List<IChartDataPoint> currentItems,
        IEnumerable<LineChartSeries>? series,
        object? sender,
        ChartDataObserver.CollectionChangeInfo change)
    {
        if (series == null || !change.IsIncremental || sender is not ICollection collection)
        {
            return false;
        }

        int targetSeriesIndex = -1;
        LineChartSeries? targetSeries = null;
        bool isItemsSource = false;
        int index = 0;

        foreach (LineChartSeries? definition in series)
        {
            if (definition != null && definition.IsVisible)
            {
                bool matchedItems = definition.ItemsSource != null && ReferenceEquals(sender, definition.ItemsSource);
                bool matchedValues = definition.ItemsSource == null && definition.Values != null && ReferenceEquals(sender, definition.Values);
                if (matchedItems || matchedValues)
                {
                    if (targetSeries != null)
                    {
                        return false;
                    }

                    targetSeries = definition;
                    targetSeriesIndex = index;
                    isItemsSource = matchedItems;
                }
            }

            index++;
        }

        if (targetSeries == null)
        {
            return false;
        }

        return TryApplyIncrementalSeriesSlice(
            currentItems,
            targetSeriesIndex,
            collection.Count,
            change,
            isItemsSource,
            (item, pointIdx) => new SeriesDataPoint(item, targetSeriesIndex, pointIdx, targetSeries));
    }

    public static bool TryApplyIncrementalColumnSeries(
        List<IChartDataPoint> currentItems,
        IEnumerable<ColumnChartSeries>? series,
        object? sender,
        ChartDataObserver.CollectionChangeInfo change)
    {
        if (series == null || !change.IsIncremental || sender is not ICollection collection)
        {
            return false;
        }

        int targetSeriesIndex = -1;
        ColumnChartSeries? targetSeries = null;
        bool isItemsSource = false;
        int index = 0;

        foreach (ColumnChartSeries? definition in series)
        {
            if (definition != null && definition.IsVisible)
            {
                bool matchedItems = definition.ItemsSource != null && ReferenceEquals(sender, definition.ItemsSource);
                bool matchedValues = definition.ItemsSource == null && definition.Values != null && ReferenceEquals(sender, definition.Values);
                if (matchedItems || matchedValues)
                {
                    if (targetSeries != null)
                    {
                        return false;
                    }

                    targetSeries = definition;
                    targetSeriesIndex = index;
                    isItemsSource = matchedItems;
                }
            }

            index++;
        }

        if (targetSeries == null)
        {
            return false;
        }

        return TryApplyIncrementalSeriesSlice(
            currentItems,
            targetSeriesIndex,
            collection.Count,
            change,
            isItemsSource,
            (item, pointIdx) => new SeriesDataPoint(item, targetSeriesIndex, pointIdx, targetSeries));
    }

    private static bool TryApplyIncrementalItemsSource(
        List<IChartDataPoint> currentItems,
        int sourceCount,
        ChartDataObserver.CollectionChangeInfo change)
    {
        switch (change.Action)
        {
            case NotifyCollectionChangedAction.Add:
                if (change.NewItems is not { Length: > 0 } newItems ||
                    change.NewStartingIndex < 0 ||
                    change.NewStartingIndex > currentItems.Count ||
                    currentItems.Count + newItems.Length != sourceCount)
                {
                    return false;
                }

                for (int i = 0; i < newItems.Length; i++)
                {
                    if (newItems[i] is not IChartDataPoint)
                    {
                        return false;
                    }
                }

                if (change.NewStartingIndex == currentItems.Count)
                {
                    for (int i = 0; i < newItems.Length; i++)
                    {
                        currentItems.Add((IChartDataPoint)newItems[i]!);
                    }
                }
                else
                {
                    for (int i = 0; i < newItems.Length; i++)
                    {
                        currentItems.Insert(change.NewStartingIndex + i, (IChartDataPoint)newItems[i]!);
                    }
                }

                return true;

            case NotifyCollectionChangedAction.Remove:
                if (change.OldItems is not { Length: > 0 } oldItems ||
                    change.OldStartingIndex < 0 ||
                    change.OldStartingIndex + oldItems.Length > currentItems.Count ||
                    currentItems.Count - oldItems.Length != sourceCount)
                {
                    return false;
                }

                for (int i = 0; i < oldItems.Length; i++)
                {
                    if (oldItems[i] is not IChartDataPoint)
                    {
                        return false;
                    }
                }

                currentItems.RemoveRange(change.OldStartingIndex, oldItems.Length);
                return true;

            case NotifyCollectionChangedAction.Replace:
                if (change.NewItems is not { Length: > 0 } replaceNew ||
                    change.OldItems is not { Length: > 0 } replaceOld ||
                    replaceNew.Length != replaceOld.Length ||
                    currentItems.Count != sourceCount)
                {
                    return false;
                }

                int startIndex = change.NewStartingIndex >= 0 ? change.NewStartingIndex : change.OldStartingIndex;
                if (startIndex < 0 || startIndex + replaceNew.Length > currentItems.Count)
                {
                    return false;
                }

                for (int i = 0; i < replaceNew.Length; i++)
                {
                    if (replaceOld[i] is not IChartDataPoint || replaceNew[i] is not IChartDataPoint)
                    {
                        return false;
                    }
                }

                for (int i = 0; i < replaceNew.Length; i++)
                {
                    currentItems[startIndex + i] = (IChartDataPoint)replaceNew[i]!;
                }

                return true;

            default:
                return false;
        }
    }

    private static bool TryApplyIncrementalDataSource(
        List<IChartDataPoint> currentItems,
        int sourceCount,
        ChartDataObserver.CollectionChangeInfo change,
        Func<object, double> valueSelector,
        Func<object, string?>? labelSelector,
        Func<object, object?>? keySelector,
        Func<object, string?>? toolTipSelector,
        Func<object, IBrush?>? brushSelector,
        IEnumerable<string>? labelSource,
        string? fallbackLabels)
    {
        switch (change.Action)
        {
            case NotifyCollectionChangedAction.Add:
                if (change.NewItems is not { Length: > 0 } newItems ||
                    change.NewStartingIndex < 0 ||
                    change.NewStartingIndex > currentItems.Count ||
                    currentItems.Count + newItems.Length != sourceCount)
                {
                    return false;
                }

                if (change.NewStartingIndex < currentItems.Count && labelSelector == null)
                {
                    return false;
                }

                for (int i = 0; i < newItems.Length; i++)
                {
                    if (newItems[i] == null)
                    {
                        return false;
                    }
                }

                List<string>? labelsFallback = null;
                for (int i = 0; i < newItems.Length; i++)
                {
                    int targetIndex = change.NewStartingIndex + i;
                    AdaptedDataPoint adapted = AdaptEntry(
                        newItems[i]!,
                        targetIndex,
                        valueSelector,
                        labelSelector,
                        keySelector,
                        toolTipSelector,
                        brushSelector,
                        ref labelsFallback,
                        labelSource,
                        fallbackLabels);
                    if (targetIndex == currentItems.Count)
                    {
                        currentItems.Add(adapted);
                    }
                    else
                    {
                        currentItems.Insert(targetIndex, adapted);
                    }
                }

                return true;

            case NotifyCollectionChangedAction.Remove:
                if (change.OldItems is not { Length: > 0 } oldItems ||
                    change.OldStartingIndex < 0 ||
                    change.OldStartingIndex + oldItems.Length > currentItems.Count ||
                    currentItems.Count - oldItems.Length != sourceCount)
                {
                    return false;
                }

                if (change.OldStartingIndex + oldItems.Length < currentItems.Count && labelSelector == null)
                {
                    return false;
                }

                for (int i = 0; i < oldItems.Length; i++)
                {
                    if (oldItems[i] == null)
                    {
                        return false;
                    }
                }

                currentItems.RemoveRange(change.OldStartingIndex, oldItems.Length);
                return true;

            case NotifyCollectionChangedAction.Replace:
                if (change.NewItems is not { Length: > 0 } replaceNew ||
                    change.OldItems is not { Length: > 0 } replaceOld ||
                    replaceNew.Length != replaceOld.Length ||
                    currentItems.Count != sourceCount)
                {
                    return false;
                }

                int startIndex = change.NewStartingIndex >= 0 ? change.NewStartingIndex : change.OldStartingIndex;
                if (startIndex < 0 || startIndex + replaceNew.Length > currentItems.Count)
                {
                    return false;
                }

                for (int i = 0; i < replaceNew.Length; i++)
                {
                    if (replaceOld[i] == null || replaceNew[i] == null)
                    {
                        return false;
                    }
                }

                List<string>? replaceFallback = null;
                for (int i = 0; i < replaceNew.Length; i++)
                {
                    currentItems[startIndex + i] = AdaptEntry(
                        replaceNew[i]!,
                        startIndex + i,
                        valueSelector,
                        labelSelector,
                        keySelector,
                        toolTipSelector,
                        brushSelector,
                        ref replaceFallback,
                        labelSource,
                        fallbackLabels);
                }

                return true;

            default:
                return false;
        }
    }

    private static bool TryApplyIncrementalValues(
        List<IChartDataPoint> currentItems,
        int sourceCount,
        ChartDataObserver.CollectionChangeInfo change,
        IEnumerable<string>? labelSource,
        string? fallbackLabels)
    {
        bool hasExternalLabels = labelSource != null || !string.IsNullOrWhiteSpace(fallbackLabels);

        switch (change.Action)
        {
            case NotifyCollectionChangedAction.Add:
                if (hasExternalLabels ||
                    change.NewItems is not { Length: > 0 } newItems ||
                    change.NewStartingIndex != currentItems.Count ||
                    currentItems.Count + newItems.Length != sourceCount)
                {
                    return false;
                }

                for (int i = 0; i < newItems.Length; i++)
                {
                    if (newItems[i] is not double)
                    {
                        return false;
                    }
                }

                for (int i = 0; i < newItems.Length; i++)
                {
                    int idx = currentItems.Count;
                    currentItems.Add(new ChartDataPoint
                    {
                        Key = idx,
                        Label = (idx + 1).ToString(CultureInfo.InvariantCulture),
                        Value = (double)newItems[i]!,
                    });
                }

                return true;

            case NotifyCollectionChangedAction.Remove:
                if (hasExternalLabels ||
                    change.OldItems is not { Length: > 0 } oldItems ||
                    change.OldStartingIndex < 0 ||
                    change.OldStartingIndex + oldItems.Length != currentItems.Count ||
                    currentItems.Count - oldItems.Length != sourceCount)
                {
                    return false;
                }

                currentItems.RemoveRange(change.OldStartingIndex, oldItems.Length);
                return true;

            case NotifyCollectionChangedAction.Replace:
                if (change.NewItems is not { Length: > 0 } replaceNew ||
                    change.OldItems is not { Length: > 0 } replaceOld ||
                    replaceNew.Length != replaceOld.Length ||
                    currentItems.Count != sourceCount)
                {
                    return false;
                }

                int startIndex = change.NewStartingIndex >= 0 ? change.NewStartingIndex : change.OldStartingIndex;
                if (startIndex < 0 || startIndex + replaceNew.Length > currentItems.Count)
                {
                    return false;
                }

                for (int i = 0; i < replaceNew.Length; i++)
                {
                    if (replaceNew[i] is not double)
                    {
                        return false;
                    }
                }

                for (int i = 0; i < replaceNew.Length; i++)
                {
                    IChartDataPoint existing = currentItems[startIndex + i];
                    currentItems[startIndex + i] = new ChartDataPoint
                    {
                        Key = existing.Key,
                        Label = existing.Label,
                        Value = (double)replaceNew[i]!,
                    };
                }

                return true;

            default:
                return false;
        }
    }

    private static bool TryApplyIncrementalSeriesSlice(
        List<IChartDataPoint> currentItems,
        int targetSeriesIndex,
        int sourceCount,
        ChartDataObserver.CollectionChangeInfo change,
        bool isItemsSource,
        Func<IChartDataPoint, int, SeriesDataPoint> wrap)
    {
        int sliceStart = -1;
        int sliceEnd = -1;
        int insertAtIfEmpty = currentItems.Count;

        for (int i = 0; i < currentItems.Count; i++)
        {
            if (currentItems[i] is not SeriesDataPoint s)
            {
                return false;
            }

            if (s.SeriesIndex == targetSeriesIndex)
            {
                if (sliceStart < 0)
                {
                    sliceStart = i;
                }

                sliceEnd = i + 1;
            }
            else if (s.SeriesIndex > targetSeriesIndex && sliceStart < 0)
            {
                insertAtIfEmpty = i;
                break;
            }
        }

        if (sliceStart < 0)
        {
            sliceStart = insertAtIfEmpty;
            sliceEnd = insertAtIfEmpty;
        }

        int seriesCount = sliceEnd - sliceStart;

        switch (change.Action)
        {
            case NotifyCollectionChangedAction.Add:
                if (change.NewItems is not { Length: > 0 } newItems ||
                    change.NewStartingIndex != seriesCount ||
                    seriesCount + newItems.Length != sourceCount)
                {
                    return false;
                }

                for (int i = 0; i < newItems.Length; i++)
                {
                    if (isItemsSource ? newItems[i] is not IChartDataPoint : newItems[i] is not double)
                    {
                        return false;
                    }
                }

                for (int i = 0; i < newItems.Length; i++)
                {
                    int pointIdx = seriesCount + i;
                    IChartDataPoint inner = isItemsSource
                        ? (IChartDataPoint)newItems[i]!
                        : new ChartDataPoint
                        {
                            Key = pointIdx,
                            Label = (pointIdx + 1).ToString(CultureInfo.InvariantCulture),
                            Value = (double)newItems[i]!,
                        };
                    currentItems.Insert(sliceEnd + i, wrap(inner, pointIdx));
                }

                return true;

            case NotifyCollectionChangedAction.Remove:
                if (change.OldItems is not { Length: > 0 } oldItems ||
                    change.OldStartingIndex < 0 ||
                    change.OldStartingIndex + oldItems.Length != seriesCount ||
                    seriesCount - oldItems.Length != sourceCount)
                {
                    return false;
                }

                if (isItemsSource)
                {
                    for (int i = 0; i < oldItems.Length; i++)
                    {
                        if (oldItems[i] is not IChartDataPoint)
                        {
                            return false;
                        }
                    }
                }

                currentItems.RemoveRange(sliceStart + change.OldStartingIndex, oldItems.Length);
                return true;

            case NotifyCollectionChangedAction.Replace:
                if (change.NewItems is not { Length: > 0 } replaceNew ||
                    change.OldItems is not { Length: > 0 } replaceOld ||
                    replaceNew.Length != replaceOld.Length ||
                    seriesCount != sourceCount)
                {
                    return false;
                }

                int startIndex = change.NewStartingIndex >= 0 ? change.NewStartingIndex : change.OldStartingIndex;
                if (startIndex < 0 || startIndex + replaceNew.Length > seriesCount)
                {
                    return false;
                }

                for (int i = 0; i < replaceNew.Length; i++)
                {
                    if (isItemsSource
                        ? (replaceOld[i] is not IChartDataPoint || replaceNew[i] is not IChartDataPoint)
                        : replaceNew[i] is not double)
                    {
                        return false;
                    }
                }

                for (int i = 0; i < replaceNew.Length; i++)
                {
                    int pointIdx = startIndex + i;
                    IChartDataPoint inner = isItemsSource
                        ? (IChartDataPoint)replaceNew[i]!
                        : new ChartDataPoint
                        {
                            Key = pointIdx,
                            Label = (pointIdx + 1).ToString(CultureInfo.InvariantCulture),
                            Value = (double)replaceNew[i]!,
                        };
                    currentItems[sliceStart + pointIdx] = wrap(inner, pointIdx);
                }

                return true;

            default:
                return false;
        }
    }

    private static AdaptedDataPoint AdaptEntry(
        object entry,
        int index,
        Func<object, double> valueSelector,
        Func<object, string?>? labelSelector,
        Func<object, object?>? keySelector,
        Func<object, string?>? toolTipSelector,
        Func<object, IBrush?>? brushSelector,
        ref List<string>? labelsFallback,
        IEnumerable<string>? labelSource,
        string? fallbackLabels)
    {
        string? label = labelSelector?.Invoke(entry);
        if (string.IsNullOrWhiteSpace(label))
        {
            labelsFallback ??= ResolveLabels(labelSource, fallbackLabels);
            label = index < labelsFallback.Count && !string.IsNullOrWhiteSpace(labelsFallback[index])
                ? labelsFallback[index]
                : (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        return new AdaptedDataPoint(
            entry,
            keySelector != null ? keySelector(entry) : entry,
            label,
            valueSelector(entry),
            toolTipSelector?.Invoke(entry),
            brushSelector?.Invoke(entry));
    }
}
