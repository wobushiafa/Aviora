using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.Threading;

namespace Aviora.Controls;

internal sealed class ChartToolTipPresenter
{
    private sealed class ToolTipHostControl : Control
    {
        private readonly ChartToolTipPresenter _presenter;

        public ToolTipHostControl(ChartToolTipPresenter presenter, Border visual)
        {
            _presenter = presenter;
            IsHitTestVisible = false;
            AttachVisual(visual);
        }

        public void AttachVisual(Border visual)
        {
            if (!VisualChildren.Contains(visual))
            {
                VisualChildren.Add(visual);
            }

            if (!LogicalChildren.Contains(visual))
            {
                LogicalChildren.Add(visual);
            }
        }

        public void DetachVisual(Border visual)
        {
            VisualChildren.Remove(visual);
            LogicalChildren.Remove(visual);
        }

        public void AttachPopup(Popup popup)
        {
            if (!LogicalChildren.Contains(popup))
            {
                LogicalChildren.Add(popup);
            }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            _presenter.MeasureVisual(availableSize);
            return availableSize;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            _presenter.ArrangeVisual(finalSize);
            return finalSize;
        }
    }

    private readonly CartesianChart _owner;
    private readonly ContentControl _content = new() { ClipToBounds = true };
    private readonly ChartToolTipState _state = new();
    private readonly StringBuilder _sharedCategoryBuilder = new();
    private readonly ToolTipHostControl _host;
    private Popup? _popup;
    private bool _usingPopup;
    private DispatcherTimer? _hideTimer;
    private bool _reevaluatePointerOnHide;
    private int _displayedIndex = -1;
    private IChartDataPoint? _displayedItem;
    private object? _displayedContent;
    private IDataTemplate? _displayedTemplate;
    private bool _styleNeedsMeasure;

