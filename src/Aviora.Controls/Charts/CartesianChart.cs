using System.Collections;
using System.Collections.Specialized;
using System.Windows.Input;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Aviora.Core.Charts;

namespace Aviora.Controls;

#pragma warning disable CS1591

/// <summary>
/// Provides a composable Cartesian chart supporting homogeneous or heterogeneous (combo) <see cref="ChartSeries"/>,
/// multi-axis scaling, bindable thresholds, interactive legends, crosshairs, box/wheel zoom, panning, and tooltips.
/// </summary>
[TemplatePart(PartPlotHost, typeof(Panel))]
[TemplatePart(PartLegendHost, typeof(Control))]
[TemplatePart(PartEmptyHost, typeof(Control))]
[TemplatePart(PartToolTipHost, typeof(Control))]
[PseudoClasses(PseudoClassEmpty, PseudoClassZoomed, PseudoClassPanning, PseudoClassBoxZooming)]
public class CartesianChart : TemplatedControl
{
    public const string PartPlotHost = "PART_PlotHost";
    public const string PartLegendHost = "PART_LegendHost";
    public const string PartEmptyHost = "PART_EmptyHost";
    public const string PartToolTipHost = "PART_ToolTipHost";

    private const string PseudoClassEmpty = ":empty";
    private const string PseudoClassZoomed = ":zoomed";
    private const string PseudoClassPanning = ":panning";
    private const string PseudoClassBoxZooming = ":box-zooming";

    private static readonly double[] DefaultGridDashArray = [4.0, 4.0];
    private static readonly double[] DefaultCrosshairDashArray = [3.0, 3.0];
    private static readonly IBrush DefaultBoxZoomFillBrush = new ImmutableSolidColorBrush(Color.FromArgb(40, 37, 99, 235));

    public static readonly DirectProperty<CartesianChart, AvaloniaList<ChartSeries>> SeriesProperty =
        AvaloniaProperty.RegisterDirect<CartesianChart, AvaloniaList<ChartSeries>>(
            nameof(Series),
            owner => owner.Series,
            (owner, value) => owner.Series = value);

    public static readonly StyledProperty<ChartAxis?> XAxisProperty =
        AvaloniaProperty.Register<CartesianChart, ChartAxis?>(nameof(XAxis));

    public static readonly DirectProperty<CartesianChart, AvaloniaList<ChartAxis>> YAxesProperty =
        AvaloniaProperty.RegisterDirect<CartesianChart, AvaloniaList<ChartAxis>>(
            nameof(YAxes),
            owner => owner.YAxes,
            (owner, value) => owner.YAxes = value);

    public static readonly StyledProperty<IEnumerable<double>?> ValuesProperty =
        AvaloniaProperty.Register<CartesianChart, IEnumerable<double>?>(nameof(Values));
    public static readonly StyledProperty<IEnumerable<IChartDataPoint>?> ItemsSourceProperty =
        AvaloniaProperty.Register<CartesianChart, IEnumerable<IChartDataPoint>?>(nameof(ItemsSource));
    public static readonly StyledProperty<IEnumerable?> DataSourceProperty =
        AvaloniaProperty.Register<CartesianChart, IEnumerable?>(nameof(DataSource));
    public static readonly StyledProperty<Func<object, double>?> ValueSelectorProperty =
        AvaloniaProperty.Register<CartesianChart, Func<object, double>?>(nameof(ValueSelector));
    public static readonly StyledProperty<Func<object, string?>?> LabelSelectorProperty =
        AvaloniaProperty.Register<CartesianChart, Func<object, string?>?>(nameof(LabelSelector));
    public static readonly StyledProperty<Func<object, object?>?> KeySelectorProperty =
        AvaloniaProperty.Register<CartesianChart, Func<object, object?>?>(nameof(KeySelector));
    public static readonly StyledProperty<Func<object, string?>?> ToolTipSelectorProperty =
        AvaloniaProperty.Register<CartesianChart, Func<object, string?>?>(nameof(ToolTipSelector));
    public static readonly StyledProperty<Func<object, IBrush?>?> BrushSelectorProperty =
        AvaloniaProperty.Register<CartesianChart, Func<object, IBrush?>?>(nameof(BrushSelector));

