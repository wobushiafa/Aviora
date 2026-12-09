using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Aviora.Controls;

/// <summary>
/// Arranges notifications inside a <see cref="ToastHost"/> placement region, supporting both
/// standard vertical <see cref="StackPanel"/> flow and compact 3D stacked decks that expand smoothly.
/// </summary>
public class ToastStackPanel : StackPanel
{
    private bool _isStackedLayout;
    private bool _isBottomAnchored;
    private bool _isExpanded;
    private int _maxStackedVisible = 3;
    private double _stackPeekOffset = 12.0;
    private ToastStackOrder _stackOrder = ToastStackOrder.NewestOnTop;

    /// <summary>Initializes a new <see cref="ToastStackPanel"/>.</summary>
    public ToastStackPanel()
    {
        ClipToBounds = false;
    }

    internal event Action<ToastStackPanel, Size>? StackedArranged;

    internal bool IsStackedLayout
    {
        get => _isStackedLayout;
        set
        {
            if (_isStackedLayout != value)
            {
                _isStackedLayout = value;
                InvalidateMeasure();
                InvalidateArrange();
            }
        }
    }

    internal bool IsBottomAnchored
    {
        get => _isBottomAnchored;
        set
        {
            if (_isBottomAnchored != value)
            {
                _isBottomAnchored = value;
                InvalidateArrange();
            }
        }
    }

    internal bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded != value)
            {
                _isExpanded = value;
                InvalidateMeasure();
                InvalidateArrange();
            }
        }
    }

    internal int MaxStackedVisible
    {
        get => _maxStackedVisible;
        set
        {
            int clamped = Math.Max(1, value);
            if (_maxStackedVisible != clamped)
            {
                _maxStackedVisible = clamped;
                InvalidateMeasure();
                InvalidateArrange();
            }
        }
    }

    internal double StackPeekOffset
    {
        get => _stackPeekOffset;
        set
        {
            double clamped = Math.Max(0, value);
            if (Math.Abs(_stackPeekOffset - clamped) > 1e-6)
            {
                _stackPeekOffset = clamped;
                InvalidateMeasure();
                InvalidateArrange();
            }
        }
    }

    internal ToastStackOrder StackOrder
    {
        get => _stackOrder;
        set
        {
            if (_stackOrder != value)
            {
                _stackOrder = value;
                InvalidateMeasure();
                InvalidateArrange();
            }
        }
    }

    internal int GetDepthIndex(int childIndex, int count) =>
        _isBottomAnchored && _stackOrder == ToastStackOrder.OldestOnTop
            ? (count - 1) - childIndex
            : childIndex;

    internal int GetChildIndexForDepth(int depth, int count) =>
        _isBottomAnchored && _stackOrder == ToastStackOrder.OldestOnTop
            ? (count - 1) - depth
            : depth;

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (!_isStackedLayout)
        {
            return base.MeasureOverride(availableSize);
        }

        int count = Children.Count;
        if (count == 0)
        {
            return default;
        }

        Size childConstraint = new(availableSize.Width, double.PositiveInfinity);
        double maxWidth = 0;
        int visibleCount = 0;

        for (int i = 0; i < count; i++)
        {
            Control child = Children[i];
            if (!child.IsVisible)
            {
                continue;
            }

            child.Measure(childConstraint);
            maxWidth = Math.Max(maxWidth, child.DesiredSize.Width);
            visibleCount++;
        }

        if (visibleCount == 0)
        {
            return default;
        }

        double finalWidth = double.IsInfinity(availableSize.Width)
            ? maxWidth
            : Math.Min(maxWidth, availableSize.Width);

        double totalHeight = 0;
        double frontHeight = 0;
        Size uniformConstraint = new(finalWidth, double.PositiveInfinity);

        for (int i = 0; i < count; i++)
        {
            Control child = Children[i];
            if (!child.IsVisible)
            {
                continue;
            }

            if (child.DesiredSize.Width > finalWidth + 0.5 ||
                (child.HorizontalAlignment == HorizontalAlignment.Stretch &&
                 Math.Abs(child.DesiredSize.Width - finalWidth) > 0.5))
            {
                child.Measure(uniformConstraint);
            }

            double h = child.DesiredSize.Height;
            totalHeight += h;

            if (GetDepthIndex(i, count) == 0)
            {
                frontHeight = h;
            }
        }

        if (frontHeight <= 0)
        {
            frontHeight = Children[0].DesiredSize.Height;
        }

        double desiredHeight;
        if (_isExpanded)
        {
            desiredHeight = totalHeight + (Math.Max(0, visibleCount - 1) * Spacing);
        }
        else
        {
            int visibleLayers = Math.Min(visibleCount, Math.Max(1, _maxStackedVisible));
            desiredHeight = frontHeight + ((visibleLayers - 1) * _stackPeekOffset);
        }

        return new Size(finalWidth, desiredHeight);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (!_isStackedLayout)
        {
            return base.ArrangeOverride(finalSize);
        }

        int count = Children.Count;
        if (count == 0)
        {
            return finalSize;
        }

        int frontIndex = GetChildIndexForDepth(0, count);
        double frontHeight = frontIndex >= 0 && frontIndex < count
            ? Children[frontIndex].DesiredSize.Height
            : Children[0].DesiredSize.Height;

        if (_isExpanded)
        {
            double cursorTop = 0;
            double cursorBottom = finalSize.Height;

            for (int depth = 0; depth < count; depth++)
            {
                int childIdx = GetChildIndexForDepth(depth, count);
                Control child = Children[childIdx];
                if (!child.IsVisible)
                {
                    continue;
                }

                double h = child.DesiredSize.Height;
                (double x, double w) = ComputeHorizontalRect(child, finalSize.Width);

                if (_isBottomAnchored)
                {
                    double y = cursorBottom - h;
                    child.Arrange(new Rect(x, y, w, h));
                    cursorBottom = y - Spacing;
                }
                else
                {
                    child.Arrange(new Rect(x, cursorTop, w, h));
                    cursorTop += h + Spacing;
                }
            }
        }
        else
        {
            int maxDepthIndex = Math.Max(0, _maxStackedVisible - 1);
            for (int i = 0; i < count; i++)
            {
                Control child = Children[i];
                if (!child.IsVisible)
                {
                    continue;
                }

                int depth = GetDepthIndex(i, count);
                int clampedDepth = Math.Min(depth, maxDepthIndex);
                double peek = clampedDepth * _stackPeekOffset;
                double h = child.DesiredSize.Height;
                (double x, double w) = ComputeHorizontalRect(child, finalSize.Width);

                double y = _isBottomAnchored
                    ? finalSize.Height - frontHeight - peek
                    : frontHeight + peek - h;

                child.Arrange(new Rect(x, y, w, h));
            }
        }

        StackedArranged?.Invoke(this, finalSize);
        return finalSize;
    }

    private static (double X, double Width) ComputeHorizontalRect(Control child, double panelWidth)
    {
        if (child.HorizontalAlignment == HorizontalAlignment.Stretch)
        {
            return (0, panelWidth);
        }

        double w = Math.Min(panelWidth, child.DesiredSize.Width);
        double x = child.HorizontalAlignment switch
        {
            HorizontalAlignment.Left => 0,
            HorizontalAlignment.Center => (panelWidth - w) * 0.5,
            HorizontalAlignment.Right => panelWidth - w,
            _ => 0,
        };
        return (x, w);
    }
}
