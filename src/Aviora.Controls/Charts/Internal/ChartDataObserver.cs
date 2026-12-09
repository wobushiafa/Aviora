using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;

namespace Aviora.Controls;

internal sealed class ChartDataObserver : IDisposable
{
    internal readonly record struct CollectionChangeInfo(
        NotifyCollectionChangedAction Action,
        int OldStartingIndex,
        int NewStartingIndex,
        object?[]? OldItems,
        object?[]? NewItems)
    {
        public bool IsIncremental => Action is NotifyCollectionChangedAction.Add or
            NotifyCollectionChangedAction.Remove or
            NotifyCollectionChangedAction.Replace;
    }

    private readonly Action<object?, CollectionChangeInfo> _collectionChanged;
    private readonly Action _itemChanged;
    private readonly Action<AvaloniaObject, AvaloniaProperty>? _seriesPropertyChanged;
    private readonly Action<IChartDataSource>? _dataSourceChanged;
    private readonly List<INotifyCollectionChanged> _collections = [];
    private Dictionary<INotifyPropertyChanged, int> _itemRefCounts = new(ReferenceEqualityComparer.Instance);
    private Dictionary<INotifyPropertyChanged, int> _scratchItemRefCounts = new(ReferenceEqualityComparer.Instance);
    private readonly List<AvaloniaObject> _avaloniaObjects = [];
    private readonly List<IChartDataSource> _dataSources = [];

    public ChartDataObserver(Action<object?> collectionChanged, Action itemChanged)
        : this((sender, _) => collectionChanged(sender), itemChanged, null, null)
    {
    }

    public ChartDataObserver(
        Action<object?, CollectionChangeInfo> collectionChanged,
        Action itemChanged,
        Action<AvaloniaObject, AvaloniaProperty>? seriesPropertyChanged,
        Action<IChartDataSource>? dataSourceChanged = null)
    {
        _collectionChanged = collectionChanged;
        _itemChanged = itemChanged;
        _seriesPropertyChanged = seriesPropertyChanged;
        _dataSourceChanged = dataSourceChanged;
    }

    internal int ObservedCollectionCount => _collections.Count;

    internal int ObservedItemCount => _itemRefCounts.Count;

    internal int ObservedAvaloniaObjectCount => _avaloniaObjects.Count;

    internal int ObservedDataSourceCount => _dataSources.Count;

    public bool IsObservingCollection(object? sender) =>
        sender is INotifyCollectionChanged notify && _collections.Contains(notify);

    public bool IsObservingAvaloniaObject(AvaloniaObject item) =>
        _avaloniaObjects.Contains(item);

    public bool IsObservingDataSource(IChartDataSource source) =>
        _dataSources.Contains(source);

    public void ObserveCollections(params object?[] sources)
    {
        ClearCollections();
        foreach (object? source in sources)
        {
            if (source is not INotifyCollectionChanged notify || _collections.Contains(notify))
            {
                continue;
            }

            notify.CollectionChanged += OnCollectionChanged;
            _collections.Add(notify);
        }
    }

    public void ObserveAvaloniaObjects(IEnumerable<AvaloniaObject?> objects)
    {
        ClearAvaloniaObjects();
        foreach (AvaloniaObject? item in objects)
        {
            if (item == null || _avaloniaObjects.Contains(item))
            {
                continue;
            }

            item.PropertyChanged += OnAvaloniaObjectPropertyChanged;
            _avaloniaObjects.Add(item);
        }
    }

    public void ObserveDataSources(IEnumerable<IChartDataSource?> dataSources)
    {
        ClearDataSources();
        foreach (IChartDataSource? source in dataSources)
        {
            if (source == null || _dataSources.Contains(source))
            {
                continue;
            }

            source.DataChanged += OnDataSourceChanged;
            _dataSources.Add(source);
        }
    }

    public void ObserveItems(IEnumerable<IChartDataPoint> items)
    {
        _scratchItemRefCounts.Clear();
        foreach (IChartDataPoint entry in items)
        {
            if (UnwrapSource(entry) is INotifyPropertyChanged npc)
            {
                _scratchItemRefCounts[npc] = _scratchItemRefCounts.TryGetValue(npc, out int existing)
                    ? existing + 1
                    : 1;
            }
        }

        foreach (INotifyPropertyChanged oldItem in _itemRefCounts.Keys)
        {
            if (!_scratchItemRefCounts.ContainsKey(oldItem))
            {
                oldItem.PropertyChanged -= OnItemPropertyChanged;
            }
        }

        foreach (INotifyPropertyChanged newItem in _scratchItemRefCounts.Keys)
        {
            if (!_itemRefCounts.ContainsKey(newItem))
            {
                newItem.PropertyChanged += OnItemPropertyChanged;
            }
        }

        (_itemRefCounts, _scratchItemRefCounts) = (_scratchItemRefCounts, _itemRefCounts);
        _scratchItemRefCounts.Clear();
    }

