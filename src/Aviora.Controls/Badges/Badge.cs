using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Aviora.Controls;

/// <summary>
/// Displays a status dot, numeric counter, text tag, or custom indicator anchored to a wrapped
/// control or rendered inline as a standalone badge.
/// </summary>
[TemplatePart(LayoutRootPartName, typeof(BadgePanel))]
[TemplatePart(BadgeContainerPartName, typeof(Control))]
[TemplatePart(ProcessingWavePartName, typeof(BadgeWave))]
[TemplatePart(BadgeBorderPartName, typeof(Border))]
[TemplatePart(ValueTextPartName, typeof(TextBlock))]
[TemplatePart(ValuePresenterPartName, typeof(ContentPresenter))]
[PseudoClasses(
    ":default",
    ":info",
    ":success",
    ":warning",
    ":error",
    ":dot",
    ":standalone",
    ":processing",
    ":badge-visible",
    ":badge-hidden",
    ":single-char",
    ":custom-value")]
public class Badge : ContentControl
{
    /// <summary>The template part name for the root <see cref="BadgePanel"/>.</summary>
    public const string LayoutRootPartName = "PART_LayoutRoot";

    /// <summary>The template part name for the badge visual container.</summary>
    public const string BadgeContainerPartName = "PART_BadgeContainer";

    /// <summary>The template part name for the processing pulse <see cref="BadgeWave"/>.</summary>
    public const string ProcessingWavePartName = "PART_ProcessingWave";

    /// <summary>The template part name for the badge pill/dot <see cref="Border"/>.</summary>
    public const string BadgeBorderPartName = "PART_BadgeBorder";

    /// <summary>The template part name for the formatted text <see cref="TextBlock"/>.</summary>
    public const string ValueTextPartName = "PART_ValueText";

    /// <summary>The template part name for custom <see cref="Value"/> / <see cref="ValueTemplate"/> content.</summary>
    public const string ValuePresenterPartName = "PART_ValuePresenter";

    /// <summary>Defines the <see cref="Value"/> property.</summary>
    public static readonly StyledProperty<object?> ValueProperty =
        AvaloniaProperty.Register<Badge, object?>(nameof(Value));

    /// <summary>Defines the <see cref="ValueTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> ValueTemplateProperty =
        AvaloniaProperty.Register<Badge, IDataTemplate?>(nameof(ValueTemplate));

    /// <summary>Defines the <see cref="Max"/> property.</summary>
    public static readonly StyledProperty<int?> MaxProperty =
        AvaloniaProperty.Register<Badge, int?>(
            nameof(Max),
            validate: value => value is null or >= 0);

    /// <summary>Defines the <see cref="IsDot"/> property.</summary>
    public static readonly StyledProperty<bool> IsDotProperty =
        AvaloniaProperty.Register<Badge, bool>(nameof(IsDot));

    /// <summary>Defines the <see cref="Show"/> property.</summary>
    public static readonly StyledProperty<bool> ShowProperty =
        AvaloniaProperty.Register<Badge, bool>(nameof(Show), true);

    /// <summary>Defines the <see cref="ShowZero"/> property.</summary>
    public static readonly StyledProperty<bool> ShowZeroProperty =
        AvaloniaProperty.Register<Badge, bool>(nameof(ShowZero));

    /// <summary>Defines the <see cref="Type"/> property.</summary>
    public static readonly StyledProperty<BadgeType> TypeProperty =
        AvaloniaProperty.Register<Badge, BadgeType>(nameof(Type), BadgeType.Default);

    /// <summary>Defines the <see cref="IsProcessing"/> property.</summary>
    public static readonly StyledProperty<bool> IsProcessingProperty =
        AvaloniaProperty.Register<Badge, bool>(nameof(IsProcessing));

    /// <summary>Defines the <see cref="Placement"/> property.</summary>
    public static readonly StyledProperty<BadgePlacement> PlacementProperty =
        AvaloniaProperty.Register<Badge, BadgePlacement>(nameof(Placement), BadgePlacement.TopRight);

    /// <summary>Defines the <see cref="Offset"/> property.</summary>
    public static readonly StyledProperty<Point> OffsetProperty =
        AvaloniaProperty.Register<Badge, Point>(nameof(Offset));

    /// <summary>Defines the <see cref="BadgeBackground"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BadgeBackgroundProperty =
        AvaloniaProperty.Register<Badge, IBrush?>(nameof(BadgeBackground));

