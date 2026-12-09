namespace Aviora.Core.Charts;

/// <summary>
/// Specifies a framework-independent navigation action for chart item selection.
/// </summary>
public enum ChartSelectionNavigation
{
    /// <summary>Moves selection to the previous item.</summary>
    Previous,

    /// <summary>Moves selection to the next item.</summary>
    Next,

    /// <summary>Moves selection to the first item.</summary>
    First,

    /// <summary>Moves selection to the last item.</summary>
    Last,
}

/// <summary>
/// Provides framework-independent selection index resolution, normalization, and navigation for chart points.
/// </summary>
public static class ChartSelectionState
{
    /// <summary>
    /// Finds the index of <paramref name="selectedItem"/> within <paramref name="items"/>, matching by reference first
    /// and falling back to non-null <see cref="IChartPoint.Key"/> equality.
    /// </summary>
    /// <typeparam name="T">The chart point type.</typeparam>
    /// <param name="items">The current list of chart points.</param>
    /// <param name="selectedItem">The point to locate, or <see langword="null"/>.</param>
    /// <returns>The zero-based index of the matching item, or <c>-1</c> if no match exists.</returns>
    public static int FindIndex<T>(IReadOnlyList<T> items, T? selectedItem)
        where T : class, IChartPoint
    {
        if (items is null)
        {
            throw new ArgumentNullException(nameof(items));
        }

        if (selectedItem is null)
        {
            return -1;
        }

        for (int index = 0; index < items.Count; index++)
        {
            if (ReferenceEquals(items[index], selectedItem))
            {
                return index;
            }
        }

        if (selectedItem.Key is null)
        {
            return -1;
        }

        for (int index = 0; index < items.Count; index++)
        {
            T? candidate = items[index];
            if (candidate is not null && Equals(candidate.Key, selectedItem.Key))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Normalizes a candidate selection <paramref name="index"/> against <paramref name="itemCount"/>,
    /// returning <c>-1</c> when out of range.
    /// </summary>
    /// <param name="index">The candidate zero-based index.</param>
    /// <param name="itemCount">The total number of available items.</param>
    /// <returns><paramref name="index"/> when within <c>[0, itemCount - 1]</c>; otherwise <c>-1</c>.</returns>
    public static int NormalizeIndex(int index, int itemCount) =>
        itemCount > 0 && index >= 0 && index < itemCount ? index : -1;

    /// <summary>
    /// Computes the next selection index after applying a <paramref name="navigation"/> action.
    /// </summary>
    /// <param name="currentIndex">The current zero-based selection index, or <c>-1</c> when nothing is selected.</param>
    /// <param name="itemCount">The total number of available items.</param>
    /// <param name="navigation">The navigation action to apply.</param>
    /// <returns>The updated zero-based selection index, or <c>-1</c> when <paramref name="itemCount"/> is not positive.</returns>
    public static int Move(int currentIndex, int itemCount, ChartSelectionNavigation navigation)
    {
        if (itemCount <= 0)
        {
            return -1;
        }

        return navigation switch
        {
            ChartSelectionNavigation.Previous => currentIndex <= 0 ? 0 : Math.Min(itemCount - 1, currentIndex - 1),
            ChartSelectionNavigation.Next => currentIndex < 0 ? 0 : Math.Min(itemCount - 1, currentIndex + 1),
            ChartSelectionNavigation.First => 0,
            ChartSelectionNavigation.Last => itemCount - 1,
            _ => NormalizeIndex(currentIndex, itemCount),
        };
    }
}