    public void ApplyIncrementalItems(object?[]? oldItems, object?[]? newItems)
    {
        UpdateIncrementalItems(oldItems, add: false);
        UpdateIncrementalItems(newItems, add: true);
    }

    public void Dispose()
    {
        ClearCollections();
        ClearItems();
        ClearAvaloniaObjects();
        ClearDataSources();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        bool incremental = e.Action is NotifyCollectionChangedAction.Add or
            NotifyCollectionChangedAction.Remove or
            NotifyCollectionChangedAction.Replace;
        object?[]? oldItems = incremental ? SnapshotItems(e.OldItems) : null;
        object?[]? newItems = incremental ? SnapshotItems(e.NewItems) : null;

        _collectionChanged(sender, new CollectionChangeInfo(
            e.Action,
            e.OldStartingIndex,
            e.NewStartingIndex,
            oldItems,
            newItems));
    }

    private static object?[]? SnapshotItems(IList? list)
    {
        if (list == null || list.Count == 0)
        {
            return null;
        }

        var snapshot = new object?[list.Count];
        for (int index = 0; index < list.Count; index++)
        {
            snapshot[index] = list[index];
        }

        return snapshot;
    }

    private void UpdateIncrementalItems(object?[]? items, bool add)
    {
        if (items == null)
        {
            return;
        }

        foreach (object? raw in items)
        {
            if (UnwrapSource(raw) is not INotifyPropertyChanged npc)
            {
                continue;
            }

            if (add)
            {
                AddObservedItem(npc);
            }
            else
            {
                RemoveObservedItem(npc);
            }
        }
    }

    private static object? UnwrapSource(object? raw)
    {
        object? unwrapped = raw is ChartDataPipeline.SeriesDataPoint series ? series.Source : raw;
        return unwrapped is ChartDataPipeline.AdaptedDataPoint adapted ? adapted.Source : unwrapped;
    }

    private void AddObservedItem(INotifyPropertyChanged item)
    {
        if (_itemRefCounts.TryGetValue(item, out int count))
        {
            _itemRefCounts[item] = count + 1;
            return;
        }

        _itemRefCounts.Add(item, 1);
        item.PropertyChanged += OnItemPropertyChanged;
    }

    private void RemoveObservedItem(INotifyPropertyChanged item)
    {
        if (!_itemRefCounts.TryGetValue(item, out int count))
        {
            return;
        }

        if (count > 1)
        {
            _itemRefCounts[item] = count - 1;
            return;
        }

        _itemRefCounts.Remove(item);
        item.PropertyChanged -= OnItemPropertyChanged;
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e) => _itemChanged();

    private void OnAvaloniaObjectPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is AvaloniaObject target)
        {
            _seriesPropertyChanged?.Invoke(target, e.Property);
        }
    }

    private void OnDataSourceChanged(object? sender, EventArgs e)
    {
        if (sender is IChartDataSource source)
        {
            _dataSourceChanged?.Invoke(source);
        }
    }

    private void ClearCollections()
    {
        foreach (INotifyCollectionChanged notify in _collections)
        {
            notify.CollectionChanged -= OnCollectionChanged;
        }

        _collections.Clear();
    }

    private void ClearItems()
    {
        foreach (INotifyPropertyChanged item in _itemRefCounts.Keys)
        {
            item.PropertyChanged -= OnItemPropertyChanged;
        }

        _itemRefCounts.Clear();
        _scratchItemRefCounts.Clear();
    }

    private void ClearAvaloniaObjects()
    {
        foreach (AvaloniaObject item in _avaloniaObjects)
        {
            item.PropertyChanged -= OnAvaloniaObjectPropertyChanged;
        }

        _avaloniaObjects.Clear();
    }

    private void ClearDataSources()
    {
        foreach (IChartDataSource source in _dataSources)
        {
            source.DataChanged -= OnDataSourceChanged;
        }

        _dataSources.Clear();
    }
}