    public ChartToolTipPresenter(CartesianChart owner)
    {
        _owner = owner;
        Visual = new Border
        {
            Child = _content,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        _host = new ToolTipHostControl(this, Visual);
        ApplyStyle();
    }

    public Control Host => _host;

    public Border Visual { get; }

    public Popup? Popup => _popup;

    public static bool IsProperty(AvaloniaProperty property) =>
        property == CartesianChart.IsToolTipEnabledProperty ||
        property == CartesianChart.ToolTipBackgroundProperty ||
        property == CartesianChart.ToolTipTextBrushProperty ||
        property == CartesianChart.ToolTipFontSizeProperty ||
        property == CartesianChart.ToolTipTemplateProperty ||
        property == CartesianChart.SharedToolTipTemplateProperty ||
        property == CartesianChart.UsePopupToolTipProperty ||
        property == CartesianChart.ToolTipPaddingProperty ||
        property == CartesianChart.ToolTipCornerRadiusProperty ||
        property == CartesianChart.ToolTipBorderBrushProperty ||
        property == CartesianChart.ToolTipBorderThicknessProperty ||
        property == CartesianChart.ToolTipBoxShadowProperty ||
        property == CartesianChart.ToolTipHorizontalOffsetProperty ||
        property == CartesianChart.ToolTipVerticalOffsetProperty ||
        property == CartesianChart.ToolTipHideDelayProperty ||
        property == CartesianChart.ToolTipFormatterProperty ||
        property == CartesianChart.ToolTipModeProperty;

    public bool Update(int index, Point pointerPosition)
    {
        if (index >= 0)
        {
            CancelHide();
        }

        return _state.Update(index, pointerPosition);
    }

    public void Reevaluate(int index, Point pointerPosition, IReadOnlyList<IChartDataPoint> items)
    {
        if (index >= 0)
        {
            CancelHide();
            _state.Update(index, pointerPosition);
            Refresh(items);
            return;
        }

        _state.Update(-1, pointerPosition);
        HideNow();
    }

    public bool Clear() => _state.Clear();

    public void Normalize(int itemCount) => _state.Normalize(itemCount);

    public void ApplyStyle()
    {
        SyncHostingMode();
        Visual.Background = _owner.ToolTipBackground;
        Visual.BorderBrush = _owner.ToolTipBorderBrush;
        Visual.BorderThickness = _owner.ToolTipBorderThickness;
        Visual.CornerRadius = _owner.ToolTipCornerRadius;
        Visual.Padding = _owner.ToolTipPadding;
        Visual.BoxShadow = _owner.ToolTipBoxShadow;
        _content.Foreground = _owner.ToolTipTextBrush;
        _content.FontSize = NormalizePositive(_owner.ToolTipFontSize, 11);
        _styleNeedsMeasure = true;
    }

    public void Refresh(IReadOnlyList<IChartDataPoint> items)
    {
        SyncHostingMode();

        int index = _state.HoveredIndex;
        if (!_owner.IsToolTipEnabled || index < 0 || index >= items.Count)
        {
            if (!_owner.IsToolTipEnabled)
            {
                Hide();
            }
            else
            {
                RequestHide(reevaluatePointer: true);
            }

            return;
        }

        IChartDataPoint item = items[index];
        object content;
        IDataTemplate? template;

        if (_owner.ToolTipMode == ChartToolTipMode.SharedCategory)
        {
            IDataTemplate? sharedTemplate = _owner.SharedToolTipTemplate ?? _owner.ToolTipTemplate;
            if (sharedTemplate != null)
            {
                ChartSharedToolTipContext sharedContext = BuildSharedCategoryContext(items, index, item);
                if (sharedContext.Items.Count == 0)
                {
                    Hide();
                    return;
                }

                content = sharedContext;
                template = sharedTemplate;
            }
            else
            {
                string text = BuildSharedCategoryContent(items, index, item);
                if (string.IsNullOrWhiteSpace(text))
                {
                    Hide();
                    return;
                }

                content = text;
                template = null;
            }
        }
        else if (_owner.ToolTipTemplate != null)
        {
            content = item;
            template = _owner.ToolTipTemplate;
        }
        else
        {
            string text = _owner.ToolTipFormatter?.Invoke(item) ??
                          item.ToolTip ??
                          BuildDefaultContent(item);
            if (string.IsNullOrWhiteSpace(text))
            {
                Hide();
                return;
            }

            content = text;
            template = null;
        }

        bool contentChanged = index != _displayedIndex ||
                              !ReferenceEquals(item, _displayedItem) ||
                              !Equals(content, _displayedContent) ||
                              !ReferenceEquals(template, _displayedTemplate);
        bool needsMeasure = contentChanged || !Visual.IsVisible || _styleNeedsMeasure;
        if (contentChanged)
        {
            _content.ContentTemplate = template;
            _content.Content = content;
            _displayedIndex = index;
            _displayedItem = item;
            _displayedContent = content;
            _displayedTemplate = template;
        }

        Visual.IsVisible = true;
        if (_usingPopup)
        {
            UpdatePopupPlacement();
        }
        else if (needsMeasure)
        {
            MeasureAndArrange();
        }
    }

    private ChartSharedToolTipContext BuildSharedCategoryContext(
        IReadOnlyList<IChartDataPoint> items,
        int hoveredIndex,
        IChartDataPoint hoveredItem)
    {
        if (hoveredItem is not ChartDataPipeline.SeriesDataPoint seriesPoint)
        {
            string? singleLabel = _owner.ResolveCategoryLabel(hoveredIndex, hoveredItem.Label);
            string formatted = _owner.ToolTipFormatter?.Invoke(hoveredItem) ?? ChartValueFormatter.Format(hoveredItem.Value);
            IBrush brush = hoveredItem.Brush ?? AvioraControlPalette.Accent;
            var singleItem = new ChartSharedToolTipItem(
                seriesIndex: 0,
                seriesTitle: singleLabel ?? "Value",
                brush: brush,
                value: hoveredItem.Value,
                formattedValue: formatted,
                dataPoint: hoveredItem);
            return new ChartSharedToolTipContext(hoveredIndex, singleLabel, [singleItem]);
        }

        int targetCategory = seriesPoint.PointIndex;
        ChartRenderState? renderState = _owner.TryGetCurrentRenderState(items);
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> metas = renderState != null
            ? renderState.SeriesMeta
            : _owner.GetSeriesMetadata();

        string? categoryLabel;
        if (renderState != null)
        {
            IReadOnlyList<string> explicitLabels = renderState.ExplicitXAxisLabels;
            categoryLabel = targetCategory >= 0 && targetCategory < explicitLabels.Count &&
                            !string.IsNullOrWhiteSpace(explicitLabels[targetCategory])
                ? explicitLabels[targetCategory]
                : hoveredItem.Label;
        }
        else
        {
            categoryLabel = _owner.ResolveCategoryLabel(targetCategory, hoveredItem.Label);
        }

        var contextItems = new List<ChartSharedToolTipItem>();
        if (renderState != null)
        {
            ReadOnlySpan<int> categoryItemIndices = renderState.GetCategoryItemIndices(targetCategory);
            for (int i = 0; i < categoryItemIndices.Length; i++)
            {
                if (items[categoryItemIndices[i]] is not ChartDataPipeline.SeriesDataPoint entry)
                {
                    continue;
                }

                contextItems.Add(CreateSharedToolTipItem(entry, metas));
            }
        }
        else
        {
            for (int index = 0; index < items.Count; index++)
            {
                if (items[index] is not ChartDataPipeline.SeriesDataPoint entry || entry.PointIndex != targetCategory)
                {
                    continue;
                }

                contextItems.Add(CreateSharedToolTipItem(entry, metas));
            }
        }

        return new ChartSharedToolTipContext(targetCategory, categoryLabel, contextItems);
    }

    private ChartSharedToolTipItem CreateSharedToolTipItem(
        ChartDataPipeline.SeriesDataPoint entry,
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> metas)
    {
        (string seriesTitle, IBrush seriesBrush, ChartSeries? series) = ResolveSeriesInfo(entry.SeriesIndex, metas);
        string valueText = _owner.ToolTipFormatter?.Invoke(entry) ??
                           ChartValueFormatter.Format(entry.Value);
        return new ChartSharedToolTipItem(
            entry.SeriesIndex,
            seriesTitle,
            entry.Brush ?? seriesBrush,
            entry.Value,
            valueText,
            entry,
            series ?? entry.Series);
    }

    private string BuildSharedCategoryContent(
        IReadOnlyList<IChartDataPoint> items,
        int hoveredIndex,
        IChartDataPoint hoveredItem)
    {
        _ = hoveredIndex;
        if (hoveredItem is not ChartDataPipeline.SeriesDataPoint seriesPoint)
        {
            return _owner.ToolTipFormatter?.Invoke(hoveredItem) ??
                   hoveredItem.ToolTip ??
                   BuildDefaultContent(hoveredItem);
        }

        int targetCategory = seriesPoint.PointIndex;
        ChartRenderState? renderState = _owner.TryGetCurrentRenderState(items);
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> metas = renderState != null
            ? renderState.SeriesMeta
            : _owner.GetSeriesMetadata();
        _sharedCategoryBuilder.Clear();

        string? categoryLabel;
        if (renderState != null)
        {
            IReadOnlyList<string> explicitLabels = renderState.ExplicitXAxisLabels;
            categoryLabel = targetCategory >= 0 && targetCategory < explicitLabels.Count &&
                            !string.IsNullOrWhiteSpace(explicitLabels[targetCategory])
                ? explicitLabels[targetCategory]
                : hoveredItem.Label;
        }
        else
        {
            categoryLabel = _owner.ResolveCategoryLabel(targetCategory, hoveredItem.Label);
        }

        if (!string.IsNullOrWhiteSpace(categoryLabel))
        {
            _sharedCategoryBuilder.AppendLine(categoryLabel);
        }

        bool hasLine = false;
        if (renderState != null)
        {
            ReadOnlySpan<int> categoryItemIndices = renderState.GetCategoryItemIndices(targetCategory);
            for (int i = 0; i < categoryItemIndices.Length; i++)
            {
                if (items[categoryItemIndices[i]] is not ChartDataPipeline.SeriesDataPoint entry)
                {
                    continue;
                }

                AppendSharedSeriesLine(_sharedCategoryBuilder, entry, metas, ref hasLine);
            }
        }
        else
        {
            for (int index = 0; index < items.Count; index++)
            {
                if (items[index] is not ChartDataPipeline.SeriesDataPoint entry || entry.PointIndex != targetCategory)
                {
                    continue;
                }

                AppendSharedSeriesLine(_sharedCategoryBuilder, entry, metas, ref hasLine);
            }
        }

        return _sharedCategoryBuilder.ToString();
    }

    private void AppendSharedSeriesLine(
        StringBuilder sb,
        ChartDataPipeline.SeriesDataPoint entry,
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> metas,
        ref bool hasLine)
    {
        (string seriesTitle, _, _) = ResolveSeriesInfo(entry.SeriesIndex, metas);
        string valueText = _owner.ToolTipFormatter?.Invoke(entry) ??
                           ChartValueFormatter.Format(entry.Value);
        if (hasLine)
        {
            sb.AppendLine();
        }

        sb.Append(seriesTitle).Append(": ").Append(valueText);
        hasLine = true;
    }

    private static (string Title, IBrush Brush, ChartSeries? Series) ResolveSeriesInfo(
        int seriesIndex,
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> metas)
    {
        if (seriesIndex >= 0 && seriesIndex < metas.Count && metas[seriesIndex].SeriesIndex == seriesIndex)
        {
            ChartDataPipeline.ChartSeriesMeta m = metas[seriesIndex];
            return (m.Title, m.Brush, m.Series);
        }

        for (int i = 0; i < metas.Count; i++)
        {
            if (metas[i].SeriesIndex == seriesIndex)
            {
                ChartDataPipeline.ChartSeriesMeta m = metas[i];
                return (m.Title, m.Brush, m.Series);
            }
        }

        return ($"Series {seriesIndex + 1}", AvioraControlPalette.Accent, null);
    }

    public void Hide()
    {
        CancelHide();
        HideNow();
    }

    public void RequestHide(bool reevaluatePointer)
    {
        TimeSpan delay = _owner.ToolTipHideDelay;
        if (delay <= TimeSpan.Zero)
        {
            Hide();
            return;
        }

        _reevaluatePointerOnHide = reevaluatePointer;

        if (_hideTimer == null)
        {
            _hideTimer = new DispatcherTimer(delay, DispatcherPriority.Normal, HideTimerTick);
        }
        else
        {
            _hideTimer.Interval = delay;
            _hideTimer.Stop();
        }

        _hideTimer.Start();
    }

    private void SyncHostingMode()
    {
        bool wantPopup = _owner.UsePopupToolTip;
        if (wantPopup == _usingPopup)
        {
            return;
        }

        _usingPopup = wantPopup;
        if (wantPopup)
        {
            _host.DetachVisual(Visual);
            _popup ??= CreatePopup();
            _popup.Child = Visual;
            _host.AttachPopup(_popup);
            _host.InvalidateArrange();
        }
        else
        {
            if (_popup != null)
            {
                _popup.IsOpen = false;
                _popup.Child = null;
            }

            _host.AttachVisual(Visual);
            _host.InvalidateArrange();
        }
    }

    private Popup CreatePopup() =>
        new()
        {
            PlacementTarget = _owner,
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = PopupAnchor.TopLeft,
            PlacementGravity = PopupGravity.BottomRight,
            IsLightDismissEnabled = false,
            Topmost = false,
        };

    private void UpdatePopupPlacement()
    {
        if (_popup == null)
        {
            return;
        }

        Visual.InvalidateMeasure();
        Visual.Measure(Size.Infinity);
        _styleNeedsMeasure = false;

        double horizontalOffset = NormalizeFinite(_owner.ToolTipHorizontalOffset);
        double verticalOffset = NormalizeFinite(_owner.ToolTipVerticalOffset);
        _popup.HorizontalOffset = _state.AnchorPosition.X + horizontalOffset;
        _popup.VerticalOffset = _state.AnchorPosition.Y - Visual.DesiredSize.Height - verticalOffset;
        if (TopLevel.GetTopLevel(_owner) != null)
        {
            try
            {
                _popup.IsOpen = true;
            }
            catch (InvalidOperationException)
            {
                // Headless or template-less top-levels without IPopupImpl or OverlayLayer:
                // gracefully fall back to in-bounds hosting instead of crashing.
                _popup.Child = null;
                _usingPopup = false;
                _host.AttachVisual(Visual);
                MeasureAndArrange();
            }
        }
    }

    private void HideTimerTick(object? sender, EventArgs e)
    {
        bool reevaluatePointer = _reevaluatePointerOnHide;
        CancelHide();
        if (reevaluatePointer)
        {
            _owner.ReevaluateToolTip();
        }
        else
        {
            HideNow();
        }
    }

    private void CancelHide()
    {
        _hideTimer?.Stop();
        _reevaluatePointerOnHide = false;
    }

    private void HideNow()
    {
        if (_popup != null && _popup.IsOpen)
        {
            _popup.IsOpen = false;
        }

        if (!Visual.IsVisible)
        {
            return;
        }

        Visual.IsVisible = false;
        _host.InvalidateArrange();
    }

    private void MeasureAndArrange()
    {
        Visual.InvalidateMeasure();
        Visual.Measure(_owner.Bounds.Size);
        _host.InvalidateArrange();
        _styleNeedsMeasure = false;
    }

    public void Measure(Size availableSize) => _host.Measure(availableSize);

    public void Arrange(Size finalSize) => _host.Arrange(new Rect(finalSize));

    private void MeasureVisual(Size availableSize)
    {
        if (!_usingPopup)
        {
            Visual.Measure(availableSize);
        }
    }

    private void ArrangeVisual(Size finalSize)
    {
        if (_usingPopup)
        {
            return;
        }

        if (!Visual.IsVisible)
        {
            Visual.Arrange(default);
            return;
        }

        var size = new Size(
            Math.Min(Visual.DesiredSize.Width, Math.Max(0, finalSize.Width)),
            Math.Min(Visual.DesiredSize.Height, Math.Max(0, finalSize.Height)));
        double horizontalOffset = NormalizeFinite(_owner.ToolTipHorizontalOffset);
        double verticalOffset = NormalizeFinite(_owner.ToolTipVerticalOffset);
        double x = Math.Clamp(
            _state.AnchorPosition.X + horizontalOffset,
            0,
            Math.Max(0, finalSize.Width - size.Width));
        double y = Math.Clamp(
            _state.AnchorPosition.Y - size.Height - verticalOffset,
            0,
            Math.Max(0, finalSize.Height - size.Height));
        Visual.Arrange(new Rect(new Point(x, y), size));
    }

    private static string BuildDefaultContent(IChartDataPoint item)
    {
        string value = ChartValueFormatter.Format(item.Value);
        return string.IsNullOrWhiteSpace(item.Label) ? value : $"{item.Label}: {value}";
    }

    private static double NormalizePositive(double value, double fallback) =>
        double.IsFinite(value) && value > 0 ? value : fallback;

    private static double NormalizeFinite(double value) => double.IsFinite(value) ? value : 0;
}
