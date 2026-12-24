using System.Globalization;
using System.Text;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Aviora.Core.Input;

namespace Aviora.Controls;

/// <summary>
/// A segmented one-time password (OTP) / verification code input control supporting configurable
/// slot count, sizes, validation statuses, password masking, custom separators, smart clipboard paste,
/// full-width CJK normalization, and completion events/commands.
/// </summary>
[TemplatePart(SlotsHostPartName, typeof(StackPanel))]
[PseudoClasses(":small", ":medium", ":large", ":success", ":warning", ":error", ":readonly", ":password", ":complete", ":focused-control")]
public class OtpInput : TemplatedControl
{
    internal const string SlotsHostPartName = "PART_SlotsHost";

    private const int MinLength = 1;
    private const int MaxLength = 32;

    /// <summary>Defines the <see cref="Value"/> property.</summary>
    public static readonly StyledProperty<string?> ValueProperty =
        AvaloniaProperty.Register<OtpInput, string?>(
            nameof(Value),
            defaultValue: string.Empty,
            defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Defines the <see cref="Length"/> property.</summary>
    public static readonly StyledProperty<int> LengthProperty =
        AvaloniaProperty.Register<OtpInput, int>(
            nameof(Length),
            defaultValue: 6,
            validate: static v => v is >= MinLength and <= MaxLength);

    /// <summary>Defines the <see cref="Size"/> property.</summary>
    public static readonly StyledProperty<OtpInputSize> SizeProperty =
        AvaloniaProperty.Register<OtpInput, OtpInputSize>(nameof(Size), OtpInputSize.Medium);

    /// <summary>Defines the <see cref="Status"/> property.</summary>
    public static readonly StyledProperty<OtpInputStatus> StatusProperty =
        AvaloniaProperty.Register<OtpInput, OtpInputStatus>(nameof(Status), OtpInputStatus.Default);

    /// <summary>Defines the <see cref="IsPassword"/> property.</summary>
    public static readonly StyledProperty<bool> IsPasswordProperty =
        AvaloniaProperty.Register<OtpInput, bool>(nameof(IsPassword), false);

    /// <summary>Defines the <see cref="PasswordChar"/> property.</summary>
    public static readonly StyledProperty<char> PasswordCharProperty =
        AvaloniaProperty.Register<OtpInput, char>(nameof(PasswordChar), '●');

    /// <summary>Defines the <see cref="IsReadOnly"/> property.</summary>
    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<OtpInput, bool>(nameof(IsReadOnly), false);

    /// <summary>Defines the <see cref="SlotSpacing"/> property.</summary>
    public static readonly StyledProperty<double> SlotSpacingProperty =
        AvaloniaProperty.Register<OtpInput, double>(
            nameof(SlotSpacing),
            defaultValue: 8.0,
            validate: static v => double.IsFinite(v) && v >= 0);

    /// <summary>Defines the <see cref="PlaceholderChar"/> property.</summary>
    public static readonly StyledProperty<string?> PlaceholderCharProperty =
        AvaloniaProperty.Register<OtpInput, string?>(nameof(PlaceholderChar));

    /// <summary>Defines the <see cref="Separator"/> property.</summary>
    public static readonly StyledProperty<object?> SeparatorProperty =
        AvaloniaProperty.Register<OtpInput, object?>(nameof(Separator));

    /// <summary>Defines the <see cref="SeparatorTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> SeparatorTemplateProperty =
        AvaloniaProperty.Register<OtpInput, IDataTemplate?>(nameof(SeparatorTemplate));

    /// <summary>Defines the <see cref="SeparatorInterval"/> property.</summary>
    public static readonly StyledProperty<int> SeparatorIntervalProperty =
        AvaloniaProperty.Register<OtpInput, int>(
            nameof(SeparatorInterval),
            defaultValue: 1,
            validate: static v => v >= 1);

    /// <summary>Defines the <see cref="SeparatorFactory"/> property.</summary>
    public static readonly StyledProperty<Func<int, object?>?> SeparatorFactoryProperty =
        AvaloniaProperty.Register<OtpInput, Func<int, object?>?>(nameof(SeparatorFactory));

    /// <summary>Defines the <see cref="InputMode"/> property.</summary>
    public static readonly StyledProperty<TextInputMode> InputModeProperty =
        AvaloniaProperty.Register<OtpInput, TextInputMode>(nameof(InputMode), TextInputMode.DigitsOnly);

    /// <summary>Defines the <see cref="CharacterCasing"/> property.</summary>
    public static readonly StyledProperty<TextInputCharacterCasing> CharacterCasingProperty =
        AvaloniaProperty.Register<OtpInput, TextInputCharacterCasing>(
            nameof(CharacterCasing),
            TextInputCharacterCasing.Normal);

    /// <summary>Defines the <see cref="NormalizeFullWidth"/> property.</summary>
    public static readonly StyledProperty<bool> NormalizeFullWidthProperty =
        AvaloniaProperty.Register<OtpInput, bool>(nameof(NormalizeFullWidth), true);

    /// <summary>Defines the <see cref="AllowedCharacters"/> property.</summary>
    public static readonly StyledProperty<string?> AllowedCharactersProperty =
        AvaloniaProperty.Register<OtpInput, string?>(nameof(AllowedCharacters));

    /// <summary>Defines the <see cref="AllowInputPredicate"/> property.</summary>
    public static readonly StyledProperty<Func<char, int, bool>?> AllowInputPredicateProperty =
        AvaloniaProperty.Register<OtpInput, Func<char, int, bool>?>(nameof(AllowInputPredicate));

    /// <summary>Defines the <see cref="CompletedCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> CompletedCommandProperty =
        AvaloniaProperty.Register<OtpInput, ICommand?>(nameof(CompletedCommand));

    /// <summary>Defines the <see cref="CompletedCommandParameter"/> property.</summary>
    public static readonly StyledProperty<object?> CompletedCommandParameterProperty =
        AvaloniaProperty.Register<OtpInput, object?>(nameof(CompletedCommandParameter));

    /// <summary>Defines the <see cref="SlotWidth"/> property.</summary>
    public static readonly StyledProperty<double> SlotWidthProperty =
        AvaloniaProperty.Register<OtpInput, double>(
            nameof(SlotWidth),
            defaultValue: 40.0,
            validate: static v => double.IsFinite(v) && v > 0);

    /// <summary>Defines the <see cref="SlotHeight"/> property.</summary>
    public static readonly StyledProperty<double> SlotHeightProperty =
        AvaloniaProperty.Register<OtpInput, double>(
            nameof(SlotHeight),
            defaultValue: 42.0,
            validate: static v => double.IsFinite(v) && v > 0);

    /// <summary>Defines the <see cref="SlotCornerRadius"/> property.</summary>
    public static readonly StyledProperty<CornerRadius> SlotCornerRadiusProperty =
        AvaloniaProperty.Register<OtpInput, CornerRadius>(nameof(SlotCornerRadius), new CornerRadius(8));

    /// <summary>Defines the <see cref="SlotBackground"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SlotBackgroundProperty =
        AvaloniaProperty.Register<OtpInput, IBrush?>(nameof(SlotBackground));

    /// <summary>Defines the <see cref="SlotBorderBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> SlotBorderBrushProperty =
        AvaloniaProperty.Register<OtpInput, IBrush?>(nameof(SlotBorderBrush));

    /// <summary>Defines the <see cref="FocusedBorderBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> FocusedBorderBrushProperty =
        AvaloniaProperty.Register<OtpInput, IBrush?>(nameof(FocusedBorderBrush));

    /// <summary>Defines the <see cref="StatusBackground"/> property.</summary>
    public static readonly StyledProperty<IBrush?> StatusBackgroundProperty =
        AvaloniaProperty.Register<OtpInput, IBrush?>(nameof(StatusBackground));

    /// <summary>Defines the <see cref="FocusRingShadow"/> property.</summary>
    public static readonly StyledProperty<BoxShadows> FocusRingShadowProperty =
        AvaloniaProperty.Register<OtpInput, BoxShadows>(nameof(FocusRingShadow));

    /// <summary>Defines the read-only <see cref="IsComplete"/> property.</summary>
    public static readonly DirectProperty<OtpInput, bool> IsCompleteProperty =
        AvaloniaProperty.RegisterDirect<OtpInput, bool>(nameof(IsComplete), o => o.IsComplete);

    /// <summary>Defines the read-only <see cref="ActiveIndex"/> property.</summary>
    public static readonly DirectProperty<OtpInput, int> ActiveIndexProperty =
        AvaloniaProperty.RegisterDirect<OtpInput, int>(nameof(ActiveIndex), o => o.ActiveIndex);

    /// <summary>Routed event raised when all slots are filled.</summary>
    public static readonly RoutedEvent<OtpCompletedEventArgs> CompletedEvent =
        RoutedEvent.Register<OtpInput, OtpCompletedEventArgs>(
            nameof(Completed),
            RoutingStrategies.Bubble);

    private StackPanel? _slotsHost;
    private readonly List<SlotVisual> _slotVisuals = [];
    private char?[] _slots = new char?[6];
    private string _lastPublishedValue = string.Empty;
    private int _activeIndex;
    private bool _isComplete;
    private bool _isSyncingValue;
    private bool _isAllSelected;
    private bool _caretVisible = true;
    private DispatcherTimer? _caretTimer;

    static OtpInput()
    {
        FocusableProperty.OverrideDefaultValue<OtpInput>(true);
        ClipToBoundsProperty.OverrideDefaultValue<OtpInput>(false);

        ValueProperty.Changed.AddClassHandler<OtpInput>((otp, e) => otp.OnValuePropertyChanged(e.NewValue as string));
        LengthProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.OnLengthChanged());
        SizeProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.UpdatePseudoClassesAndSlots());
        StatusProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.UpdatePseudoClassesAndSlots());
        IsPasswordProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.UpdatePseudoClassesAndSlots());
        PasswordCharProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        IsReadOnlyProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.UpdatePseudoClassesAndSlots());
        PlaceholderCharProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        SlotSpacingProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.ApplySpacing());
        SeparatorProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RebuildSlots());
        SeparatorTemplateProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RebuildSlots());
        SeparatorIntervalProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RebuildSlots());
        SeparatorFactoryProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RebuildSlots());
        SlotWidthProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        SlotHeightProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        SlotCornerRadiusProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        SlotBackgroundProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        SlotBorderBrushProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        FocusedBorderBrushProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        StatusBackgroundProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        FocusRingShadowProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        FontSizeProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        ForegroundProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
        IsEnabledProperty.Changed.AddClassHandler<OtpInput>((otp, _) => otp.RefreshSlotVisuals());
    }

    /// <summary>Initializes a new instance of the <see cref="OtpInput"/> control.</summary>
    public OtpInput()
    {
        UpdatePseudoClasses();
    }

    /// <summary>Occurs when all <see cref="Length"/> slots have been filled.</summary>
    public event EventHandler<OtpCompletedEventArgs>? Completed
    {
        add => AddHandler(CompletedEvent, value);
        remove => RemoveHandler(CompletedEvent, value);
    }

    /// <summary>Gets or sets the current verification code string.</summary>
    public string? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets the number of verification code slots (1 to 32; default 6).</summary>
    public int Length
    {
        get => GetValue(LengthProperty);
        set => SetValue(LengthProperty, value);
    }

    /// <summary>Gets or sets the preset slot size scale.</summary>
    public OtpInputSize Size
    {
        get => GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    /// <summary>Gets or sets the semantic validation status.</summary>
    public OtpInputStatus Status
    {
        get => GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }

    /// <summary>Gets or sets whether entered characters are masked with <see cref="PasswordChar"/>.</summary>
    public bool IsPassword
    {
        get => GetValue(IsPasswordProperty);
        set => SetValue(IsPasswordProperty, value);
    }

    /// <summary>Gets or sets the character rendered in filled slots when <see cref="IsPassword"/> is <c>true</c>.</summary>
    public char PasswordChar
    {
        get => GetValue(PasswordCharProperty);
        set => SetValue(PasswordCharProperty, value);
    }

    /// <summary>Gets or sets whether the control prevents editing while remaining focusable.</summary>
    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    /// <summary>Gets or sets the horizontal spacing between slots and separators in DIPs.</summary>
    public double SlotSpacing
    {
        get => GetValue(SlotSpacingProperty);
        set => SetValue(SlotSpacingProperty, value);
    }

    /// <summary>Gets or sets an optional placeholder glyph shown inside empty slots.</summary>
    public string? PlaceholderChar
    {
        get => GetValue(PlaceholderCharProperty);
        set => SetValue(PlaceholderCharProperty, value);
    }

    /// <summary>Gets or sets an optional separator content displayed between slot groups.</summary>
    public object? Separator
    {
        get => GetValue(SeparatorProperty);
        set => SetValue(SeparatorProperty, value);
    }

    /// <summary>Gets or sets an optional template used to render <see cref="Separator"/> or <see cref="SeparatorFactory"/> items.</summary>
    public IDataTemplate? SeparatorTemplate
    {
        get => GetValue(SeparatorTemplateProperty);
        set => SetValue(SeparatorTemplateProperty, value);
    }

    /// <summary>
    /// Gets or sets how many slots appear per group before inserting <see cref="Separator"/>.
    /// For example, <c>3</c> with <see cref="Length"/> = <c>6</c> produces two groups of 3 slots.
    /// </summary>
    public int SeparatorInterval
    {
        get => GetValue(SeparatorIntervalProperty);
        set => SetValue(SeparatorIntervalProperty, value);
    }

    /// <summary>
    /// Gets or sets an optional per-slot separator factory receiving the 0-based slot index
    /// immediately preceding the gap. Return <c>null</c> to omit a separator after that slot.
    /// </summary>
    public Func<int, object?>? SeparatorFactory
    {
        get => GetValue(SeparatorFactoryProperty);
        set => SetValue(SeparatorFactoryProperty, value);
    }

    /// <summary>Gets or sets the character restriction mode applied to each slot (default <see cref="TextInputMode.DigitsOnly"/>).</summary>
    public TextInputMode InputMode
    {
        get => GetValue(InputModeProperty);
        set => SetValue(InputModeProperty, value);
    }

    /// <summary>Gets or sets automatic casing conversion applied to entered letters.</summary>
    public TextInputCharacterCasing CharacterCasing
    {
        get => GetValue(CharacterCasingProperty);
        set => SetValue(CharacterCasingProperty, value);
    }

    /// <summary>Gets or sets whether full-width CJK digits and letters are automatically normalized to half-width.</summary>
    public bool NormalizeFullWidth
    {
        get => GetValue(NormalizeFullWidthProperty);
        set => SetValue(NormalizeFullWidthProperty, value);
    }

    /// <summary>Gets or sets additional permitted characters (or exclusive whitelist when <see cref="InputMode"/> is <see cref="TextInputMode.None"/>).</summary>
    public string? AllowedCharacters
    {
        get => GetValue(AllowedCharactersProperty);
        set => SetValue(AllowedCharactersProperty, value);
    }

    /// <summary>
    /// Gets or sets an optional custom predicate receiving <c>(candidateChar, slotIndex)</c> to allow
    /// or reject input on a per-slot basis.
    /// </summary>
    public Func<char, int, bool>? AllowInputPredicate
    {
        get => GetValue(AllowInputPredicateProperty);
        set => SetValue(AllowInputPredicateProperty, value);
    }

    /// <summary>Gets or sets an optional command executed when all slots are filled.</summary>
    public ICommand? CompletedCommand
    {
        get => GetValue(CompletedCommandProperty);
        set => SetValue(CompletedCommandProperty, value);
    }

    /// <summary>Gets or sets an optional parameter passed to <see cref="CompletedCommand"/>. Defaults to the completed <see cref="Value"/> when <c>null</c>.</summary>
    public object? CompletedCommandParameter
    {
        get => GetValue(CompletedCommandParameterProperty);
        set => SetValue(CompletedCommandParameterProperty, value);
    }

    /// <summary>Gets or sets the width of each slot in DIPs.</summary>
    public double SlotWidth
    {
        get => GetValue(SlotWidthProperty);
        set => SetValue(SlotWidthProperty, value);
    }

    /// <summary>Gets or sets the height of each slot in DIPs.</summary>
    public double SlotHeight
    {
        get => GetValue(SlotHeightProperty);
        set => SetValue(SlotHeightProperty, value);
    }

    /// <summary>Gets or sets the corner radius applied to each slot.</summary>
    public CornerRadius SlotCornerRadius
    {
        get => GetValue(SlotCornerRadiusProperty);
        set => SetValue(SlotCornerRadiusProperty, value);
    }

    /// <summary>Gets or sets the resting background brush of each slot.</summary>
    public IBrush? SlotBackground
    {
        get => GetValue(SlotBackgroundProperty);
        set => SetValue(SlotBackgroundProperty, value);
    }

    /// <summary>Gets or sets the resting border brush of each slot.</summary>
    public IBrush? SlotBorderBrush
    {
        get => GetValue(SlotBorderBrushProperty);
        set => SetValue(SlotBorderBrushProperty, value);
    }

    /// <summary>Gets or sets the active/focused border and caret brush.</summary>
    public IBrush? FocusedBorderBrush
    {
        get => GetValue(FocusedBorderBrushProperty);
        set => SetValue(FocusedBorderBrushProperty, value);
    }

    /// <summary>Gets or sets the subtle background tint brush used when <see cref="Status"/> is not <see cref="OtpInputStatus.Default"/>.</summary>
    public IBrush? StatusBackground
    {
        get => GetValue(StatusBackgroundProperty);
        set => SetValue(StatusBackgroundProperty, value);
    }

    /// <summary>Gets or sets the outer glow shadow applied to the active focused slot.</summary>
    public BoxShadows FocusRingShadow
    {
        get => GetValue(FocusRingShadowProperty);
        set => SetValue(FocusRingShadowProperty, value);
    }

    /// <summary>Gets whether all <see cref="Length"/> slots currently contain a character.</summary>
    public bool IsComplete => _isComplete;

    /// <summary>Gets the 0-based index of the currently active slot.</summary>
    public int ActiveIndex => _activeIndex;

    /// <summary>Focuses the control and activates the specified 0-based slot index.</summary>
    public void FocusSlot(int index)
    {
        SetActiveIndex(Math.Clamp(index, 0, Math.Max(0, _slots.Length - 1)));
        Focus();
        ResetCaretBlink();
        RefreshSlotVisuals();
    }

    /// <summary>Clears all slots and moves the active cursor back to the first slot.</summary>
    public void Clear()
    {
        Array.Clear(_slots, 0, _slots.Length);
        SetActiveIndex(0);
        PublishValueAndCompletion(raiseCompleted: false);
        ResetCaretBlink();
        RefreshSlotVisuals();
    }

    /// <summary>
    /// Pastes <paramref name="rawText"/> into the slots using the configured character filters.
    /// When the sanitized text fills at least <see cref="Length"/> characters, it populates from slot 0;
    /// otherwise it fills starting at <see cref="ActiveIndex"/>.
    /// </summary>
    public void PasteText(string? rawText)
    {
        if (IsReadOnly || !IsEnabled || string.IsNullOrEmpty(rawText))
        {
            return;
        }

        List<char> accepted = ExtractAcceptedCharacters(rawText, startIndex: 0);
        if (accepted.Count == 0)
        {
            return;
        }

        int startSlot = accepted.Count >= _slots.Length ? 0 : _activeIndex;
        if (startSlot > 0)
        {
            accepted = ExtractAcceptedCharacters(rawText, startSlot);
            if (accepted.Count == 0)
            {
                return;
            }
        }

        bool wasComplete = _isComplete;
        int cursor = startSlot;
        for (int i = 0; i < accepted.Count && cursor < _slots.Length; i++)
        {
            _slots[cursor] = accepted[i];
            cursor++;
        }

        int nextActive = FindNextFocusIndex(Math.Min(cursor, _slots.Length - 1));
        SetActiveIndex(nextActive);
        PublishValueAndCompletion(raiseCompleted: !wasComplete || startSlot == 0);
        ResetCaretBlink();
        RefreshSlotVisuals();
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(OtpInput);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _slotsHost = e.NameScope.Find<StackPanel>(SlotsHostPartName);
        ApplySpacing();
        RebuildSlots();
        SyncSlotsFromString(Value ?? string.Empty);
        RefreshSlotVisuals();
    }

    /// <inheritdoc />
    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        PseudoClasses.Set(":focused-control", true);
        if (_activeIndex < 0 || _activeIndex >= _slots.Length)
        {
            SetActiveIndex(FindFirstEmptySlotOrLast());
        }

        StartCaretBlink();
        RefreshSlotVisuals();
    }

    /// <inheritdoc />
    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        _isAllSelected = false;
        PseudoClasses.Set(":focused-control", false);
        StopCaretBlink();
        RefreshSlotVisuals();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        StopCaretBlink();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (e.Handled || IsReadOnly || !IsEnabled || string.IsNullOrEmpty(e.Text))
        {
            return;
        }

        e.Handled = true;
        if (e.Text.Length > 1)
        {
            PasteText(e.Text);
            return;
        }

        if (!TryAcceptCharacter(e.Text[0], _activeIndex, out char accepted))
        {
            return;
        }

        bool wasComplete = _isComplete;
        if (_isAllSelected)
        {
            _isAllSelected = false;
            Array.Clear(_slots, 0, _slots.Length);
            SetActiveIndex(0);
        }

        bool changed = _slots[_activeIndex] != accepted;
        _slots[_activeIndex] = accepted;
        int nextIndex = _activeIndex < _slots.Length - 1 ? _activeIndex + 1 : _activeIndex;
        SetActiveIndex(nextIndex);
        PublishValueAndCompletion(raiseCompleted: !wasComplete || changed);
        ResetCaretBlink();
        RefreshSlotVisuals();
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !IsEnabled)
        {
            return;
        }

        bool hasPrimaryModifier = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
        if (hasPrimaryModifier)
        {
            if (e.Key == Key.V && !IsReadOnly)
            {
                e.Handled = true;
                _ = PasteFromClipboardAsync();
                return;
            }

            if (e.Key == Key.C && !IsPassword)
            {
                e.Handled = true;
                _ = CopyToClipboardAsync();
                return;
            }

            if (e.Key == Key.A)
            {
                _isAllSelected = true;
                RefreshSlotVisuals();
                e.Handled = true;
                return;
            }
        }

        if (e.Key is Key.Left or Key.Right or Key.Home or Key.End)
        {
            _isAllSelected = false;
        }

        switch (e.Key)
        {
            case Key.Left:
                SetActiveIndex(Math.Max(0, _activeIndex - 1));
                ResetCaretBlink();
                RefreshSlotVisuals();
                e.Handled = true;
                break;

            case Key.Right:
                SetActiveIndex(Math.Min(_slots.Length - 1, _activeIndex + 1));
                ResetCaretBlink();
                RefreshSlotVisuals();
                e.Handled = true;
                break;

            case Key.Home:
                SetActiveIndex(0);
                ResetCaretBlink();
                RefreshSlotVisuals();
                e.Handled = true;
                break;

            case Key.End:
                SetActiveIndex(Math.Max(0, _slots.Length - 1));
                ResetCaretBlink();
                RefreshSlotVisuals();
                e.Handled = true;
                break;

            case Key.Back:
                if (!IsReadOnly)
                {
                    HandleBackspace();
                }

                e.Handled = true;
                break;

            case Key.Delete:
                if (!IsReadOnly)
                {
                    HandleDelete();
                }

                e.Handled = true;
                break;
        }
    }

    private void HandleBackspace()
    {
        if (_slots.Length == 0)
        {
            return;
        }

        if (_isAllSelected)
        {
            _isAllSelected = false;
            Clear();
            return;
        }

        if (_slots[_activeIndex].HasValue)
        {
            _slots[_activeIndex] = null;
        }
        else if (_activeIndex > 0)
        {
            int previous = _activeIndex - 1;
            _slots[previous] = null;
            SetActiveIndex(previous);
        }

        PublishValueAndCompletion(raiseCompleted: false);
        ResetCaretBlink();
        RefreshSlotVisuals();
    }

    private void HandleDelete()
    {
        if (_slots.Length == 0)
        {
            return;
        }

        if (_isAllSelected)
        {
            _isAllSelected = false;
            Clear();
            return;
        }

        if (!_slots[_activeIndex].HasValue)
        {
            return;
        }

        _slots[_activeIndex] = null;
        PublishValueAndCompletion(raiseCompleted: false);
        ResetCaretBlink();
        RefreshSlotVisuals();
    }

    private async Task PasteFromClipboardAsync()
    {
        IClipboard? clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        try
        {
            string? text = await clipboard.TryGetTextAsync();
            if (!string.IsNullOrEmpty(text))
            {
                PasteText(text);
            }
        }
        catch
        {
            // Ignore platform clipboard access failures.
        }
    }

    private async Task CopyToClipboardAsync()
    {
        IClipboard? clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        string current = BuildValueString();
        if (clipboard is null || string.IsNullOrEmpty(current))
        {
            return;
        }

        try
        {
            await clipboard.SetTextAsync(current);
        }
        catch
        {
            // Ignore platform clipboard access failures.
        }
    }

    private void OnLengthChanged()
    {
        int targetLength = Math.Clamp(Length, MinLength, MaxLength);
        char?[] resized = new char?[targetLength];
        int copyCount = Math.Min(_slots.Length, targetLength);
        Array.Copy(_slots, resized, copyCount);
        _slots = resized;

        SetActiveIndex(Math.Clamp(_activeIndex, 0, targetLength - 1));
        RebuildSlots();
        PublishValueAndCompletion(raiseCompleted: false);
        RefreshSlotVisuals();
    }

    private void OnValuePropertyChanged(string? newValue)
    {
        if (_isSyncingValue)
        {
            return;
        }

        string incoming = newValue ?? string.Empty;
        if (string.Equals(incoming, _lastPublishedValue, StringComparison.Ordinal))
        {
            return;
        }

        SyncSlotsFromString(incoming);
        SetActiveIndex(FindFirstEmptySlotOrLast());
        RefreshSlotVisuals();
    }

    private void SyncSlotsFromString(string raw)
    {
        Array.Clear(_slots, 0, _slots.Length);
        List<char> accepted = ExtractAcceptedCharacters(raw, startIndex: 0);
        int count = Math.Min(accepted.Count, _slots.Length);
        for (int i = 0; i < count; i++)
        {
            _slots[i] = accepted[i];
        }

        string normalized = BuildValueString();
        _lastPublishedValue = normalized;
        UpdateCompletionState();

        if (!string.Equals(normalized, raw, StringComparison.Ordinal))
        {
            _isSyncingValue = true;
            try
            {
                SetCurrentValue(ValueProperty, normalized);
            }
            finally
            {
                _isSyncingValue = false;
            }
        }
    }

    private void PublishValueAndCompletion(bool raiseCompleted)
    {
        string value = BuildValueString();
        _lastPublishedValue = value;
        bool nowComplete = UpdateCompletionState();

        _isSyncingValue = true;
        try
        {
            SetCurrentValue(ValueProperty, value);
        }
        finally
        {
            _isSyncingValue = false;
        }

        UpdateAutomationProperties(value);

        if (raiseCompleted && nowComplete)
        {
            RaiseEvent(new OtpCompletedEventArgs(CompletedEvent, this, value));

            ICommand? command = CompletedCommand;
            if (command is not null)
            {
                object parameter = CompletedCommandParameter ?? value;
                if (command.CanExecute(parameter))
                {
                    command.Execute(parameter);
                }
            }
        }
    }

    private bool UpdateCompletionState()
    {
        bool complete = _slots.Length > 0;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (!_slots[i].HasValue)
            {
                complete = false;
                break;
            }
        }

        SetAndRaise(IsCompleteProperty, ref _isComplete, complete);
        PseudoClasses.Set(":complete", complete);
        return complete;
    }

    private string BuildValueString()
    {
        StringBuilder sb = new(_slots.Length);
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] is { } ch)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    private List<char> ExtractAcceptedCharacters(string raw, int startIndex)
    {
        List<char> accepted = new(Math.Min(raw.Length, _slots.Length));
        int slotIndex = startIndex;

        for (int i = 0; i < raw.Length && slotIndex < _slots.Length; i++)
        {
            if (TryAcceptCharacter(raw[i], slotIndex, out char ch))
            {
                accepted.Add(ch);
                slotIndex++;
            }
        }

        return accepted;
    }

    private bool TryAcceptCharacter(char raw, int slotIndex, out char accepted)
    {
        var options = new TextInputFilterOptions
        {
            Mode = InputMode,
            CharacterCasing = CharacterCasing,
            NormalizeFullWidth = NormalizeFullWidth,
            AllowedCharacters = AllowedCharacters,
            AllowNegative = false,
            DecimalPlaces = 0,
            Culture = CultureInfo.InvariantCulture,
        };

        TextInputFilterResult result = TextInputFilterEngine.FilterEdit(
            new TextInputEditContext(string.Empty, raw.ToString(), 0, 0, 1),
            options);

        if (result.Text.Length != 1)
        {
            accepted = default;
            return false;
        }

        char candidate = result.Text[0];
        if (AllowInputPredicate is { } predicate && !predicate(candidate, slotIndex))
        {
            accepted = default;
            return false;
        }

        accepted = candidate;
        return true;
    }

    private int FindFirstEmptySlotOrLast()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (!_slots[i].HasValue)
            {
                return i;
            }
        }

        return Math.Max(0, _slots.Length - 1);
    }

    private int FindNextFocusIndex(int preferred)
    {
        for (int i = preferred; i < _slots.Length; i++)
        {
            if (!_slots[i].HasValue)
            {
                return i;
            }
        }

        return Math.Clamp(preferred, 0, Math.Max(0, _slots.Length - 1));
    }

    private void SetActiveIndex(int index) =>
        SetAndRaise(ActiveIndexProperty, ref _activeIndex, index);

    private void UpdatePseudoClassesAndSlots()
    {
        UpdatePseudoClasses();
        RefreshSlotVisuals();
    }

    private void UpdatePseudoClasses()
    {
        PseudoClasses.Set(":small", Size == OtpInputSize.Small);
        PseudoClasses.Set(":medium", Size == OtpInputSize.Medium);
        PseudoClasses.Set(":large", Size == OtpInputSize.Large);
        PseudoClasses.Set(":success", Status == OtpInputStatus.Success);
        PseudoClasses.Set(":warning", Status == OtpInputStatus.Warning);
        PseudoClasses.Set(":error", Status == OtpInputStatus.Error);
        PseudoClasses.Set(":readonly", IsReadOnly);
        PseudoClasses.Set(":password", IsPassword);
    }

    private void ApplySpacing()
    {
        if (_slotsHost is not null)
        {
            _slotsHost.Spacing = SlotSpacing;
        }
    }

    private void RebuildSlots()
    {
        if (_slotsHost is null)
        {
            return;
        }

        for (int i = 0; i < _slotVisuals.Count; i++)
        {
            _slotVisuals[i].Border.PointerPressed -= OnSlotPointerPressed;
            _slotVisuals[i].Border.PointerEntered -= OnSlotPointerHoverChanged;
            _slotVisuals[i].Border.PointerExited -= OnSlotPointerHoverChanged;
        }

        _slotVisuals.Clear();
        _slotsHost.Children.Clear();

        int length = _slots.Length;
        for (int i = 0; i < length; i++)
        {
            TextBlock glyph = new()
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeight.SemiBold,
                IsHitTestVisible = false,
            };

            Border caret = new()
            {
                Width = 1.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = new CornerRadius(1),
                IsHitTestVisible = false,
                IsVisible = false,
            };

            Panel content = new()
            {
                Children = { glyph, caret },
            };

            Border border = new()
            {
                BorderThickness = new Thickness(1.5),
                Cursor = new Cursor(StandardCursorType.Ibeam),
                Tag = i,
                Child = content,
            };
            border.PointerPressed += OnSlotPointerPressed;
            border.PointerEntered += OnSlotPointerHoverChanged;
            border.PointerExited += OnSlotPointerHoverChanged;

            _slotVisuals.Add(new SlotVisual(i, border, glyph, caret));
            _slotsHost.Children.Add(border);

            if (i < length - 1 && ResolveSeparatorContent(i) is { } separatorContent)
            {
                ContentPresenter separatorPresenter = new()
                {
                    Content = separatorContent,
                    ContentTemplate = SeparatorTemplate,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false,
                };
                _slotsHost.Children.Add(separatorPresenter);
            }
        }

        RefreshSlotVisuals();
    }

    private object? ResolveSeparatorContent(int slotIndex)
    {
        if (SeparatorFactory is { } factory)
        {
            return factory(slotIndex);
        }

        if (Separator is null)
        {
            return null;
        }

        int interval = Math.Max(1, SeparatorInterval);
        return (slotIndex + 1) % interval == 0 ? Separator : null;
    }

    private void OnSlotPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsEnabled || sender is not Border { Tag: int slotIndex })
        {
            return;
        }

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _isAllSelected = false;
            SetActiveIndex(Math.Clamp(slotIndex, 0, Math.Max(0, _slots.Length - 1)));
            Focus();
            ResetCaretBlink();
            RefreshSlotVisuals();
            e.Handled = true;
        }
    }

    private void OnSlotPointerHoverChanged(object? sender, PointerEventArgs e) => RefreshSlotVisuals();

    private void RefreshSlotVisuals()
    {
        if (_slotVisuals.Count == 0)
        {
            return;
        }

        bool controlFocused = IsFocused || IsKeyboardFocusWithin;
        bool hasStatus = Status != OtpInputStatus.Default;
        IBrush? baseBackground = hasStatus ? (StatusBackground ?? SlotBackground) : SlotBackground;
        IBrush? baseBorder = SlotBorderBrush;
        IBrush? activeBorder = FocusedBorderBrush ?? SlotBorderBrush;
        double caretHeight = Math.Max(14.0, SlotHeight * 0.44);
        double fontSize = FontSize;
        bool isPassword = IsPassword;
        char passwordChar = PasswordChar;
        string? placeholder = PlaceholderChar;

        for (int i = 0; i < _slotVisuals.Count; i++)
        {
            SlotVisual slot = _slotVisuals[i];
            char? ch = i < _slots.Length ? _slots[i] : null;
            bool isActive = controlFocused && (i == _activeIndex || _isAllSelected) && IsEnabled;
            bool isHovered = slot.Border.IsPointerOver && IsEnabled;

            slot.Border.Width = SlotWidth;
            slot.Border.Height = SlotHeight;
            slot.Border.CornerRadius = SlotCornerRadius;
            slot.Border.Background = baseBackground;
            slot.Border.BorderBrush = isActive || isHovered ? activeBorder : baseBorder;
            slot.Border.BoxShadow = isActive ? FocusRingShadow : default;

            if (ch.HasValue)
            {
                slot.Glyph.Text = isPassword ? passwordChar.ToString() : ch.Value.ToString();
                slot.Glyph.FontSize = isPassword ? Math.Max(10.0, fontSize * 0.72) : fontSize;
                slot.Glyph.Opacity = 1.0;
                slot.Glyph.Foreground = Foreground;
            }
            else if (!string.IsNullOrEmpty(placeholder) && !(isActive && !IsReadOnly))
            {
                slot.Glyph.Text = placeholder;
                slot.Glyph.FontSize = fontSize;
                slot.Glyph.Opacity = 0.35;
                slot.Glyph.Foreground = Foreground;
            }
            else
            {
                slot.Glyph.Text = string.Empty;
            }

            slot.Caret.Height = caretHeight;
            slot.Caret.Background = activeBorder ?? Foreground;
            slot.Caret.IsVisible = isActive && !ch.HasValue && !IsReadOnly && _caretVisible;
        }
    }

    private void StartCaretBlink()
    {
        if (IsReadOnly || !IsEnabled)
        {
            StopCaretBlink();
            return;
        }

        _caretVisible = true;
        if (_caretTimer is null)
        {
            _caretTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(530) };
            _caretTimer.Tick += OnCaretTimerTick;
        }

        _caretTimer.Stop();
        _caretTimer.Start();
    }

    private void ResetCaretBlink()
    {
        if ((IsFocused || IsKeyboardFocusWithin) && !IsReadOnly && IsEnabled)
        {
            StartCaretBlink();
        }
    }

    private void StopCaretBlink()
    {
        _caretTimer?.Stop();
        _caretVisible = false;
    }

    private void OnCaretTimerTick(object? sender, EventArgs e)
    {
        if (!(IsFocused || IsKeyboardFocusWithin) || IsReadOnly || !IsEnabled)
        {
            StopCaretBlink();
            RefreshSlotVisuals();
            return;
        }

        _caretVisible = !_caretVisible;
        RefreshSlotVisuals();
    }

    private void UpdateAutomationProperties(string value)
    {
        AutomationProperties.SetHelpText(
            this,
            IsPassword
                ? $"{value.Length} of {_slots.Length} characters entered"
                : $"{value.Length} of {_slots.Length} characters: {value}");
    }

    private sealed class SlotVisual(int index, Border border, TextBlock glyph, Border caret)
    {
        public int Index { get; } = index;

        public Border Border { get; } = border;

        public TextBlock Glyph { get; } = glyph;

        public Border Caret { get; } = caret;
    }
}