    /// <summary>Defines the <see cref="BadgeForeground"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BadgeForegroundProperty =
        AvaloniaProperty.Register<Badge, IBrush?>(nameof(BadgeForeground));

    /// <summary>Defines the <see cref="BadgeBorderBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BadgeBorderBrushProperty =
        AvaloniaProperty.Register<Badge, IBrush?>(nameof(BadgeBorderBrush));

    /// <summary>Defines the <see cref="BadgeBorderThickness"/> property.</summary>
    public static readonly StyledProperty<Thickness> BadgeBorderThicknessProperty =
        AvaloniaProperty.Register<Badge, Thickness>(nameof(BadgeBorderThickness));

    /// <summary>Defines the <see cref="BadgeCornerRadius"/> property.</summary>
    public static readonly StyledProperty<CornerRadius> BadgeCornerRadiusProperty =
        AvaloniaProperty.Register<Badge, CornerRadius>(nameof(BadgeCornerRadius), new CornerRadius(9));

    /// <summary>Defines the <see cref="BadgePadding"/> property.</summary>
    public static readonly StyledProperty<Thickness> BadgePaddingProperty =
        AvaloniaProperty.Register<Badge, Thickness>(nameof(BadgePadding), new Thickness(6, 0));

    /// <summary>Defines the <see cref="BadgeMinHeight"/> property.</summary>
    public static readonly StyledProperty<double> BadgeMinHeightProperty =
        AvaloniaProperty.Register<Badge, double>(
            nameof(BadgeMinHeight),
            18,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="DotSize"/> property.</summary>
    public static readonly StyledProperty<double> DotSizeProperty =
        AvaloniaProperty.Register<Badge, double>(
            nameof(DotSize),
            8,
            validate: value => double.IsFinite(value) && value > 0);

    /// <summary>Defines the <see cref="IsAnimationEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsAnimationEnabledProperty =
        AvaloniaProperty.Register<Badge, bool>(nameof(IsAnimationEnabled), true);

    /// <summary>Defines the <see cref="DisplayText"/> read-only direct property.</summary>
    public static readonly DirectProperty<Badge, string> DisplayTextProperty =
        AvaloniaProperty.RegisterDirect<Badge, string>(
            nameof(DisplayText),
            badge => badge.DisplayText);

    /// <summary>Defines the <see cref="IsBadgeVisible"/> read-only direct property.</summary>
    public static readonly DirectProperty<Badge, bool> IsBadgeVisibleProperty =
        AvaloniaProperty.RegisterDirect<Badge, bool>(
            nameof(IsBadgeVisible),
            badge => badge.IsBadgeVisible);

    /// <summary>Defines the <see cref="IsStandalone"/> read-only direct property.</summary>
    public static readonly DirectProperty<Badge, bool> IsStandaloneProperty =
        AvaloniaProperty.RegisterDirect<Badge, bool>(
            nameof(IsStandalone),
            badge => badge.IsStandalone);

    private string _displayText = string.Empty;
    private bool _isBadgeVisible;
    private bool _isStandalone = true;
    private bool _hasCustomValueContent;
    private bool _isSingleChar;
    private decimal? _lastNumericValue;

    private BadgePanel? _layoutRoot;
    private Control? _badgeContainer;
    private BadgeWave? _processingWave;
    private Border? _badgeBorder;
    private TextBlock? _valueText;
    private ContentPresenter? _valuePresenter;

    private TopLevel? _topLevel;
    private TranslateTransform? _valueSlideTransform;
    private int _rollAnimationGeneration;
    private TimeSpan? _rollStartTimestamp;
    private double _rollStartOffsetY;

    static Badge()
    {
        ValueProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.RefreshBadgeState(allowRollAnimation: true));
        ValueTemplateProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.RefreshBadgeState(allowRollAnimation: false));
        MaxProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.RefreshBadgeState(allowRollAnimation: false));
        IsDotProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.RefreshBadgeState(allowRollAnimation: false));
        ShowProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.RefreshBadgeState(allowRollAnimation: false));
        ShowZeroProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.RefreshBadgeState(allowRollAnimation: false));
        TypeProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.UpdateTypePseudoClasses());
        IsProcessingProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.UpdateProcessingState());
        IsAnimationEnabledProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.OnAnimationEnabledChanged());
        ContentProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.UpdateStandaloneState());
        DotSizeProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.SyncTemplateParts());
        BadgeMinHeightProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.SyncTemplateParts());
        BadgeCornerRadiusProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.SyncTemplateParts());
        BadgePaddingProperty.Changed.AddClassHandler<Badge>((badge, _) => badge.SyncTemplateParts());
    }

    /// <summary>
    /// Initializes a new <see cref="Badge"/> control.
    /// </summary>
    public Badge()
    {
        ClipToBounds = false;
        UpdateStandaloneState();
        UpdateTypePseudoClasses();
        RefreshBadgeState(allowRollAnimation: false);
    }

    /// <summary>
    /// Gets or sets the numeric value, text, or custom content displayed inside the badge.
    /// </summary>
    public object? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>
    /// Gets or sets an optional <see cref="IDataTemplate"/> used to render <see cref="Value"/>.
    /// </summary>
    public IDataTemplate? ValueTemplate
    {
        get => GetValue(ValueTemplateProperty);
        set => SetValue(ValueTemplateProperty, value);
    }

    /// <summary>
    /// Gets or sets the maximum numeric value before overflowing into a <c>{Max}+</c> display.
    /// </summary>
    public int? Max
    {
        get => GetValue(MaxProperty);
        set => SetValue(MaxProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the badge displays as a compact status dot instead of text or value content.
    /// </summary>
    public bool IsDot
    {
        get => GetValue(IsDotProperty);
        set => SetValue(IsDotProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the badge indicator is shown. Wrapped <see cref="ContentControl.Content"/> always remains visible.
    /// </summary>
    public bool Show
    {
        get => GetValue(ShowProperty);
        set => SetValue(ShowProperty, value);
    }

    /// <summary>
    /// Gets or sets whether a numeric zero <see cref="Value"/> displays the badge instead of hiding it.
    /// </summary>
    public bool ShowZero
    {
        get => GetValue(ShowZeroProperty);
        set => SetValue(ShowZeroProperty, value);
    }

    /// <summary>
    /// Gets or sets the semantic color preset of the badge.
    /// </summary>
    public BadgeType Type
    {
        get => GetValue(TypeProperty);
        set => SetValue(TypeProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the badge displays an animated pulsing halo indicating ongoing activity.
    /// </summary>
    public bool IsProcessing
    {
        get => GetValue(IsProcessingProperty);
        set => SetValue(IsProcessingProperty, value);
    }

    /// <summary>
    /// Gets or sets the corner anchor position used when wrapping target content.
    /// </summary>
    public BadgePlacement Placement
    {
        get => GetValue(PlacementProperty);
        set => SetValue(PlacementProperty, value);
    }

    /// <summary>
    /// Gets or sets the fine-tuning offset in DIPs applied to the badge position.
    /// </summary>
    public Point Offset
    {
        get => GetValue(OffsetProperty);
        set => SetValue(OffsetProperty, value);
    }

    /// <summary>
    /// Gets or sets the badge fill brush. Setting this overrides the semantic <see cref="Type"/> brush
    /// and also tints the <see cref="IsProcessing"/> pulse halo.
    /// </summary>
    public IBrush? BadgeBackground
    {
        get => GetValue(BadgeBackgroundProperty);
        set => SetValue(BadgeBackgroundProperty, value);
    }

    /// <summary>
    /// Gets or sets the foreground brush for badge text and custom content.
    /// </summary>
    public IBrush? BadgeForeground
    {
        get => GetValue(BadgeForegroundProperty);
        set => SetValue(BadgeForegroundProperty, value);
    }

    /// <summary>
    /// Gets or sets the optional cutout border brush around the badge pill or dot.
    /// </summary>
    public IBrush? BadgeBorderBrush
    {
        get => GetValue(BadgeBorderBrushProperty);
        set => SetValue(BadgeBorderBrushProperty, value);
    }

    /// <summary>
    /// Gets or sets the thickness of the optional border around the badge pill or dot.
    /// </summary>
    public Thickness BadgeBorderThickness
    {
        get => GetValue(BadgeBorderThicknessProperty);
        set => SetValue(BadgeBorderThicknessProperty, value);
    }

    /// <summary>
    /// Gets or sets the corner radius of the pill badge.
    /// </summary>
    public CornerRadius BadgeCornerRadius
    {
        get => GetValue(BadgeCornerRadiusProperty);
        set => SetValue(BadgeCornerRadiusProperty, value);
    }

    /// <summary>
    /// Gets or sets the internal padding of the pill badge when displaying multi-character text or custom content.
    /// </summary>
    public Thickness BadgePadding
    {
        get => GetValue(BadgePaddingProperty);
        set => SetValue(BadgePaddingProperty, value);
    }

    /// <summary>
    /// Gets or sets the minimum height (and single-character diameter) of the pill badge.
    /// </summary>
    public double BadgeMinHeight
    {
        get => GetValue(BadgeMinHeightProperty);
        set => SetValue(BadgeMinHeightProperty, value);
    }

    /// <summary>
    /// Gets or sets the diameter of the badge when <see cref="IsDot"/> is <see langword="true"/>.
    /// </summary>
    public double DotSize
    {
        get => GetValue(DotSizeProperty);
        set => SetValue(DotSizeProperty, value);
    }

    /// <summary>
    /// Gets or sets whether badge animations (numeric roll transition and processing pulse) are enabled.
    /// </summary>
    public bool IsAnimationEnabled
    {
        get => GetValue(IsAnimationEnabledProperty);
        set => SetValue(IsAnimationEnabledProperty, value);
    }

    /// <summary>
    /// Gets the formatted display string for primitive or string <see cref="Value"/> inputs.
    /// </summary>
    public string DisplayText
    {
        get => _displayText;
        private set => SetAndRaise(DisplayTextProperty, ref _displayText, value);
    }

    /// <summary>
    /// Gets a value indicating whether the badge indicator is currently visible after applying
    /// <see cref="Show"/>, <see cref="IsDot"/>, <see cref="ShowZero"/>, and <see cref="Value"/> rules.
    /// </summary>
    public bool IsBadgeVisible
    {
        get => _isBadgeVisible;
        private set => SetAndRaise(IsBadgeVisibleProperty, ref _isBadgeVisible, value);
    }

    /// <summary>
    /// Gets a value indicating whether this badge is rendered inline without wrapped <see cref="ContentControl.Content"/>.
    /// </summary>
    public bool IsStandalone
    {
        get => _isStandalone;
        private set => SetAndRaise(IsStandaloneProperty, ref _isStandalone, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        StopRollAnimation();
        base.OnApplyTemplate(e);

        _layoutRoot = e.NameScope.Find<BadgePanel>(LayoutRootPartName);
        _badgeContainer = e.NameScope.Find<Control>(BadgeContainerPartName);
        _processingWave = e.NameScope.Find<BadgeWave>(ProcessingWavePartName);
        _badgeBorder = e.NameScope.Find<Border>(BadgeBorderPartName);
        _valueText = e.NameScope.Find<TextBlock>(ValueTextPartName);
        _valuePresenter = e.NameScope.Find<ContentPresenter>(ValuePresenterPartName);

        if (_valueText is not null)
        {
            _valueSlideTransform = new TranslateTransform();
            _valueText.RenderTransform = _valueSlideTransform;
        }
        else
        {
            _valueSlideTransform = null;
        }

        SyncTemplateParts();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        SyncTemplateParts();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        StopRollAnimation();
        _topLevel = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateStandaloneState()
    {
        bool standalone = Content is null;
        IsStandalone = standalone;
        PseudoClasses.Set(":standalone", standalone);
        if (_layoutRoot is not null)
        {
            _layoutRoot.IsStandalone = standalone;
        }
    }

    private void UpdateTypePseudoClasses()
    {
        BadgeType type = Type;
        PseudoClasses.Set(":default", type == BadgeType.Default);
        PseudoClasses.Set(":info", type == BadgeType.Info);
        PseudoClasses.Set(":success", type == BadgeType.Success);
        PseudoClasses.Set(":warning", type == BadgeType.Warning);
        PseudoClasses.Set(":error", type == BadgeType.Error);
    }

    private void OnAnimationEnabledChanged()
    {
        if (!IsAnimationEnabled)
        {
            StopRollAnimation();
        }

        UpdateProcessingState();
    }

    private void UpdateProcessingState()
    {
        bool processingActive = IsProcessing && IsBadgeVisible && IsAnimationEnabled;
        PseudoClasses.Set(":processing", IsProcessing && IsBadgeVisible);
        if (_processingWave is not null)
        {
            _processingWave.IsActive = processingActive;
        }
    }

    private void RefreshBadgeState(bool allowRollAnimation)
    {
        object? value = Value;
        IDataTemplate? valueTemplate = ValueTemplate;
        bool isDot = IsDot;
        bool show = Show;
        bool showZero = ShowZero;
        int? max = Max;

        string previousDisplayText = _displayText;
        decimal? previousNumeric = _lastNumericValue;
        bool wasVisible = _isBadgeVisible;

        bool hasNumeric = TryExtractNumericValue(value, out decimal numericValue, out bool isExactZero);
        bool isCustom = !isDot && value is not null && (valueTemplate is not null || (value is not string && !IsPrimitiveNumeric(value)));

        bool visible;
        string displayText = string.Empty;

        if (!show)
        {
            visible = false;
        }
        else if (isDot)
        {
            visible = true;
        }
        else if (value is null)
        {
            visible = false;
        }
        else if (value is string textValue)
        {
            if (string.IsNullOrEmpty(textValue))
            {
                visible = false;
            }
            else if (isExactZero && !showZero)
            {
                visible = false;
                displayText = "0";
            }
            else
            {
                visible = true;
                displayText = hasNumeric && max.HasValue && numericValue > max.Value
                    ? string.Concat(max.Value.ToString(CultureInfo.InvariantCulture), "+")
                    : textValue;
            }
        }
        else if (hasNumeric)
        {
            if (numericValue == 0m && !showZero)
            {
                visible = false;
                displayText = "0";
            }
            else
            {
                visible = true;
                displayText = max.HasValue && numericValue > max.Value
                    ? string.Concat(max.Value.ToString(CultureInfo.InvariantCulture), "+")
                    : FormatNumericValue(value, numericValue);
            }
        }
        else
        {
            visible = true;
        }

        _hasCustomValueContent = isCustom;
        _lastNumericValue = hasNumeric ? numericValue : null;
        DisplayText = isCustom ? string.Empty : displayText;
        IsBadgeVisible = visible;

        bool isSingleChar = !isDot && !isCustom && displayText.Length == 1;
        _isSingleChar = isSingleChar;
        PseudoClasses.Set(":dot", isDot);
        PseudoClasses.Set(":custom-value", isCustom);
        PseudoClasses.Set(":single-char", isSingleChar);
        PseudoClasses.Set(":badge-visible", visible);
        PseudoClasses.Set(":badge-hidden", !visible);

        SyncTemplateParts();

        if (allowRollAnimation
            && IsAnimationEnabled
            && wasVisible
            && visible
            && !isDot
            && !isCustom
            && hasNumeric
            && previousNumeric.HasValue
            && numericValue != previousNumeric.Value
            && !string.Equals(previousDisplayText, displayText, StringComparison.Ordinal))
        {
            int direction = numericValue > previousNumeric.Value ? 1 : -1;
            StartRollAnimation(direction);
        }
    }

    private void SyncTemplateParts()
    {
        if (_layoutRoot is not null)
        {
            _layoutRoot.IsStandalone = _isStandalone;
        }

        if (_badgeContainer is not null)
        {
            _badgeContainer.IsVisible = _isBadgeVisible;
        }

        if (_badgeBorder is not null)
        {
            if (IsDot)
            {
                double dotSize = DotSize;
                CornerRadius dotRadius = new(dotSize * 0.5);
                _badgeBorder.Width = dotSize;
                _badgeBorder.Height = dotSize;
                _badgeBorder.MinWidth = 0;
                _badgeBorder.MinHeight = 0;
                _badgeBorder.Padding = default;
                _badgeBorder.CornerRadius = dotRadius;
                if (_processingWave is not null)
                {
                    _processingWave.CornerRadius = dotRadius;
                }
            }
            else
            {
                double minHeight = BadgeMinHeight;
                CornerRadius cornerRadius = BadgeCornerRadius;
                _badgeBorder.Width = double.NaN;
                _badgeBorder.Height = double.NaN;
                _badgeBorder.MinWidth = minHeight;
                _badgeBorder.MinHeight = minHeight;
                _badgeBorder.Padding = _isSingleChar && !IsSet(BadgePaddingProperty)
                    ? default
                    : BadgePadding;
                _badgeBorder.CornerRadius = cornerRadius;
                if (_processingWave is not null)
                {
                    _processingWave.CornerRadius = cornerRadius;
                }
            }
        }

        if (_valueText is not null)
        {
            _valueText.IsVisible = !IsDot && !_hasCustomValueContent;
        }

        if (_valuePresenter is not null)
        {
            _valuePresenter.IsVisible = !IsDot && _hasCustomValueContent;
        }

        UpdateProcessingState();
    }

    private void StartRollAnimation(int direction)
    {
        if (_valueText is null || _valueSlideTransform is null || _topLevel is null || !this.IsAttachedToVisualTree())
        {
            return;
        }

        _rollAnimationGeneration++;
        int generation = _rollAnimationGeneration;
        _rollStartTimestamp = null;
        _rollStartOffsetY = direction * 8.0;
        _valueSlideTransform.Y = _rollStartOffsetY;
        _valueText.Opacity = 0.35;

        _topLevel.RequestAnimationFrame(ts => OnRollAnimationFrame(ts, generation));
    }

    private void OnRollAnimationFrame(TimeSpan timestamp, int generation)
    {
        if (generation != _rollAnimationGeneration || _valueText is null || _valueSlideTransform is null || _topLevel is null)
        {
            return;
        }

        _rollStartTimestamp ??= timestamp;
        const double durationMs = 170.0;
        double elapsedMs = Math.Max(0.0, (timestamp - _rollStartTimestamp.Value).TotalMilliseconds);
        double t = Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);
        double inv = 1.0 - t;
        double eased = 1.0 - (inv * inv * inv);

        _valueSlideTransform.Y = _rollStartOffsetY * (1.0 - eased);
        _valueText.Opacity = 0.35 + (0.65 * eased);

        if (t < 1.0)
        {
            _topLevel.RequestAnimationFrame(nextTs => OnRollAnimationFrame(nextTs, generation));
        }
        else
        {
            _valueSlideTransform.Y = 0.0;
            _valueText.Opacity = 1.0;
            _rollStartTimestamp = null;
        }
    }

    private void StopRollAnimation()
    {
        _rollAnimationGeneration++;
        _rollStartTimestamp = null;
        if (_valueSlideTransform is not null)
        {
            _valueSlideTransform.Y = 0.0;
        }

        if (_valueText is not null)
        {
            _valueText.Opacity = 1.0;
        }
    }

    private static bool IsPrimitiveNumeric(object value) =>
        value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal;

    private static bool TryExtractNumericValue(object? value, out decimal numericValue, out bool isExactZero)
    {
        switch (value)
        {
            case sbyte v:
                numericValue = v;
                isExactZero = v == 0;
                return true;
            case byte v:
                numericValue = v;
                isExactZero = v == 0;
                return true;
            case short v:
                numericValue = v;
                isExactZero = v == 0;
                return true;
            case ushort v:
                numericValue = v;
                isExactZero = v == 0;
                return true;
            case int v:
                numericValue = v;
                isExactZero = v == 0;
                return true;
            case uint v:
                numericValue = v;
                isExactZero = v == 0;
                return true;
            case long v:
                numericValue = v;
                isExactZero = v == 0;
                return true;
            case ulong v:
                numericValue = v;
                isExactZero = v == 0;
                return true;
            case decimal v:
                numericValue = v;
                isExactZero = v == 0m;
                return true;
            case double v when double.IsFinite(v) && v >= (double)decimal.MinValue && v <= (double)decimal.MaxValue:
                numericValue = (decimal)v;
                isExactZero = v == 0.0;
                return true;
            case float v when float.IsFinite(v):
                numericValue = (decimal)v;
                isExactZero = v == 0f;
                return true;
            case string s when s.Length > 0 && decimal.TryParse(
                s,
                NumberStyles.Integer | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out decimal parsed):
                numericValue = parsed;
                isExactZero = string.Equals(s, "0", StringComparison.Ordinal);
                return true;
            default:
                numericValue = 0m;
                isExactZero = false;
                return false;
        }
    }

    private static string FormatNumericValue(object rawValue, decimal numericValue)
    {
        if (rawValue is IFormattable formattable)
        {
            return formattable.ToString(null, CultureInfo.InvariantCulture);
        }

        return numericValue.ToString(CultureInfo.InvariantCulture);
    }
}
