using Avalonia.Input;
using CoreCharts = Aviora.Core.Charts;

namespace Aviora.Controls;

internal static class ChartSelectionState
{
    public static int FindIndex(IReadOnlyList<IChartDataPoint> items, IChartDataPoint? selectedItem) =>
        CoreCharts.ChartSelectionState.FindIndex(items, selectedItem);

    public static int NormalizeIndex(int index, int itemCount) =>
        CoreCharts.ChartSelectionState.NormalizeIndex(index, itemCount);

    public static int Move(int currentIndex, int itemCount, Key key)
    {
        if (itemCount <= 0)
        {
            return -1;
        }

        return key switch
        {
            Key.Left or Key.Down => CoreCharts.ChartSelectionState.Move(currentIndex, itemCount, CoreCharts.ChartSelectionNavigation.Previous),
            Key.Right or Key.Up => CoreCharts.ChartSelectionState.Move(currentIndex, itemCount, CoreCharts.ChartSelectionNavigation.Next),
            Key.Home => CoreCharts.ChartSelectionState.Move(currentIndex, itemCount, CoreCharts.ChartSelectionNavigation.First),
            Key.End => CoreCharts.ChartSelectionState.Move(currentIndex, itemCount, CoreCharts.ChartSelectionNavigation.Last),
            _ => currentIndex,
        };
    }
}