    public static readonly StyledProperty<double> MinValueProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(MinValue));
    public static readonly StyledProperty<double> MaxValueProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(MaxValue), 100.0);
    public static readonly StyledProperty<bool> AutoRangeProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(AutoRange));
    public static readonly StyledProperty<bool> AutoRangeIncludeZeroProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(AutoRangeIncludeZero), true);
    public static readonly StyledProperty<double> AutoRangePaddingRatioProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(AutoRangePaddingRatio), 0.08);

    public static readonly StyledProperty<Thickness> PlotPaddingProperty =
        AvaloniaProperty.Register<CartesianChart, Thickness>(nameof(PlotPadding));
    public static readonly StyledProperty<IBrush?> PlotBackgroundProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush?>(nameof(PlotBackground));
    public static readonly StyledProperty<IBrush?> PlotBorderBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush?>(nameof(PlotBorderBrush));
    public static readonly StyledProperty<Thickness> PlotBorderThicknessProperty =
        AvaloniaProperty.Register<CartesianChart, Thickness>(nameof(PlotBorderThickness));
    public static readonly StyledProperty<CornerRadius> PlotCornerRadiusProperty =
        AvaloniaProperty.Register<CartesianChart, CornerRadius>(nameof(PlotCornerRadius));

    public static readonly StyledProperty<IBrush> GridLineBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(GridLineBrush), AvioraControlPalette.Border);
    public static readonly StyledProperty<double> GridLineThicknessProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(GridLineThickness), 1.0);
    public static readonly StyledProperty<IReadOnlyList<double>?> GridLineDashArrayProperty =
        AvaloniaProperty.Register<CartesianChart, IReadOnlyList<double>?>(nameof(GridLineDashArray), DefaultGridDashArray);
    public static readonly StyledProperty<bool> ShowGridLinesProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowGridLines), true);
    public static readonly StyledProperty<bool> ShowVerticalGridLinesProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowVerticalGridLines));
    public static readonly StyledProperty<IBrush?> VerticalGridLineBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush?>(nameof(VerticalGridLineBrush));

    public static readonly StyledProperty<bool> ShowAxisLinesProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowAxisLines));
    public static readonly StyledProperty<IBrush> AxisLineBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(AxisLineBrush), AvioraControlPalette.Border);
    public static readonly StyledProperty<double> AxisLineThicknessProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(AxisLineThickness), 1.0);
    public static readonly StyledProperty<bool> ShowZeroBaselineProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowZeroBaseline));
    public static readonly StyledProperty<IBrush?> ZeroBaselineBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush?>(nameof(ZeroBaselineBrush));
    public static readonly StyledProperty<double> ZeroBaselineThicknessProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(ZeroBaselineThickness), 1.0);

    public static readonly StyledProperty<bool> ShowThresholdsProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowThresholds));
    public static readonly StyledProperty<IEnumerable<ChartThreshold>?> ThresholdsProperty =
        AvaloniaProperty.Register<CartesianChart, IEnumerable<ChartThreshold>?>(nameof(Thresholds));
    public static readonly StyledProperty<ThresholdDirection> ThresholdDirectionProperty =
        AvaloniaProperty.Register<CartesianChart, ThresholdDirection>(
            nameof(ThresholdDirection), global::Aviora.Controls.ThresholdDirection.HigherIsMoreSevere);
    public static readonly StyledProperty<bool> ShowThresholdLabelsProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowThresholdLabels), true);
    public static readonly StyledProperty<double> ThresholdLabelFontSizeProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(ThresholdLabelFontSize), 10.0);

    public static readonly StyledProperty<bool> ShowXAxisProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowXAxis), true);
    public static readonly StyledProperty<string?> XAxisLabelsProperty =
        AvaloniaProperty.Register<CartesianChart, string?>(nameof(XAxisLabels));
    public static readonly StyledProperty<IEnumerable<string>?> XAxisLabelsSourceProperty =
        AvaloniaProperty.Register<CartesianChart, IEnumerable<string>?>(nameof(XAxisLabelsSource));
    public static readonly StyledProperty<ChartLabelMode> XAxisLabelModeProperty =
        AvaloniaProperty.Register<CartesianChart, ChartLabelMode>(nameof(XAxisLabelMode), ChartLabelMode.Auto);
    public static readonly StyledProperty<int> XAxisLabelIntervalProperty =
        AvaloniaProperty.Register<CartesianChart, int>(nameof(XAxisLabelInterval), 1);
    public static readonly StyledProperty<IBrush> XAxisTextBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(XAxisTextBrush), AvioraControlPalette.TextMuted);
    public static readonly StyledProperty<double> XAxisFontSizeProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(XAxisFontSize), 10.0);
    public static readonly StyledProperty<double> XAxisHeightProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(XAxisHeight), 26.0);

    public static readonly StyledProperty<bool> ShowYAxisProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowYAxis), true);
    public static readonly StyledProperty<int> GridLineCountProperty =
        AvaloniaProperty.Register<CartesianChart, int>(nameof(GridLineCount), 5);
    public static readonly StyledProperty<string?> YAxisLabelsProperty =
        AvaloniaProperty.Register<CartesianChart, string?>(nameof(YAxisLabels));
    public static readonly StyledProperty<IEnumerable<string>?> YAxisLabelsSourceProperty =
        AvaloniaProperty.Register<CartesianChart, IEnumerable<string>?>(nameof(YAxisLabelsSource));
    public static readonly StyledProperty<double> YAxisWidthProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(YAxisWidth), 44.0);
    public static readonly StyledProperty<double> YAxisFontSizeProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(YAxisFontSize), 10.0);
    public static readonly StyledProperty<IBrush> YAxisTextBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(YAxisTextBrush), AvioraControlPalette.TextMuted);

    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(IsAnimationEnabled), true);
    public static readonly StyledProperty<TimeSpan> AnimationDurationProperty =
        AvaloniaProperty.Register<CartesianChart, TimeSpan>(nameof(AnimationDuration), TimeSpan.FromMilliseconds(320));
    public static readonly StyledProperty<Easing?> AnimationEasingProperty =
        AvaloniaProperty.Register<CartesianChart, Easing?>(nameof(AnimationEasing));
    public static readonly StyledProperty<int> AnimationItemLimitProperty =
        AvaloniaProperty.Register<CartesianChart, int>(nameof(AnimationItemLimit), 200);
    public static readonly StyledProperty<TimeSpan> UpdateThrottleIntervalProperty =
        AvaloniaProperty.Register<CartesianChart, TimeSpan>(nameof(UpdateThrottleInterval), TimeSpan.FromMilliseconds(400));

    public static readonly StyledProperty<ChartDownsampleMode> DownsampleModeProperty =
        AvaloniaProperty.Register<CartesianChart, ChartDownsampleMode>(nameof(DownsampleMode), ChartDownsampleMode.Lttb);
    public static readonly StyledProperty<int> DownsampleThresholdProperty =
        AvaloniaProperty.Register<CartesianChart, int>(nameof(DownsampleThreshold), 500);
    public static readonly StyledProperty<int> MaxDisplayPointsProperty =
        AvaloniaProperty.Register<CartesianChart, int>(nameof(MaxDisplayPoints), 0);

    public static readonly StyledProperty<bool> ShowEmptyTextProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowEmptyText), true);
    public static readonly StyledProperty<string> EmptyTextProperty =
        AvaloniaProperty.Register<CartesianChart, string>(nameof(EmptyText), "No data");
    public static readonly StyledProperty<IBrush> EmptyTextBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(EmptyTextBrush), AvioraControlPalette.TextMuted);
    public static readonly StyledProperty<double> EmptyTextFontSizeProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(EmptyTextFontSize), 12.0);
    public static readonly StyledProperty<IDataTemplate?> EmptyContentTemplateProperty =
        AvaloniaProperty.Register<CartesianChart, IDataTemplate?>(nameof(EmptyContentTemplate));

    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<CartesianChart, int>(nameof(SelectedIndex), -1, defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<IChartDataPoint?> SelectedItemProperty =
        AvaloniaProperty.Register<CartesianChart, IChartDataPoint?>(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<ICommand?> ItemClickCommandProperty =
        AvaloniaProperty.Register<CartesianChart, ICommand?>(nameof(ItemClickCommand));

    public static readonly StyledProperty<bool> IsToolTipEnabledProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(IsToolTipEnabled), true);
    public static readonly StyledProperty<ChartToolTipMode> ToolTipModeProperty =
        AvaloniaProperty.Register<CartesianChart, ChartToolTipMode>(nameof(ToolTipMode), ChartToolTipMode.SinglePoint);
    public static readonly StyledProperty<IBrush> ToolTipBackgroundProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(
            nameof(ToolTipBackground),
            AvioraControlPalette.SurfaceRaised);
    public static readonly StyledProperty<IBrush> ToolTipTextBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(ToolTipTextBrush), AvioraControlPalette.Text);
    public static readonly StyledProperty<double> ToolTipFontSizeProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(ToolTipFontSize), 11.0);
    public static readonly StyledProperty<IDataTemplate?> ToolTipTemplateProperty =
        AvaloniaProperty.Register<CartesianChart, IDataTemplate?>(nameof(ToolTipTemplate));
    public static readonly StyledProperty<IDataTemplate?> SharedToolTipTemplateProperty =
        AvaloniaProperty.Register<CartesianChart, IDataTemplate?>(nameof(SharedToolTipTemplate));
    public static readonly StyledProperty<bool> UsePopupToolTipProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(UsePopupToolTip), false);
    public static readonly StyledProperty<Thickness> ToolTipPaddingProperty =
        AvaloniaProperty.Register<CartesianChart, Thickness>(nameof(ToolTipPadding), new Thickness(7));
    public static readonly StyledProperty<CornerRadius> ToolTipCornerRadiusProperty =
        AvaloniaProperty.Register<CartesianChart, CornerRadius>(nameof(ToolTipCornerRadius), new CornerRadius(4));
    public static readonly StyledProperty<IBrush?> ToolTipBorderBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush?>(nameof(ToolTipBorderBrush));
    public static readonly StyledProperty<Thickness> ToolTipBorderThicknessProperty =
        AvaloniaProperty.Register<CartesianChart, Thickness>(nameof(ToolTipBorderThickness));
    public static readonly StyledProperty<BoxShadows> ToolTipBoxShadowProperty =
        AvaloniaProperty.Register<CartesianChart, BoxShadows>(nameof(ToolTipBoxShadow));
    public static readonly StyledProperty<double> ToolTipHorizontalOffsetProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(ToolTipHorizontalOffset), 10.0);
    public static readonly StyledProperty<double> ToolTipVerticalOffsetProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(ToolTipVerticalOffset), 10.0);
    public static readonly StyledProperty<TimeSpan> ToolTipHideDelayProperty =
        AvaloniaProperty.Register<CartesianChart, TimeSpan>(
            nameof(ToolTipHideDelay), TimeSpan.FromMilliseconds(250), validate: value => value >= TimeSpan.Zero);
    public static readonly StyledProperty<Func<double, string>?> YAxisLabelFormatterProperty =
        AvaloniaProperty.Register<CartesianChart, Func<double, string>?>(nameof(YAxisLabelFormatter));
    public static readonly StyledProperty<Func<IChartDataPoint, string>?> ToolTipFormatterProperty =
        AvaloniaProperty.Register<CartesianChart, Func<IChartDataPoint, string>?>(nameof(ToolTipFormatter));

    public static readonly StyledProperty<ChartCrosshairMode> CrosshairModeProperty =
        AvaloniaProperty.Register<CartesianChart, ChartCrosshairMode>(nameof(CrosshairMode), ChartCrosshairMode.None);
    public static readonly StyledProperty<IBrush> CrosshairBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(CrosshairBrush), AvioraControlPalette.Muted);
    public static readonly StyledProperty<double> CrosshairThicknessProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(CrosshairThickness), 1.0);
    public static readonly StyledProperty<IReadOnlyList<double>?> CrosshairDashArrayProperty =
        AvaloniaProperty.Register<CartesianChart, IReadOnlyList<double>?>(nameof(CrosshairDashArray), DefaultCrosshairDashArray);
    public static readonly StyledProperty<bool> SnapCrosshairToDataPointProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(SnapCrosshairToDataPoint), true);

    public static readonly StyledProperty<bool> ShowLegendProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(ShowLegend));
    public static readonly StyledProperty<ChartLegendPlacement> LegendPlacementProperty =
        AvaloniaProperty.Register<CartesianChart, ChartLegendPlacement>(nameof(LegendPlacement), ChartLegendPlacement.Top);
    public static readonly StyledProperty<bool> IsLegendInteractiveProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(IsLegendInteractive), true);
    public static readonly StyledProperty<double> LegendFontSizeProperty =
        AvaloniaProperty.Register<CartesianChart, double>(nameof(LegendFontSize), 11.0);
    public static readonly StyledProperty<IBrush> LegendTextBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(LegendTextBrush), AvioraControlPalette.Text);
    public static readonly StyledProperty<IDataTemplate?> LegendItemTemplateProperty =
        AvaloniaProperty.Register<CartesianChart, IDataTemplate?>(nameof(LegendItemTemplate));

    public static readonly StyledProperty<bool> IsZoomEnabledProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(IsZoomEnabled));
    public static readonly StyledProperty<bool> IsPanEnabledProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(IsPanEnabled));
    public static readonly StyledProperty<bool> IsBoxZoomEnabledProperty =
        AvaloniaProperty.Register<CartesianChart, bool>(nameof(IsBoxZoomEnabled));
    public static readonly StyledProperty<IBrush> BoxZoomFillBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(BoxZoomFillBrush), DefaultBoxZoomFillBrush);
    public static readonly StyledProperty<IBrush> BoxZoomBorderBrushProperty =
        AvaloniaProperty.Register<CartesianChart, IBrush>(nameof(BoxZoomBorderBrush), AvioraControlPalette.Accent);
    public static readonly StyledProperty<int> MinVisiblePointsProperty =
        AvaloniaProperty.Register<CartesianChart, int>(nameof(MinVisiblePoints), 3);
    public static readonly StyledProperty<double> ZoomStartRatioProperty =
        AvaloniaProperty.Register<CartesianChart, double>(
            nameof(ZoomStartRatio), 0.0, defaultBindingMode: BindingMode.TwoWay, validate: v => double.IsFinite(v) && v >= 0 && v <= 1);
    public static readonly StyledProperty<double> ZoomEndRatioProperty =
        AvaloniaProperty.Register<CartesianChart, double>(
            nameof(ZoomEndRatio), 1.0, defaultBindingMode: BindingMode.TwoWay, validate: v => double.IsFinite(v) && v >= 0 && v <= 1);

    public static readonly StyledProperty<Action<DrawingContext, ChartPlotContext>?> PlotBackgroundRendererProperty =
        AvaloniaProperty.Register<CartesianChart, Action<DrawingContext, ChartPlotContext>?>(nameof(PlotBackgroundRenderer));
    public static readonly StyledProperty<Action<DrawingContext, ChartPlotContext>?> PlotOverlayRendererProperty =
        AvaloniaProperty.Register<CartesianChart, Action<DrawingContext, ChartPlotContext>?>(nameof(PlotOverlayRenderer));

    private sealed class ChartPlotSurface : Control
    {
        private readonly CartesianChart _owner;

        public ChartPlotSurface(CartesianChart owner)
        {
            _owner = owner;
            IsHitTestVisible = false;
        }

        public override void Render(DrawingContext context)
        {
            _owner.RenderChartSurface(context);
        }
    }

    private readonly CompositeChartRenderer _compositeRenderer = new();
    private readonly ChartAnimationController _animation = new();
    private readonly ChartDataObserver _dataObserver;
    private readonly ChartInteractionOverlay _interactionOverlay;
    private readonly ChartToolTipPresenter _toolTip;
    private readonly ChartUpdateScheduler _updateScheduler;
    private readonly WrapPanel _legendHost;
    private readonly ContentControl _emptyHost;
    private readonly HashSet<StyledElement> _ownedLogicalChildren = new(ReferenceEqualityComparer.Instance);
    private readonly List<ChartSeries> _parentedSeries = [];
    private readonly List<ChartAxis> _parentedYAxes = [];
    private readonly List<ChartThreshold> _parentedThresholds = [];
    private ChartAxis? _parentedXAxis;
    private AvaloniaList<ChartSeries> _series = [];
    private AvaloniaList<ChartAxis> _yAxes = [];
    private ChartPlotSurface? _plotSurface;
    private Panel? _templatePlotHost;
    private List<IChartDataPoint> _items = [];
    private TimeSpan? _animationStartTime;
    private bool _animationFrameRequested;
    private bool _isAttached;
    private bool _hasDetached;
    private bool _isSynchronizingSelection;
    private bool _suppressNextObserverSync;
    private bool _isUpdatingZoomRange;
    private Point _pointerPosition;
    private bool _isPointerInPlot;
    private int _hoveredItemIndex = -1;
    private int _hoveredCategoryIndex = -1;
    private InteractionSnapshot _lastInteractionSnapshot;
    private bool _hasLastInteractionSnapshot = true;
    private bool _isPanning;
    private bool _panDragged;
    private Point _panStartPoint;
    private double _panStartZoomStart;
    private double _panStartZoomEnd;
    private bool _isBoxZooming;
    private bool _boxZoomDragged;
    private Point _boxZoomStartPoint;
    private Point _boxZoomCurrentPoint;
    private double _lastTemplatedLegendTopHeight;
    private double _lastTemplatedLegendBottomHeight;
    private bool _templatedLegendDirty = true;

    public CartesianChart()
    {
        _dataObserver = new ChartDataObserver(
            OnObservedCollectionChanged,
            OnObservedItemChanged,
            OnObservedSeriesPropertyChanged,
            OnObservedDataSourceChanged);
        _updateScheduler = new ChartUpdateScheduler(ApplyTargetItems, () => _isAttached);
        _interactionOverlay = new ChartInteractionOverlay(this);
        _toolTip = new ChartToolTipPresenter(this);
        _legendHost = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsVisible = false,
        };
        _emptyHost = new ContentControl
        {
            IsHitTestVisible = false,
            IsVisible = false,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        VisualChildren.Add(_legendHost);
        LogicalChildren.Add(_legendHost);
        VisualChildren.Add(_emptyHost);
        LogicalChildren.Add(_emptyHost);
        VisualChildren.Add(_interactionOverlay);
        VisualChildren.Add(_toolTip.Host);
        LogicalChildren.Add(_toolTip.Host);

        _series.CollectionChanged += OnSeriesCollectionChanged;
        _yAxes.CollectionChanged += OnYAxesCollectionChanged;
        Focusable = true;
        UpdateEmptyPseudoClass();
    }

    static CartesianChart()
    {
        AffectsRender<CartesianChart>(
            BoundsProperty, BackgroundProperty, FontFamilyProperty, FontStyleProperty, FontWeightProperty,
            SeriesProperty, XAxisProperty, YAxesProperty,
            ValuesProperty, ItemsSourceProperty, DataSourceProperty, ValueSelectorProperty,
            LabelSelectorProperty, KeySelectorProperty, ToolTipSelectorProperty, BrushSelectorProperty,
            MinValueProperty, MaxValueProperty, AutoRangeProperty, AutoRangeIncludeZeroProperty,
            AutoRangePaddingRatioProperty, PlotPaddingProperty, PlotBackgroundProperty,
            PlotBorderBrushProperty, PlotBorderThicknessProperty, PlotCornerRadiusProperty,
            GridLineBrushProperty, GridLineThicknessProperty, GridLineDashArrayProperty, ShowGridLinesProperty,
            ShowVerticalGridLinesProperty, VerticalGridLineBrushProperty,
            ShowAxisLinesProperty, AxisLineBrushProperty, AxisLineThicknessProperty,
            ShowZeroBaselineProperty, ZeroBaselineBrushProperty, ZeroBaselineThicknessProperty,
            ShowThresholdsProperty, ThresholdsProperty, ThresholdDirectionProperty,
            ShowThresholdLabelsProperty, ThresholdLabelFontSizeProperty,
            ShowXAxisProperty, XAxisLabelsProperty, XAxisLabelsSourceProperty, XAxisLabelModeProperty,
            XAxisLabelIntervalProperty, XAxisTextBrushProperty, XAxisFontSizeProperty, XAxisHeightProperty,
            ShowYAxisProperty, GridLineCountProperty, YAxisLabelsProperty, YAxisLabelsSourceProperty,
            YAxisWidthProperty, YAxisFontSizeProperty, YAxisTextBrushProperty,
            DownsampleModeProperty, DownsampleThresholdProperty, MaxDisplayPointsProperty,
            ShowEmptyTextProperty, EmptyTextProperty, EmptyTextBrushProperty, EmptyTextFontSizeProperty,
            EmptyContentTemplateProperty,
            SelectedIndexProperty, SelectedItemProperty, YAxisLabelFormatterProperty,
            ShowLegendProperty, LegendPlacementProperty, LegendFontSizeProperty, LegendTextBrushProperty,
            LegendItemTemplateProperty,
            MinVisiblePointsProperty, ZoomStartRatioProperty, ZoomEndRatioProperty,
            PlotBackgroundRendererProperty, PlotOverlayRendererProperty);
    }

    #region Properties
    public AvaloniaList<ChartSeries> Series
    {
        get => _series;
        set
        {
            AvaloniaList<ChartSeries> next = value ?? [];
            if (ReferenceEquals(_series, next))
            {
                return;
            }

            _series.CollectionChanged -= OnSeriesCollectionChanged;
            SetAndRaise(SeriesProperty, ref _series, next);
            _series.CollectionChanged += OnSeriesCollectionChanged;
            _templatedLegendDirty = true;
            SyncSeriesLogicalChildren();
            SubscribeToCollections();
            HandleNewData(immediate: true);
        }
    }

    public ChartAxis? XAxis
    {
        get => GetValue(XAxisProperty);
        set => SetValue(XAxisProperty, value);
    }

    public AvaloniaList<ChartAxis> YAxes
    {
        get => _yAxes;
        set
        {
            AvaloniaList<ChartAxis> next = value ?? [];
            if (ReferenceEquals(_yAxes, next))
            {
                return;
            }

            _yAxes.CollectionChanged -= OnYAxesCollectionChanged;
            SetAndRaise(YAxesProperty, ref _yAxes, next);
            _yAxes.CollectionChanged += OnYAxesCollectionChanged;
            SyncYAxesLogicalChildren();
            SubscribeToCollections();
            InvalidateChart(ChartInvalidationFlags.All);
        }
    }

    public IEnumerable<double>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public IEnumerable<IChartDataPoint>? ItemsSource { get => GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public IEnumerable? DataSource { get => GetValue(DataSourceProperty); set => SetValue(DataSourceProperty, value); }
    public Func<object, double>? ValueSelector { get => GetValue(ValueSelectorProperty); set => SetValue(ValueSelectorProperty, value); }
    public Func<object, string?>? LabelSelector { get => GetValue(LabelSelectorProperty); set => SetValue(LabelSelectorProperty, value); }
    public Func<object, object?>? KeySelector { get => GetValue(KeySelectorProperty); set => SetValue(KeySelectorProperty, value); }
    public Func<object, string?>? ToolTipSelector { get => GetValue(ToolTipSelectorProperty); set => SetValue(ToolTipSelectorProperty, value); }
    public Func<object, IBrush?>? BrushSelector { get => GetValue(BrushSelectorProperty); set => SetValue(BrushSelectorProperty, value); }

    public double MinValue { get => GetValue(MinValueProperty); set => SetValue(MinValueProperty, value); }
    public double MaxValue { get => GetValue(MaxValueProperty); set => SetValue(MaxValueProperty, value); }
    public bool AutoRange { get => GetValue(AutoRangeProperty); set => SetValue(AutoRangeProperty, value); }
    public bool AutoRangeIncludeZero { get => GetValue(AutoRangeIncludeZeroProperty); set => SetValue(AutoRangeIncludeZeroProperty, value); }
    public double AutoRangePaddingRatio { get => GetValue(AutoRangePaddingRatioProperty); set => SetValue(AutoRangePaddingRatioProperty, value); }

    public Thickness PlotPadding { get => GetValue(PlotPaddingProperty); set => SetValue(PlotPaddingProperty, value); }
    public IBrush? PlotBackground { get => GetValue(PlotBackgroundProperty); set => SetValue(PlotBackgroundProperty, value); }
    public IBrush? PlotBorderBrush { get => GetValue(PlotBorderBrushProperty); set => SetValue(PlotBorderBrushProperty, value); }
    public Thickness PlotBorderThickness { get => GetValue(PlotBorderThicknessProperty); set => SetValue(PlotBorderThicknessProperty, value); }
    public CornerRadius PlotCornerRadius { get => GetValue(PlotCornerRadiusProperty); set => SetValue(PlotCornerRadiusProperty, value); }

    public IBrush GridLineBrush { get => GetValue(GridLineBrushProperty); set => SetValue(GridLineBrushProperty, value); }
    public double GridLineThickness { get => GetValue(GridLineThicknessProperty); set => SetValue(GridLineThicknessProperty, value); }
    public IReadOnlyList<double>? GridLineDashArray { get => GetValue(GridLineDashArrayProperty); set => SetValue(GridLineDashArrayProperty, value); }
    public bool ShowGridLines { get => GetValue(ShowGridLinesProperty); set => SetValue(ShowGridLinesProperty, value); }
    public bool ShowVerticalGridLines { get => GetValue(ShowVerticalGridLinesProperty); set => SetValue(ShowVerticalGridLinesProperty, value); }
    public IBrush? VerticalGridLineBrush { get => GetValue(VerticalGridLineBrushProperty); set => SetValue(VerticalGridLineBrushProperty, value); }

    public bool ShowAxisLines { get => GetValue(ShowAxisLinesProperty); set => SetValue(ShowAxisLinesProperty, value); }
    public IBrush AxisLineBrush { get => GetValue(AxisLineBrushProperty); set => SetValue(AxisLineBrushProperty, value); }
    public double AxisLineThickness { get => GetValue(AxisLineThicknessProperty); set => SetValue(AxisLineThicknessProperty, value); }
    public bool ShowZeroBaseline { get => GetValue(ShowZeroBaselineProperty); set => SetValue(ShowZeroBaselineProperty, value); }
    public IBrush? ZeroBaselineBrush { get => GetValue(ZeroBaselineBrushProperty); set => SetValue(ZeroBaselineBrushProperty, value); }
    public double ZeroBaselineThickness { get => GetValue(ZeroBaselineThicknessProperty); set => SetValue(ZeroBaselineThicknessProperty, value); }

    public bool ShowThresholds { get => GetValue(ShowThresholdsProperty); set => SetValue(ShowThresholdsProperty, value); }
    public IEnumerable<ChartThreshold>? Thresholds { get => GetValue(ThresholdsProperty); set => SetValue(ThresholdsProperty, value); }
    public ThresholdDirection ThresholdDirection { get => GetValue(ThresholdDirectionProperty); set => SetValue(ThresholdDirectionProperty, value); }
    public bool ShowThresholdLabels { get => GetValue(ShowThresholdLabelsProperty); set => SetValue(ShowThresholdLabelsProperty, value); }
    public double ThresholdLabelFontSize { get => GetValue(ThresholdLabelFontSizeProperty); set => SetValue(ThresholdLabelFontSizeProperty, value); }

    public bool ShowXAxis { get => GetValue(ShowXAxisProperty); set => SetValue(ShowXAxisProperty, value); }
    public string? XAxisLabels { get => GetValue(XAxisLabelsProperty); set => SetValue(XAxisLabelsProperty, value); }
    public IEnumerable<string>? XAxisLabelsSource { get => GetValue(XAxisLabelsSourceProperty); set => SetValue(XAxisLabelsSourceProperty, value); }
    public ChartLabelMode XAxisLabelMode { get => GetValue(XAxisLabelModeProperty); set => SetValue(XAxisLabelModeProperty, value); }
    public int XAxisLabelInterval { get => GetValue(XAxisLabelIntervalProperty); set => SetValue(XAxisLabelIntervalProperty, value); }
    public IBrush XAxisTextBrush { get => GetValue(XAxisTextBrushProperty); set => SetValue(XAxisTextBrushProperty, value); }
    public double XAxisFontSize { get => GetValue(XAxisFontSizeProperty); set => SetValue(XAxisFontSizeProperty, value); }
    public double XAxisHeight { get => GetValue(XAxisHeightProperty); set => SetValue(XAxisHeightProperty, value); }

    public bool ShowYAxis { get => GetValue(ShowYAxisProperty); set => SetValue(ShowYAxisProperty, value); }
    public int GridLineCount { get => GetValue(GridLineCountProperty); set => SetValue(GridLineCountProperty, value); }
    public string? YAxisLabels { get => GetValue(YAxisLabelsProperty); set => SetValue(YAxisLabelsProperty, value); }
    public IEnumerable<string>? YAxisLabelsSource { get => GetValue(YAxisLabelsSourceProperty); set => SetValue(YAxisLabelsSourceProperty, value); }
    public double YAxisWidth { get => GetValue(YAxisWidthProperty); set => SetValue(YAxisWidthProperty, value); }
    public double YAxisFontSize { get => GetValue(YAxisFontSizeProperty); set => SetValue(YAxisFontSizeProperty, value); }
    public IBrush YAxisTextBrush { get => GetValue(YAxisTextBrushProperty); set => SetValue(YAxisTextBrushProperty, value); }

    public bool IsAnimationEnabled { get => GetValue(IsAnimationEnabledProperty); set => SetValue(IsAnimationEnabledProperty, value); }
    public TimeSpan AnimationDuration { get => GetValue(AnimationDurationProperty); set => SetValue(AnimationDurationProperty, value); }
    public Easing? AnimationEasing { get => GetValue(AnimationEasingProperty); set => SetValue(AnimationEasingProperty, value); }
    public int AnimationItemLimit { get => GetValue(AnimationItemLimitProperty); set => SetValue(AnimationItemLimitProperty, value); }
    public TimeSpan UpdateThrottleInterval { get => GetValue(UpdateThrottleIntervalProperty); set => SetValue(UpdateThrottleIntervalProperty, value); }

    public ChartDownsampleMode DownsampleMode { get => GetValue(DownsampleModeProperty); set => SetValue(DownsampleModeProperty, value); }
    public int DownsampleThreshold { get => GetValue(DownsampleThresholdProperty); set => SetValue(DownsampleThresholdProperty, value); }
    public int MaxDisplayPoints { get => GetValue(MaxDisplayPointsProperty); set => SetValue(MaxDisplayPointsProperty, value); }

    public bool ShowEmptyText { get => GetValue(ShowEmptyTextProperty); set => SetValue(ShowEmptyTextProperty, value); }
    public string EmptyText { get => GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }
    public IBrush EmptyTextBrush { get => GetValue(EmptyTextBrushProperty); set => SetValue(EmptyTextBrushProperty, value); }
    public double EmptyTextFontSize { get => GetValue(EmptyTextFontSizeProperty); set => SetValue(EmptyTextFontSizeProperty, value); }
    public IDataTemplate? EmptyContentTemplate { get => GetValue(EmptyContentTemplateProperty); set => SetValue(EmptyContentTemplateProperty, value); }

    public int SelectedIndex { get => GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }
    public IChartDataPoint? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
    public ICommand? ItemClickCommand { get => GetValue(ItemClickCommandProperty); set => SetValue(ItemClickCommandProperty, value); }

    public bool IsToolTipEnabled { get => GetValue(IsToolTipEnabledProperty); set => SetValue(IsToolTipEnabledProperty, value); }
    public ChartToolTipMode ToolTipMode { get => GetValue(ToolTipModeProperty); set => SetValue(ToolTipModeProperty, value); }
    public IBrush ToolTipBackground { get => GetValue(ToolTipBackgroundProperty); set => SetValue(ToolTipBackgroundProperty, value); }
    public IBrush ToolTipTextBrush { get => GetValue(ToolTipTextBrushProperty); set => SetValue(ToolTipTextBrushProperty, value); }
    public double ToolTipFontSize { get => GetValue(ToolTipFontSizeProperty); set => SetValue(ToolTipFontSizeProperty, value); }
    public IDataTemplate? ToolTipTemplate { get => GetValue(ToolTipTemplateProperty); set => SetValue(ToolTipTemplateProperty, value); }
    public IDataTemplate? SharedToolTipTemplate { get => GetValue(SharedToolTipTemplateProperty); set => SetValue(SharedToolTipTemplateProperty, value); }
    public bool UsePopupToolTip { get => GetValue(UsePopupToolTipProperty); set => SetValue(UsePopupToolTipProperty, value); }
    public Thickness ToolTipPadding { get => GetValue(ToolTipPaddingProperty); set => SetValue(ToolTipPaddingProperty, value); }
    public CornerRadius ToolTipCornerRadius { get => GetValue(ToolTipCornerRadiusProperty); set => SetValue(ToolTipCornerRadiusProperty, value); }
    public IBrush? ToolTipBorderBrush { get => GetValue(ToolTipBorderBrushProperty); set => SetValue(ToolTipBorderBrushProperty, value); }
    public Thickness ToolTipBorderThickness { get => GetValue(ToolTipBorderThicknessProperty); set => SetValue(ToolTipBorderThicknessProperty, value); }
    public BoxShadows ToolTipBoxShadow { get => GetValue(ToolTipBoxShadowProperty); set => SetValue(ToolTipBoxShadowProperty, value); }
    public double ToolTipHorizontalOffset { get => GetValue(ToolTipHorizontalOffsetProperty); set => SetValue(ToolTipHorizontalOffsetProperty, value); }
    public double ToolTipVerticalOffset { get => GetValue(ToolTipVerticalOffsetProperty); set => SetValue(ToolTipVerticalOffsetProperty, value); }
    public TimeSpan ToolTipHideDelay { get => GetValue(ToolTipHideDelayProperty); set => SetValue(ToolTipHideDelayProperty, value); }
    public Func<double, string>? YAxisLabelFormatter { get => GetValue(YAxisLabelFormatterProperty); set => SetValue(YAxisLabelFormatterProperty, value); }
    public Func<IChartDataPoint, string>? ToolTipFormatter { get => GetValue(ToolTipFormatterProperty); set => SetValue(ToolTipFormatterProperty, value); }

    public ChartCrosshairMode CrosshairMode { get => GetValue(CrosshairModeProperty); set => SetValue(CrosshairModeProperty, value); }
    public IBrush CrosshairBrush { get => GetValue(CrosshairBrushProperty); set => SetValue(CrosshairBrushProperty, value); }
    public double CrosshairThickness { get => GetValue(CrosshairThicknessProperty); set => SetValue(CrosshairThicknessProperty, value); }
    public IReadOnlyList<double>? CrosshairDashArray { get => GetValue(CrosshairDashArrayProperty); set => SetValue(CrosshairDashArrayProperty, value); }
    public bool SnapCrosshairToDataPoint { get => GetValue(SnapCrosshairToDataPointProperty); set => SetValue(SnapCrosshairToDataPointProperty, value); }

    public bool ShowLegend { get => GetValue(ShowLegendProperty); set => SetValue(ShowLegendProperty, value); }
    public ChartLegendPlacement LegendPlacement { get => GetValue(LegendPlacementProperty); set => SetValue(LegendPlacementProperty, value); }
    public bool IsLegendInteractive { get => GetValue(IsLegendInteractiveProperty); set => SetValue(IsLegendInteractiveProperty, value); }
    public double LegendFontSize { get => GetValue(LegendFontSizeProperty); set => SetValue(LegendFontSizeProperty, value); }
    public IBrush LegendTextBrush { get => GetValue(LegendTextBrushProperty); set => SetValue(LegendTextBrushProperty, value); }
    public IDataTemplate? LegendItemTemplate { get => GetValue(LegendItemTemplateProperty); set => SetValue(LegendItemTemplateProperty, value); }

    public bool IsZoomEnabled { get => GetValue(IsZoomEnabledProperty); set => SetValue(IsZoomEnabledProperty, value); }
    public bool IsPanEnabled { get => GetValue(IsPanEnabledProperty); set => SetValue(IsPanEnabledProperty, value); }
    public bool IsBoxZoomEnabled { get => GetValue(IsBoxZoomEnabledProperty); set => SetValue(IsBoxZoomEnabledProperty, value); }
    public IBrush BoxZoomFillBrush { get => GetValue(BoxZoomFillBrushProperty); set => SetValue(BoxZoomFillBrushProperty, value); }
    public IBrush BoxZoomBorderBrush { get => GetValue(BoxZoomBorderBrushProperty); set => SetValue(BoxZoomBorderBrushProperty, value); }
    public int MinVisiblePoints { get => GetValue(MinVisiblePointsProperty); set => SetValue(MinVisiblePointsProperty, value); }
    public double ZoomStartRatio { get => GetValue(ZoomStartRatioProperty); set => SetValue(ZoomStartRatioProperty, value); }
    public double ZoomEndRatio { get => GetValue(ZoomEndRatioProperty); set => SetValue(ZoomEndRatioProperty, value); }

    public Action<DrawingContext, ChartPlotContext>? PlotBackgroundRenderer { get => GetValue(PlotBackgroundRendererProperty); set => SetValue(PlotBackgroundRendererProperty, value); }
    public Action<DrawingContext, ChartPlotContext>? PlotOverlayRenderer { get => GetValue(PlotOverlayRendererProperty); set => SetValue(PlotOverlayRendererProperty, value); }
    #endregion

    protected IReadOnlyList<IChartDataPoint> ChartItems => _items;

    protected IReadOnlyList<double> AnimatedValues => _animation.Values;

    internal IReadOnlyList<double> CurrentAnimatedValues => AnimatedValues;

    internal bool IsAnimationRunning => _animation.IsAnimating;

    internal Size RenderSurfaceSize =>
        _plotSurface != null && _plotSurface.Bounds.Width > 0 && _plotSurface.Bounds.Height > 0
            ? _plotSurface.Bounds.Size
            : Bounds.Size;

    internal (int Collections, int Items, int AvaloniaObjects) GetObservedCounts() =>
        (_dataObserver.ObservedCollectionCount, _dataObserver.ObservedItemCount, _dataObserver.ObservedAvaloniaObjectCount);

    internal Border ToolTipPresenter => _toolTip.Visual;

    internal Popup? ToolTipPopup => _toolTip.Popup;

    internal Control ToolTipHost => _toolTip.Host;

    internal Control InteractionOverlay => _interactionOverlay;

    internal Panel LegendHost => _legendHost;

    internal ContentControl EmptyHost => _emptyHost;

    internal int StaticRenderCount { get; private set; }

    internal int InteractionOverlayInvalidationCount { get; private set; }

    internal int InteractionOverlayRenderCount => _interactionOverlay.RenderCount;

    internal IReadOnlyList<IChartDataPoint> CurrentChartItems => _items;

    internal Point? HoverPosition => _isPointerInPlot ? _pointerPosition : null;

    internal int HoveredItemIndex => _hoveredItemIndex;

    internal int HoveredCategoryIndex => _hoveredCategoryIndex;

    internal Rect? BoxZoomSelectionRect
    {
        get
        {
            if (!_isBoxZooming || !_boxZoomDragged)
            {
                return null;
            }

            Rect plot = GetCurrentPlotBounds();
            if (plot.Width <= 0 || plot.Height <= 0)
            {
                return null;
            }

            double left = Math.Clamp(Math.Min(_boxZoomStartPoint.X, _boxZoomCurrentPoint.X), plot.Left, plot.Right);
            double right = Math.Clamp(Math.Max(_boxZoomStartPoint.X, _boxZoomCurrentPoint.X), plot.Left, plot.Right);
            return new Rect(left, plot.Top, Math.Max(0, right - left), plot.Height);
        }
    }

    /// <summary>
    /// Atomically updates the visible horizontal zoom window to [<paramref name="minX"/>, <paramref name="maxX"/>]
    /// (normalized to <c>[0, 1]</c>), validating bounds and triggering a single layout and render invalidation.
    /// </summary>
    public void SetZoomRange(double minX, double maxX)
    {
        double start = double.IsFinite(minX) ? Math.Clamp(minX, 0.0, 1.0) : 0.0;
        double end = double.IsFinite(maxX) ? Math.Clamp(maxX, 0.0, 1.0) : 1.0;
        if (start > end)
        {
            (start, end) = (end, start);
        }

        int categoryCount = GetCurrentCategoryCount();
        int minVisible = Math.Max(1, MinVisiblePoints);
        if (categoryCount > minVisible)
        {
            double minSpan = Math.Min(1.0, (double)minVisible / categoryCount);
            if (end - start < minSpan)
            {
                double center = (start + end) * 0.5;
                start = Math.Clamp(center - (minSpan * 0.5), 0.0, Math.Max(0.0, 1.0 - minSpan));
                end = Math.Min(1.0, start + minSpan);
            }
        }
        else if (end <= start)
        {
            if (start >= 1.0)
            {
                start = 0.0;
                end = 1.0;
            }
            else
            {
                end = Math.Min(1.0, start + 1e-6);
            }
        }

        bool startChanged = Math.Abs(ZoomStartRatio - start) > 1e-12;
        bool endChanged = Math.Abs(ZoomEndRatio - end) > 1e-12;
        if (!startChanged && !endChanged)
        {
            return;
        }

        _isUpdatingZoomRange = true;
        try
        {
            SetCurrentValue(ZoomStartRatioProperty, start);
            SetCurrentValue(ZoomEndRatioProperty, end);
        }
        finally
        {
            _isUpdatingZoomRange = false;
        }

        UpdateZoomedPseudoClass();
        InvalidateChart(ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry);
    }

    /// <summary>Resets the zoom range back to show the full dataset.</summary>
    public void ResetZoom() => SetZoomRange(0.0, 1.0);

    /// <summary>Applies a <see cref="ChartZoomOptions"/> configuration to this chart.</summary>
    public void ApplyZoomOptions(ChartZoomOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        IsZoomEnabled = options.IsZoomEnabled;
        IsPanEnabled = options.IsPanEnabled;
        IsBoxZoomEnabled = options.IsBoxZoomEnabled;
        MinVisiblePoints = Math.Max(1, options.MinVisiblePoints);
    }

    /// <summary>Returns the current <see cref="ChartPlotContext"/> reflecting plot bounds and resolved axis scales.</summary>
    public virtual ChartPlotContext GetPlotContext() =>
        _compositeRenderer.CreatePlotContext(this, _items);

    internal IReadOnlyList<ChartSeries> GetActiveSeriesSnapshot() => _series;

    protected virtual IBrush GetDefaultSeriesBrush(ChartSeries series) => AvioraControlPalette.Accent;

    protected virtual List<IChartDataPoint> BuildChartItems() =>
        _series.Count > 0
            ? ChartDataPipeline.BuildSeriesItems(_series)
            : ChartDataPipeline.BuildItems(
                ItemsSource,
                DataSource,
                ValueSelector,
                LabelSelector,
                KeySelector,
                ToolTipSelector,
                BrushSelector,
                Values,
                XAxisLabelsSource,
                XAxisLabels);

    protected virtual IEnumerable<object?> GetAdditionalObservedCollections()
    {
        foreach (ChartSeries? series in _series)
        {
            if (series == null || series.DataSource != null)
            {
                continue;
            }

            yield return series.ItemsSource ?? (object?)series.Values;
        }
    }

    protected virtual IEnumerable<AvaloniaObject?> GetAdditionalObservedObjects()
    {
        foreach (ChartSeries? series in _series)
        {
            if (series != null)
            {
                yield return series;
            }
        }

        if (XAxis != null)
        {
            yield return XAxis;
        }

        foreach (ChartAxis? axis in _yAxes)
        {
            if (axis != null)
            {
                yield return axis;
            }
        }

        if (Thresholds != null)
        {
            foreach (ChartThreshold? threshold in Thresholds)
            {
                if (threshold != null)
                {
                    yield return threshold;
                }
            }
        }
    }

    protected virtual IEnumerable<IChartDataSource?> GetAdditionalObservedDataSources()
    {
        foreach (ChartSeries? series in _series)
        {
            if (series?.DataSource != null)
            {
                yield return series.DataSource;
            }
        }
    }

    protected virtual bool IsItemCollection(object? collection)
    {
        if (ReferenceEquals(collection, ItemsSource) ||
            ReferenceEquals(collection, DataSource) ||
            ReferenceEquals(collection, Values))
        {
            return true;
        }

        foreach (ChartSeries? series in _series)
        {
            if (series != null &&
                series.DataSource == null &&
                (ReferenceEquals(collection, series.ItemsSource) ||
                 (series.ItemsSource == null && ReferenceEquals(collection, series.Values))))
            {
                return true;
            }
        }

        return false;
    }

    internal virtual bool TryApplyIncrementalDataChange(
        List<IChartDataPoint> currentItems,
        object? sender,
        ChartDataObserver.CollectionChangeInfo change) =>
        _series.Count > 0
            ? ChartDataPipeline.TryApplyIncrementalSeries(currentItems, _series, sender, change)
            : ChartDataPipeline.TryApplyIncrementalSingleSeries(
                currentItems,
                sender,
                change,
                ItemsSource,
                DataSource,
                ValueSelector,
                LabelSelector,
                KeySelector,
                ToolTipSelector,
                BrushSelector,
                Values,
                XAxisLabelsSource,
                XAxisLabels);

    internal virtual IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> GetSeriesMetadata()
    {
        if (_series.Count == 0)
        {
            return [];
        }

        var result = new List<ChartDataPipeline.ChartSeriesMeta>(_series.Count);
        for (int index = 0; index < _series.Count; index++)
        {
            ChartSeries? series = _series[index];
            if (series == null)
            {
                continue;
            }

            IBrush brush = series.LegendBrush
                           ?? (series is LineChartSeries ls ? ls.PointBrush : null)
                           ?? GetDefaultSeriesBrush(series);
            result.Add(new ChartDataPipeline.ChartSeriesMeta(
                index,
                string.IsNullOrWhiteSpace(series.Title) ? $"Series {index + 1}" : series.Title!,
                brush,
                series.IsVisible,
                series,
                series.YAxisKey));
        }

        return result;
    }

    internal virtual ChartRenderState? TryGetCurrentRenderState(IReadOnlyList<IChartDataPoint> items) =>
        ReferenceEquals(items, ChartItems) ? _compositeRenderer.GetOrEnsureState(this, items) : null;

    internal virtual bool HasHoverVisuals() => CrosshairMode != ChartCrosshairMode.None || (_isBoxZooming && _boxZoomDragged);

    internal virtual bool HasHoverItemVisuals() => false;

    internal virtual bool HasHoverCategoryVisuals() => false;

    internal virtual Point? GetCurrentCrosshairSnapPoint(int hoveredItemIndex) =>
        _compositeRenderer.GetCrosshairSnapPoint(this, ChartItems, AnimatedValues, hoveredItemIndex);

    internal virtual bool IsInteractionOverlayProperty(AvaloniaProperty property) =>
        property == CrosshairModeProperty ||
        property == CrosshairBrushProperty ||
        property == CrosshairThicknessProperty ||
        property == CrosshairDashArrayProperty ||
        property == SnapCrosshairToDataPointProperty ||
        property == BoxZoomFillBrushProperty ||
        property == BoxZoomBorderBrushProperty;

    internal virtual bool IsSeriesDataAffectingProperty(AvaloniaProperty property) =>
        property == ChartSeries.ItemsSourceProperty ||
        property == ChartSeries.ValuesProperty ||
        property == ChartSeries.DataSourceProperty ||
        property == ChartSeries.ValueSelectorProperty ||
        property == ChartSeries.LabelSelectorProperty ||
        property == ChartSeries.KeySelectorProperty ||
        property == ChartSeries.ToolTipSelectorProperty ||
        property == ChartSeries.BrushSelectorProperty ||
        property == ChartSeries.IsVisibleProperty;

    internal virtual string? ResolveCategoryLabel(int categoryIndex, string? fallback)
    {
        List<string> labels = ChartDataPipeline.ResolveLabels(XAxisLabelsSource, XAxisLabels);
        if (categoryIndex >= 0 && categoryIndex < labels.Count && !string.IsNullOrWhiteSpace(labels[categoryIndex]))
        {
            return labels[categoryIndex];
        }

        return fallback;
    }

    internal (double TopHeight, double BottomHeight) MeasureTemplatedLegend(
        IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> seriesMeta)
    {
        if (!ShowLegend || LegendItemTemplate == null || seriesMeta.Count == 0)
        {
            return (0, 0);
        }

        return (_lastTemplatedLegendTopHeight, _lastTemplatedLegendBottomHeight);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        DetachPlotSurface();

        if (Template != null)
        {
            _plotSurface ??= new ChartPlotSurface(this);
            Panel? plotHost = e.NameScope.Find<Panel>(PartPlotHost);
            if (plotHost != null)
            {
                _templatePlotHost = plotHost;
                plotHost.Children.Add(_plotSurface);
            }
            else
            {
                VisualChildren.Add(_plotSurface);
            }
        }

        EnsureOverlayVisualOrder();
        InvalidateChart(ChartInvalidationFlags.All);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TemplateProperty && Template == null)
        {
            DetachPlotSurface();
        }

        if (change.Property == XAxisProperty)
        {
            SyncXAxisLogicalChild();
            SubscribeToCollections();
            InvalidateChart(ChartInvalidationFlags.All);
            return;
        }

        if (change.Property == ZoomStartRatioProperty || change.Property == ZoomEndRatioProperty)
        {
            UpdateZoomedPseudoClass();
            if (_isUpdatingZoomRange)
            {
                return;
            }
        }

        if (change.Property == EmptyContentTemplateProperty ||
            change.Property == EmptyTextProperty ||
            change.Property == ShowEmptyTextProperty)
        {
            SyncEmptyHost();
        }

        if (change.Property == LegendItemTemplateProperty ||
            change.Property == ShowLegendProperty ||
            change.Property == LegendPlacementProperty ||
            change.Property == IsLegendInteractiveProperty)
        {
            _templatedLegendDirty = true;
            if (!ShowLegend || LegendItemTemplate == null)
            {
                _legendHost.IsVisible = false;
                _legendHost.Children.Clear();
                _lastTemplatedLegendTopHeight = 0;
                _lastTemplatedLegendBottomHeight = 0;
            }

            InvalidateMeasure();
            InvalidateArrange();
        }

        if (ChartToolTipPresenter.IsProperty(change.Property))
        {
            _toolTip.ApplyStyle();
            _toolTip.Refresh(_items);
        }

        if (IsDataSourceProperty(change.Property))
        {
            SubscribeToCollections();
            HandleNewData(immediate: true);
            return;
        }

        if (change.Property == XAxisLabelsSourceProperty ||
            change.Property == YAxisLabelsSourceProperty ||
            change.Property == ThresholdsProperty)
        {
            if (change.Property == ThresholdsProperty)
            {
                SyncThresholdLogicalChildren();
            }

            SubscribeToCollections();
            ChartInvalidationFlags sourceFlags = ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry;
            if (change.Property == ThresholdsProperty)
            {
                sourceFlags |= ChartInvalidationFlags.VisualOnly;
            }

            InvalidateChart(sourceFlags);
            return;
        }

        if (IsInteractionOverlayProperty(change.Property))
        {
            ChartInvalidationFlags overlayFlags = ClassifyPropertyInvalidation(change.Property);
            if (overlayFlags != ChartInvalidationFlags.None)
            {
                InvalidateChartState(overlayFlags);
            }

            ResetAndInvalidateInteractionOverlay();
            return;
        }

        if (change.Property == IsAnimationEnabledProperty && !IsAnimationEnabled)
        {
            CompleteAnimation();
        }
        else if (change.Property == UpdateThrottleIntervalProperty)
        {
            _updateScheduler.Flush();
        }
        else if (change.Property == SelectedIndexProperty)
        {
            SynchronizeSelectionFromIndex();
        }
        else if (change.Property == SelectedItemProperty)
        {
            SynchronizeSelectionFromItem();
        }

        ChartInvalidationFlags flags = ClassifyPropertyInvalidation(change.Property);
        if (flags != ChartInvalidationFlags.None)
        {
            InvalidateChartState(flags);
            InvalidatePlotSurface();
            InvalidateInteractionOverlayIfActive();
        }
    }

    internal virtual ChartInvalidationFlags ClassifyPropertyInvalidation(AvaloniaProperty property)
    {
        if (property == FontFamilyProperty ||
            property == FontStyleProperty ||
            property == FontWeightProperty ||
            property == XAxisFontSizeProperty ||
            property == YAxisFontSizeProperty ||
            property == ThresholdLabelFontSizeProperty ||
            property == EmptyTextFontSizeProperty ||
            property == LegendFontSizeProperty ||
            property == XAxisTextBrushProperty ||
            property == YAxisTextBrushProperty ||
            property == EmptyTextBrushProperty ||
            property == LegendTextBrushProperty)
        {
            return ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry | ChartInvalidationFlags.TextCache;
        }

        if (property == BoundsProperty ||
            property == SeriesProperty ||
            property == XAxisProperty ||
            property == YAxesProperty ||
            property == MinValueProperty ||
            property == MaxValueProperty ||
            property == AutoRangeProperty ||
            property == AutoRangeIncludeZeroProperty ||
            property == AutoRangePaddingRatioProperty ||
            property == PlotPaddingProperty ||
            property == ShowThresholdsProperty ||
            property == ThresholdDirectionProperty ||
            property == ShowThresholdLabelsProperty ||
            property == ShowXAxisProperty ||
            property == XAxisLabelsProperty ||
            property == XAxisLabelModeProperty ||
            property == XAxisLabelIntervalProperty ||
            property == XAxisHeightProperty ||
            property == ShowYAxisProperty ||
            property == GridLineCountProperty ||
            property == YAxisLabelsProperty ||
            property == YAxisWidthProperty ||
            property == YAxisLabelFormatterProperty ||
            property == ShowLegendProperty ||
            property == LegendPlacementProperty ||
            property == LegendItemTemplateProperty ||
            property == MinVisiblePointsProperty ||
            property == ZoomStartRatioProperty ||
            property == ZoomEndRatioProperty ||
            property == DownsampleModeProperty ||
            property == DownsampleThresholdProperty ||
            property == MaxDisplayPointsProperty)
        {
            return ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry;
        }

        if (property == SelectedIndexProperty ||
            property == SelectedItemProperty ||
            property == BackgroundProperty ||
            property == GridLineBrushProperty ||
            property == GridLineThicknessProperty ||
            property == GridLineDashArrayProperty ||
            property == ShowGridLinesProperty ||
            property == ShowVerticalGridLinesProperty ||
            property == VerticalGridLineBrushProperty ||
            property == ShowAxisLinesProperty ||
            property == AxisLineBrushProperty ||
            property == AxisLineThicknessProperty ||
            property == ShowZeroBaselineProperty ||
            property == ZeroBaselineBrushProperty ||
            property == ZeroBaselineThicknessProperty ||
            property == PlotBackgroundProperty ||
            property == PlotBorderBrushProperty ||
            property == PlotBorderThicknessProperty ||
            property == PlotCornerRadiusProperty ||
            property == CrosshairModeProperty ||
            property == CrosshairBrushProperty ||
            property == CrosshairThicknessProperty ||
            property == CrosshairDashArrayProperty ||
            property == SnapCrosshairToDataPointProperty ||
            property == BoxZoomFillBrushProperty ||
            property == BoxZoomBorderBrushProperty ||
            property == ShowEmptyTextProperty ||
            property == EmptyTextProperty ||
            property == EmptyContentTemplateProperty ||
            property == PlotBackgroundRendererProperty ||
            property == PlotOverlayRendererProperty)
        {
            return ChartInvalidationFlags.VisualOnly;
        }

        return ChartInvalidationFlags.None;
    }

    private static bool IsDataSourceProperty(AvaloniaProperty property) =>
        property == ValuesProperty ||
        property == ItemsSourceProperty ||
        property == DataSourceProperty ||
        property == ValueSelectorProperty ||
        property == LabelSelectorProperty ||
        property == KeySelectorProperty ||
        property == ToolTipSelectorProperty ||
        property == BrushSelectorProperty;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        _hasDetached = false;
        SyncSeriesLogicalChildren();
        SyncXAxisLogicalChild();
        SyncYAxesLogicalChildren();
        SyncThresholdLogicalChildren();
        SubscribeToCollections();
        _updateScheduler.ResetThrottle();
        HandleNewData(immediate: true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _isAttached = false;
        _hasDetached = true;
        _animation.Stop();
        _animationStartTime = null;
        _animationFrameRequested = false;
        _isPanning = false;
        _isBoxZooming = false;
        _boxZoomDragged = false;
        PseudoClasses.Set(PseudoClassPanning, false);
        PseudoClasses.Set(PseudoClassBoxZooming, false);
        _isPointerInPlot = false;
        _hoveredItemIndex = -1;
        _hoveredCategoryIndex = -1;
        _lastInteractionSnapshot = default;
        _hasLastInteractionSnapshot = true;
        _toolTip.Hide();
        _dataObserver.Dispose();
        _updateScheduler.Stop();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point pos = e.GetPosition(this);

        if (_isBoxZooming)
        {
            Rect plot = GetCurrentPlotBounds();
            _boxZoomCurrentPoint = new Point(
                Math.Clamp(pos.X, plot.Left, plot.Right),
                Math.Clamp(pos.Y, plot.Top, plot.Bottom));
            if (!_boxZoomDragged && Math.Abs(_boxZoomCurrentPoint.X - _boxZoomStartPoint.X) >= 4.0)
            {
                _boxZoomDragged = true;
                _toolTip.Hide();
            }

            if (_boxZoomDragged)
            {
                InvalidateInteractionOverlay();
                e.Handled = true;
            }

            return;
        }

        if (_isPanning)
        {
            Rect plot = GetCurrentPlotBounds();
            double dx = pos.X - _panStartPoint.X;
            if (!_panDragged && Math.Abs(dx) >= 4.0)
            {
                _panDragged = true;
                _toolTip.Hide();
            }

            if (_panDragged && plot.Width > 0)
            {
                double span = _panStartZoomEnd - _panStartZoomStart;
                double direction = XAxis?.IsInverted == true ? 1.0 : -1.0;
                double deltaRatio = direction * (dx / plot.Width) * span;
                double newStart = Math.Clamp(_panStartZoomStart + deltaRatio, 0.0, Math.Max(0.0, 1.0 - span));
                SetZoomRange(newStart, newStart + span);
                e.Handled = true;
            }

            return;
        }

        _pointerPosition = pos;
        Rect currentPlot = GetCurrentPlotBounds();
        _isPointerInPlot = currentPlot.Contains(pos);
        _hoveredItemIndex = HitTestDataPoint(_pointerPosition);
        _hoveredCategoryIndex = HitTestCategory(_pointerPosition);

        if (_toolTip.Update(_hoveredItemIndex, _pointerPosition))
        {
            _toolTip.Refresh(_items);
        }

        UpdateInteractionOverlay(currentPlot);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointerPosition = e.GetPosition(this);
        _isPointerInPlot = false;
        _hoveredItemIndex = -1;
        _hoveredCategoryIndex = -1;
        _toolTip.Clear();
        _toolTip.RequestHide(reevaluatePointer: IsPointerWithinChart());
        ClearInteractionOverlay();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (e.Handled || !IsZoomEnabled || Math.Abs(e.Delta.Y) <= double.Epsilon)
        {
            return;
        }

        Point pos = e.GetPosition(this);
        Rect plot = GetCurrentPlotBounds();
        int categoryCount = GetCurrentCategoryCount();
        int minVisible = Math.Max(1, MinVisiblePoints);
        if (plot.Width <= 0 || !plot.Contains(pos) || categoryCount <= minVisible)
        {
            return;
        }

        double anchor = Math.Clamp((pos.X - plot.Left) / plot.Width, 0.0, 1.0);
        if (XAxis?.IsInverted == true)
        {
            anchor = 1.0 - anchor;
        }

        double span = Math.Max(1e-6, ZoomEndRatio - ZoomStartRatio);
        double factor = e.Delta.Y > 0 ? 0.8 : 1.25;
        double minSpan = Math.Min(1.0, (double)minVisible / categoryCount);
        double newSpan = Math.Clamp(span * factor, minSpan, 1.0);
        double focus = ZoomStartRatio + (anchor * span);
        double newStart = focus - (anchor * newSpan);
        double newEnd = newStart + newSpan;
        if (newStart < 0.0)
        {
            newStart = 0.0;
            newEnd = newSpan;
        }

        if (newEnd > 1.0)
        {
            newEnd = 1.0;
            newStart = Math.Max(0.0, 1.0 - newSpan);
        }

        SetZoomRange(newStart, newEnd);
        e.Handled = true;
    }

    internal void ReevaluateToolTip()
    {
        if (!IsPointerWithinChart())
        {
            _toolTip.Hide();
            return;
        }

        int index = HitTestDataPoint(_pointerPosition);
        _hoveredItemIndex = index;
        _hoveredCategoryIndex = HitTestCategory(_pointerPosition);
        _toolTip.Reevaluate(index, _pointerPosition, _items);
    }

    private bool IsPointerWithinChart() =>
        IsPointerOver || _toolTip.Visual.IsPointerOver;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        PointerPoint pointerPoint = e.GetCurrentPoint(this);
        if (!pointerPoint.Properties.IsLeftButtonPressed)
        {
            return;
        }

        Point pos = e.GetPosition(this);
        if (ShowLegend && IsLegendInteractive && LegendItemTemplate == null && TryToggleLegendAt(pos))
        {
            e.Handled = true;
            return;
        }

        Rect plot = GetCurrentPlotBounds();
        bool isZoomed = ZoomStartRatio > 1e-6 || ZoomEndRatio < 1.0 - 1e-6;
        if (e.ClickCount >= 2 && (IsZoomEnabled || IsBoxZoomEnabled) && isZoomed && plot.Contains(pos))
        {
            ResetZoom();
            e.Handled = true;
            return;
        }

        bool shiftHeld = (e.KeyModifiers & KeyModifiers.Shift) != 0;
        bool canPan = IsPanEnabled && isZoomed;
        if (IsBoxZoomEnabled && plot.Contains(pos) && (shiftHeld || !canPan))
        {
            _isBoxZooming = true;
            _boxZoomDragged = false;
            _boxZoomStartPoint = pos;
            _boxZoomCurrentPoint = pos;
            PseudoClasses.Set(PseudoClassBoxZooming, true);
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (canPan && plot.Contains(pos))
        {
            _isPanning = true;
            _panDragged = false;
            _panStartPoint = pos;
            _panStartZoomStart = ZoomStartRatio;
            _panStartZoomEnd = ZoomEndRatio;
            PseudoClasses.Set(PseudoClassPanning, true);
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        SelectPointAt(pos, e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (_isBoxZooming)
        {
            bool dragged = _boxZoomDragged;
            Point startPt = _boxZoomStartPoint;
            Point endPt = _boxZoomCurrentPoint;
            _isBoxZooming = false;
            _boxZoomDragged = false;
            PseudoClasses.Set(PseudoClassBoxZooming, false);
            if (ReferenceEquals(e.Pointer.Captured, this))
            {
                e.Pointer.Capture(null);
            }

            if (dragged)
            {
                Rect plot = GetCurrentPlotBounds();
                if (plot.Width > 0)
                {
                    double leftX = Math.Clamp(Math.Min(startPt.X, endPt.X), plot.Left, plot.Right);
                    double rightX = Math.Clamp(Math.Max(startPt.X, endPt.X), plot.Left, plot.Right);
                    double span = Math.Max(1e-6, ZoomEndRatio - ZoomStartRatio);
                    double relStart = (leftX - plot.Left) / plot.Width;
                    double relEnd = (rightX - plot.Left) / plot.Width;
                    if (XAxis?.IsInverted == true)
                    {
                        (relStart, relEnd) = (1.0 - relEnd, 1.0 - relStart);
                    }

                    double newStart = ZoomStartRatio + (relStart * span);
                    double newEnd = ZoomStartRatio + (relEnd * span);
                    SetZoomRange(newStart, newEnd);
                }

                InvalidateInteractionOverlay();
            }
            else
            {
                SelectPointAt(e.GetPosition(this), e);
            }

            e.Handled = true;
            return;
        }

        if (!_isPanning)
        {
            return;
        }

        _isPanning = false;
        PseudoClasses.Set(PseudoClassPanning, false);
        if (ReferenceEquals(e.Pointer.Captured, this))
        {
            e.Pointer.Capture(null);
        }

        if (!_panDragged)
        {
            SelectPointAt(e.GetPosition(this), e);
        }

        e.Handled = true;
    }

    private void SelectPointAt(Point pos, RoutedEventArgs e)
    {
        int index = HitTestDataPoint(pos);
        if (index < 0 || index >= _items.Count)
        {
            return;
        }

        Focus();
        SelectIndex(index, executeCommand: true);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Enter or Key.Space)
        {
            ExecuteSelectedItemCommand();
            e.Handled = SelectedItem != null;
            return;
        }

        int index = ChartSelectionState.Move(SelectedIndex, _items.Count, e.Key);
        if (index != SelectedIndex)
        {
            SelectIndex(index, executeCommand: false);
            e.Handled = true;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 100 : Math.Max(0, availableSize.Width);
        double height = double.IsInfinity(availableSize.Height) ? 150 : Math.Max(0, availableSize.Height);
        var desired = new Size(width, height);

        if (Template != null)
        {
            base.MeasureOverride(desired);
        }

        if (_plotSurface != null && _templatePlotHost == null)
        {
            _plotSurface.Measure(desired);
        }

        if (ShowLegend && LegendItemTemplate != null)
        {
            IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> metas = GetSeriesMetadata();
            if (metas.Count > 0)
            {
                if (_templatedLegendDirty)
                {
                    SyncTemplatedLegendItems(metas);
                    _templatedLegendDirty = false;
                }

                _legendHost.IsVisible = true;
                _legendHost.Measure(new Size(Math.Max(0, desired.Width - 16), desired.Height));
                double reserved = Math.Ceiling(_legendHost.DesiredSize.Height) + 6;
                double nextTop = LegendPlacement == ChartLegendPlacement.Bottom ? 0 : reserved;
                double nextBottom = LegendPlacement == ChartLegendPlacement.Bottom ? reserved : 0;
                if (Math.Abs(_lastTemplatedLegendTopHeight - nextTop) > 1e-6 ||
                    Math.Abs(_lastTemplatedLegendBottomHeight - nextBottom) > 1e-6)
                {
                    _lastTemplatedLegendTopHeight = nextTop;
                    _lastTemplatedLegendBottomHeight = nextBottom;
                    InvalidateChartState(ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry);
                }
            }
            else
            {
                if (_legendHost.Children.Count > 0)
                {
                    _legendHost.Children.Clear();
                }

                _legendHost.IsVisible = false;
                _lastTemplatedLegendTopHeight = 0;
                _lastTemplatedLegendBottomHeight = 0;
            }
        }
        else
        {
            if (_legendHost.Children.Count > 0)
            {
                _legendHost.Children.Clear();
            }

            _legendHost.IsVisible = false;
            _lastTemplatedLegendTopHeight = 0;
            _lastTemplatedLegendBottomHeight = 0;
        }

        SyncEmptyHost();
        if (_emptyHost.IsVisible)
        {
            _emptyHost.Measure(desired);
        }

        _interactionOverlay.Measure(desired);
        _toolTip.Measure(desired);
        return desired;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Template != null)
        {
            base.ArrangeOverride(finalSize);
        }

        if (_plotSurface != null && _templatePlotHost == null)
        {
            _plotSurface.Arrange(new Rect(finalSize));
        }

        if (_legendHost.IsVisible)
        {
            double legendWidth = Math.Min(_legendHost.DesiredSize.Width, Math.Max(0, finalSize.Width - 16));
            double legendHeight = _legendHost.DesiredSize.Height;
            double x = Math.Max(8, (finalSize.Width - legendWidth) / 2);
            double y = LegendPlacement == ChartLegendPlacement.Bottom
                ? Math.Max(0, finalSize.Height - legendHeight - 2)
                : 2;
            _legendHost.Arrange(new Rect(x, y, legendWidth, legendHeight));
        }
        else
        {
            _legendHost.Arrange(default);
        }

        if (_emptyHost.IsVisible)
        {
            Rect plot = GetCurrentPlotBounds();
            Rect hostBounds = plot.Width > 0 && plot.Height > 0 ? plot : new Rect(finalSize);
            double w = Math.Min(_emptyHost.DesiredSize.Width, hostBounds.Width);
            double h = Math.Min(_emptyHost.DesiredSize.Height, hostBounds.Height);
            double x = hostBounds.Left + ((hostBounds.Width - w) / 2);
            double y = hostBounds.Top + ((hostBounds.Height - h) / 2);
            _emptyHost.Arrange(new Rect(x, y, w, h));
        }
        else
        {
            _emptyHost.Arrange(default);
        }

        _interactionOverlay.Arrange(new Rect(finalSize));
        _toolTip.Arrange(finalSize);
        return finalSize;
    }

    public sealed override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_plotSurface == null)
        {
            StaticRenderCount++;
            RenderChart(context);
        }
    }

    private void RenderChartSurface(DrawingContext context)
    {
        StaticRenderCount++;
        RenderChart(context);
    }

    protected virtual void RenderChart(DrawingContext context)
    {
        _compositeRenderer.Render(
            context,
            this,
            ChartItems,
            AnimatedValues);
    }

    internal virtual void RenderInteractionOverlay(DrawingContext context)
    {
        _compositeRenderer.RenderInteractionOverlay(
            context,
            this,
            ChartItems,
            AnimatedValues);
    }

    protected virtual int HitTestDataPoint(Point point) =>
        _compositeRenderer.HitTest(this, ChartItems, point);

    protected virtual int HitTestCategory(Point point) =>
        _compositeRenderer.HitTestCategory(this, ChartItems, point);

    protected virtual Rect GetCurrentPlotBounds() =>
        _compositeRenderer.GetPlotBounds(this, ChartItems);

    protected virtual int GetCurrentCategoryCount() =>
        _compositeRenderer.GetCategoryCount(this, ChartItems);

    protected virtual bool TryToggleLegendAt(Point point) =>
        _compositeRenderer.TryToggleLegendAt(this, ChartItems, point);

    internal virtual IReadOnlyList<Rect> GetLegendItemBounds()
    {
        if (LegendItemTemplate != null && _legendHost.IsVisible && _legendHost.Children.Count > 0)
        {
            var result = new Rect[_legendHost.Children.Count];
            Point hostOffset = _legendHost.Bounds.TopLeft;
            for (int i = 0; i < _legendHost.Children.Count; i++)
            {
                Rect childBounds = _legendHost.Children[i].Bounds;
                result[i] = new Rect(
                    hostOffset.X + childBounds.X,
                    hostOffset.Y + childBounds.Y,
                    childBounds.Width,
                    childBounds.Height);
            }

            return result;
        }

        return _compositeRenderer.GetLegendItemBounds(this, ChartItems);
    }

    protected virtual void InvalidateChartState() =>
        InvalidateChartState(ChartInvalidationFlags.All);

    internal virtual void InvalidateChartState(ChartInvalidationFlags flags) =>
        _compositeRenderer.Invalidate(flags);

    private void InvalidatePlotSurface()
    {
        if (_plotSurface != null)
        {
            _plotSurface.InvalidateVisual();
        }
        else
        {
            InvalidateVisual();
        }
    }

    private void DetachPlotSurface()
    {
        if (_plotSurface == null)
        {
            return;
        }

        if (_templatePlotHost != null)
        {
            _templatePlotHost.Children.Remove(_plotSurface);
            _templatePlotHost = null;
        }
        else
        {
            VisualChildren.Remove(_plotSurface);
        }

        _plotSurface = null;
    }

    private void EnsureOverlayVisualOrder()
    {
        MoveVisualChildToTop(_legendHost);
        MoveVisualChildToTop(_emptyHost);
        MoveVisualChildToTop(_interactionOverlay);
        MoveVisualChildToTop(_toolTip.Host);
    }

    private void MoveVisualChildToTop(Visual child)
    {
        int index = VisualChildren.IndexOf(child);
        if (index >= 0 && index < VisualChildren.Count - 1)
        {
            VisualChildren.RemoveAt(index);
            VisualChildren.Add(child);
        }
        else if (index < 0)
        {
            VisualChildren.Add(child);
        }
    }

    private void SyncEmptyHost()
    {
        bool showTemplatedEmpty = _items.Count == 0 && EmptyContentTemplate != null;
        if (showTemplatedEmpty)
        {
            _emptyHost.ContentTemplate = EmptyContentTemplate;
            _emptyHost.Content = EmptyText ?? string.Empty;
            if (!_emptyHost.IsVisible)
            {
                _emptyHost.IsVisible = true;
                InvalidateMeasure();
                InvalidateArrange();
            }
        }
        else if (_emptyHost.IsVisible)
        {
            _emptyHost.IsVisible = false;
            InvalidateArrange();
        }
    }

    private void SyncTemplatedLegendItems(IReadOnlyList<ChartDataPipeline.ChartSeriesMeta> seriesMeta)
    {
        IDataTemplate? template = LegendItemTemplate;
        if (template == null)
        {
            _legendHost.Children.Clear();
            return;
        }

        _legendHost.Children.Clear();
        for (int i = 0; i < seriesMeta.Count; i++)
        {
            ChartDataPipeline.ChartSeriesMeta meta = seriesMeta[i];
            var legendItem = new ChartLegendItem(meta.SeriesIndex, meta.Title, meta.Brush, meta.IsVisible, meta.Series);
            var presenter = new ContentControl
            {
                Content = legendItem,
                ContentTemplate = template,
            };
            var container = new Border
            {
                Background = Brushes.Transparent,
                Margin = new Thickness(6, 2),
                Opacity = meta.IsVisible ? 1.0 : 0.38,
                Child = presenter,
                Tag = legendItem,
            };
            container.PointerPressed += OnTemplatedLegendItemPointerPressed;
            _legendHost.Children.Add(container);
        }
    }

    private void OnTemplatedLegendItemPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsLegendInteractive || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (sender is Border { Tag: ChartLegendItem item } && item.Series != null)
        {
            item.IsVisible = !item.IsVisible;
            e.Handled = true;
        }
    }

    private void UpdateEmptyPseudoClass() =>
        PseudoClasses.Set(PseudoClassEmpty, _items.Count == 0);

    private void UpdateZoomedPseudoClass() =>
        PseudoClasses.Set(PseudoClassZoomed, ZoomStartRatio > 1e-6 || ZoomEndRatio < 1.0 - 1e-6);

    #region Logical Parenting
    private void AttachLogicalChild(StyledElement? child)
    {
        if (child == null)
        {
            return;
        }

        if (ReferenceEquals(child.Parent, this))
        {
            _ownedLogicalChildren.Add(child);
            return;
        }

        // Shared ViewModel instances (such as a single thresholds list bound to two charts)
        // may already have a logical parent; never throw by stealing them.
        if (child.Parent != null)
        {
            return;
        }

        LogicalChildren.Add(child);
        _ownedLogicalChildren.Add(child);
    }

    private void DetachLogicalChild(StyledElement? child)
    {
        if (child == null)
        {
            return;
        }

        if (_ownedLogicalChildren.Remove(child) && ReferenceEquals(child.Parent, this))
        {
            LogicalChildren.Remove(child);
        }
    }

    private void SyncSeriesLogicalChildren()
    {
        for (int i = 0; i < _parentedSeries.Count; i++)
        {
            ChartSeries old = _parentedSeries[i];
            if (!_series.Contains(old))
            {
                DetachLogicalChild(old);
            }
        }

        _parentedSeries.Clear();
        for (int i = 0; i < _series.Count; i++)
        {
            ChartSeries? s = _series[i];
            if (s != null)
            {
                AttachLogicalChild(s);
                _parentedSeries.Add(s);
            }
        }
    }

    private void SyncXAxisLogicalChild()
    {
        ChartAxis? next = XAxis;
        if (ReferenceEquals(_parentedXAxis, next))
        {
            return;
        }

        DetachLogicalChild(_parentedXAxis);
        _parentedXAxis = next;
        AttachLogicalChild(next);
    }

    private void SyncYAxesLogicalChildren()
    {
        for (int i = 0; i < _parentedYAxes.Count; i++)
        {
            ChartAxis old = _parentedYAxes[i];
            if (!_yAxes.Contains(old))
            {
                DetachLogicalChild(old);
            }
        }

        _parentedYAxes.Clear();
        for (int i = 0; i < _yAxes.Count; i++)
        {
            ChartAxis? axis = _yAxes[i];
            if (axis != null)
            {
                AttachLogicalChild(axis);
                _parentedYAxes.Add(axis);
            }
        }
    }

    private void SyncThresholdLogicalChildren()
    {
        var current = new HashSet<ChartThreshold>(ReferenceEqualityComparer.Instance);
        if (Thresholds != null)
        {
            foreach (ChartThreshold? t in Thresholds)
            {
                if (t != null)
                {
                    current.Add(t);
                }
            }
        }

        for (int i = 0; i < _parentedThresholds.Count; i++)
        {
            ChartThreshold old = _parentedThresholds[i];
            if (!current.Contains(old))
            {
                DetachLogicalChild(old);
            }
        }

        _parentedThresholds.Clear();
        foreach (ChartThreshold t in current)
        {
            AttachLogicalChild(t);
            _parentedThresholds.Add(t);
        }
    }

    private void OnSeriesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_isAttached)
                {
                    return;
                }

                SyncSeriesLogicalChildren();
                SubscribeToCollections();
                HandleNewData(immediate: true);
            });
            return;
        }

        SyncSeriesLogicalChildren();
        if (_hasDetached && !_isAttached)
        {
            return;
        }

        SubscribeToCollections();
        HandleNewData(immediate: true);
    }

    private void OnYAxesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_isAttached)
                {
                    return;
                }

                SyncYAxesLogicalChildren();
                SubscribeToCollections();
                InvalidateChart(ChartInvalidationFlags.All);
            });
            return;
        }

        SyncYAxesLogicalChildren();
        if (_hasDetached && !_isAttached)
        {
            return;
        }

        SubscribeToCollections();
        InvalidateChart(ChartInvalidationFlags.All);
    }
    #endregion

    private void SelectIndex(int index, bool executeCommand)
    {
        index = ChartSelectionState.NormalizeIndex(index, _items.Count);
        _isSynchronizingSelection = true;
        try
        {
            SelectedIndex = index;
            SelectedItem = index >= 0 ? _items[index] : null;
        }
        finally
        {
            _isSynchronizingSelection = false;
        }

        if (executeCommand)
        {
            ExecuteSelectedItemCommand();
        }
    }

    private void SynchronizeSelectionFromIndex()
    {
        if (!_isSynchronizingSelection)
        {
            SelectIndex(SelectedIndex, executeCommand: false);
        }
    }

    private void SynchronizeSelectionFromItem()
    {
        if (!_isSynchronizingSelection)
        {
            SelectIndex(ChartSelectionState.FindIndex(_items, SelectedItem), executeCommand: false);
        }
    }

    private void SynchronizeSelectionAfterItemsChanged()
    {
        int index = SelectedItem != null
            ? ChartSelectionState.FindIndex(_items, SelectedItem)
            : ChartSelectionState.NormalizeIndex(SelectedIndex, _items.Count);
        SelectIndex(index, executeCommand: false);
    }

    private void ExecuteSelectedItemCommand()
    {
        if (SelectedItem != null && ItemClickCommand?.CanExecute(SelectedItem) == true)
        {
            ItemClickCommand.Execute(SelectedItem);
        }
    }

    protected void SubscribeToCollections()
    {
        if (_hasDetached && !_isAttached)
        {
            return;
        }

        object?[] sources =
        [
            ItemsSource ?? (object?)DataSource ?? Values,
            XAxisLabelsSource,
            YAxisLabelsSource,
            Thresholds,
            .. GetAdditionalObservedCollections(),
        ];
        _dataObserver.ObserveCollections(sources);
        _dataObserver.ObserveAvaloniaObjects(GetAdditionalObservedObjects());
        _dataObserver.ObserveDataSources(GetAdditionalObservedDataSources());
    }

    private void OnObservedCollectionChanged(object? sender, ChartDataObserver.CollectionChangeInfo change)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_isAttached)
                {
                    return;
                }

                ProcessObservedCollectionChanged(sender, change);
            });
            return;
        }

        if (_hasDetached && !_isAttached)
        {
            return;
        }

        ProcessObservedCollectionChanged(sender, change);
    }

    private void ProcessObservedCollectionChanged(object? sender, ChartDataObserver.CollectionChangeInfo change)
    {
        if (!_dataObserver.IsObservingCollection(sender))
        {
            return;
        }

        bool affectsOnlyRendering = ReferenceEquals(sender, XAxisLabelsSource) ||
                                    ReferenceEquals(sender, YAxisLabelsSource) ||
                                    ReferenceEquals(sender, Thresholds);
        if (affectsOnlyRendering)
        {
            ChartInvalidationFlags renderFlags = ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry;
            if (ReferenceEquals(sender, Thresholds))
            {
                SyncThresholdLogicalChildren();
                SubscribeToCollections();
                renderFlags |= ChartInvalidationFlags.VisualOnly;
            }

            InvalidateChart(renderFlags);
            return;
        }

        bool isItemCollection = IsItemCollection(sender);
        bool isReset = change.Action == NotifyCollectionChangedAction.Reset;

        if (change.IsIncremental && isItemCollection)
        {
            bool canApplyImmediately = !_updateScheduler.HasPendingUpdate &&
                                       (UpdateThrottleInterval <= TimeSpan.Zero ||
                                        _items.Count == 0 ||
                                        IsKnownEmptyPrimarySource() ||
                                        _updateScheduler.WillApplyImmediately(UpdateThrottleInterval));
            if (canApplyImmediately && TryApplyIncrementalDataChange(_items, sender, change))
            {
                _dataObserver.ApplyIncrementalItems(change.OldItems, change.NewItems);
                _suppressNextObserverSync = true;
                try
                {
                    _updateScheduler.ApplyImmediate(_items);
                }
                finally
                {
                    _suppressNextObserverSync = false;
                }

                return;
            }

            _dataObserver.ApplyIncrementalItems(change.OldItems, change.NewItems);
            HandleNewData(immediate: false);
            return;
        }

        SubscribeToCollections();
        HandleNewData(immediate: isReset || !isItemCollection);
    }

    private void OnObservedItemChanged()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_isAttached)
                {
                    return;
                }

                HandleNewData(immediate: false);
            });
            return;
        }

        if (_hasDetached && !_isAttached)
        {
            return;
        }

        HandleNewData(immediate: false);
    }

    private void OnObservedDataSourceChanged(IChartDataSource source)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_isAttached || !_dataObserver.IsObservingDataSource(source))
                {
                    return;
                }

                HandleNewData(immediate: false);
            });
            return;
        }

        if ((_hasDetached && !_isAttached) || !_dataObserver.IsObservingDataSource(source))
        {
            return;
        }

        HandleNewData(immediate: false);
    }

    private void OnObservedSeriesPropertyChanged(AvaloniaObject target, AvaloniaProperty property)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_isAttached)
                {
                    return;
                }

                ProcessObservedSeriesPropertyChanged(target, property);
            });
            return;
        }

        if (_hasDetached && !_isAttached)
        {
            return;
        }

        ProcessObservedSeriesPropertyChanged(target, property);
    }

    private void ProcessObservedSeriesPropertyChanged(AvaloniaObject target, AvaloniaProperty property)
    {
        if (!_dataObserver.IsObservingAvaloniaObject(target))
        {
            return;
        }

        if (target is ChartAxis || target is ChartThreshold)
        {
            InvalidateChart(ChartInvalidationFlags.All);
            return;
        }

        if (target is ChartSeries)
        {
            _templatedLegendDirty = true;
            if (ShowLegend && LegendItemTemplate != null)
            {
                InvalidateMeasure();
                InvalidateArrange();
            }
        }

        if (IsSeriesDataAffectingProperty(property))
        {
            SubscribeToCollections();
            HandleNewData(immediate: true);
            return;
        }

        InvalidateChart(ChartInvalidationFlags.SeriesGeometry | ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.VisualOnly);
    }

    protected void HandleNewData() => HandleNewData(immediate: false);

    protected void HandleNewData(bool immediate)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_isAttached)
                {
                    return;
                }

                HandleNewData(immediate);
            });
            return;
        }

        if (_hasDetached && !_isAttached)
        {
            return;
        }

        if (immediate || _items.Count == 0 || UpdateThrottleInterval <= TimeSpan.Zero || IsKnownEmptyPrimarySource())
        {
            _updateScheduler.ApplyImmediate(BuildChartItems());
            return;
        }

        _updateScheduler.Schedule(BuildChartItems, UpdateThrottleInterval);
    }

    private bool IsKnownEmptyPrimarySource()
    {
        if (ItemsSource is ICollection col)
        {
            return col.Count == 0;
        }

        if (DataSource is ICollection dataCol)
        {
            return dataCol.Count == 0;
        }

        if (Values is ICollection valCol)
        {
            return valCol.Count == 0;
        }

        return false;
    }

    private void ApplyTargetItems(List<IChartDataPoint> items)
    {
        _items = items;
        if (!_suppressNextObserverSync && (!_hasDetached || _isAttached))
        {
            _dataObserver.ObserveItems(items);
        }

        InvalidateChartState(ChartInvalidationFlags.LayoutAndScale | ChartInvalidationFlags.SeriesGeometry | ChartInvalidationFlags.VisualOnly);
        _animationStartTime = null;

        if (_animation.SetTargets(items, ShouldAnimate(items.Count)))
        {
            StartAnimationTimer();
        }

        UpdateEmptyPseudoClass();
        SyncEmptyHost();
        if (ShowLegend && LegendItemTemplate != null)
        {
            _templatedLegendDirty = true;
            InvalidateMeasure();
            InvalidateArrange();
        }

        SynchronizeSelectionAfterItemsChanged();
        _toolTip.Normalize(_items.Count);
        _toolTip.Refresh(_items);
        InvalidatePlotSurface();
        InvalidateInteractionOverlayIfActive();
    }

    private bool ShouldAnimate(int itemCount) => IsAnimationEnabled && AnimationDuration > TimeSpan.Zero &&
                                                itemCount > 0 && itemCount <= Math.Max(0, AnimationItemLimit);

    private void StartAnimationTimer()
    {
        if (!_animation.IsAnimating || _animationFrameRequested)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null)
        {
            _animation.Complete();
            _animationStartTime = null;
            return;
        }

        _animationFrameRequested = true;
        topLevel.RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan elapsed)
    {
        _animationFrameRequested = false;
        if (!_isAttached || !_animation.IsAnimating)
        {
            return;
        }

        _animationStartTime ??= elapsed;
        double progress = Math.Clamp(
            (elapsed - _animationStartTime.Value).TotalMilliseconds /
            Math.Max(1, AnimationDuration.TotalMilliseconds),
            0,
            1);
        bool continues = _animation.Advance(progress, AnimationEasing);
        InvalidatePlotSurface();
        InvalidateInteractionOverlayIfActive();
        if (continues)
        {
            StartAnimationTimer();
        }
    }

    private void CompleteAnimation()
    {
        _animation.Complete();
        _animationStartTime = null;
        InvalidatePlotSurface();
        InvalidateInteractionOverlayIfActive();
    }

    private void InvalidateChart(ChartInvalidationFlags flags)
    {
        InvalidateChartState(flags);
        InvalidatePlotSurface();
        InvalidateInteractionOverlayIfActive();
    }

    private void UpdateInteractionOverlay(Rect plot)
    {
        InteractionSnapshot next = ComputeInteractionSnapshot(plot);
        if (_hasLastInteractionSnapshot && next == _lastInteractionSnapshot)
        {
            return;
        }

        _lastInteractionSnapshot = next;
        _hasLastInteractionSnapshot = true;
        InvalidateInteractionOverlay();
    }

    private void ClearInteractionOverlay()
    {
        if (_hasLastInteractionSnapshot && _lastInteractionSnapshot == default)
        {
            return;
        }

        _lastInteractionSnapshot = default;
        _hasLastInteractionSnapshot = true;
        InvalidateInteractionOverlay();
    }

    private void InvalidateInteractionOverlayIfActive()
    {
        if (!_hasLastInteractionSnapshot || _lastInteractionSnapshot != default || (_isPointerInPlot && HasHoverVisuals()))
        {
            ResetAndInvalidateInteractionOverlay();
        }
    }

    private void ResetAndInvalidateInteractionOverlay()
    {
        _hasLastInteractionSnapshot = false;
        InvalidateInteractionOverlay();
    }

    private void InvalidateInteractionOverlay()
    {
        InteractionOverlayInvalidationCount++;
        _interactionOverlay.InvalidateVisual();
    }

    private InteractionSnapshot ComputeInteractionSnapshot(Rect plot)
    {
        if (!HasHoverVisuals())
        {
            return default;
        }

        bool hasCrosshair = false;
        Point crosshairPos = default;
        if (CrosshairMode != ChartCrosshairMode.None && _isPointerInPlot)
        {
            Point candidate = _pointerPosition;
            if (SnapCrosshairToDataPoint &&
                GetCurrentCrosshairSnapPoint(_hoveredItemIndex) is { } snapped)
            {
                candidate = snapped;
            }

            if (plot.Contains(candidate))
            {
                hasCrosshair = true;
                crosshairPos = CrosshairMode switch
                {
                    ChartCrosshairMode.Vertical => new Point(candidate.X, 0),
                    ChartCrosshairMode.Horizontal => new Point(0, candidate.Y),
                    _ => candidate,
                };
            }
        }

        int hoverItem = HasHoverItemVisuals() ? _hoveredItemIndex : -1;
        int hoverCategory = HasHoverCategoryVisuals() ? _hoveredCategoryIndex : -1;
        return new InteractionSnapshot(hasCrosshair, crosshairPos, hoverItem, hoverCategory);
    }

    private readonly record struct InteractionSnapshot(
        bool HasCrosshair,
        Point CrosshairPos,
        int HoveredItemIndex,
        int HoveredCategoryIndex);
}

#pragma warning restore CS1591
