using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Aviora.Core.Input;

namespace Aviora.Controls;

/// <summary>
/// Attached-property helper that constrains and normalizes text input on any <see cref="TextBox"/>
/// without replacing its control type or theme. Supports digits-only, signed/unsigned integers,
/// fixed-precision decimals with min/max clamping, English letters, alphanumeric, hexadecimal,
/// full-width CJK normalization, character whitelists/blacklists, regex patterns, and custom
/// <see cref="ITextInputFilter"/> strategies.
/// </summary>
public static class TextInputAssist
{
    private static readonly ConditionalWeakTable<TextBox, TextInputAttachment> Attachments = new();

    /// <summary>Defines the <c>IsEnabled</c> attached property.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>(
            "IsEnabled",
            typeof(TextInputAssist),
            defaultValue: true);

    /// <summary>Defines the <c>Mode</c> attached property.</summary>
    public static readonly AttachedProperty<TextInputMode> ModeProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextInputMode>(
            "Mode",
            typeof(TextInputAssist),
            defaultValue: TextInputMode.None);

    /// <summary>Defines the <c>DecimalPlaces</c> attached property.</summary>
    public static readonly AttachedProperty<int?> DecimalPlacesProperty =
        AvaloniaProperty.RegisterAttached<TextBox, int?>(
            "DecimalPlaces",
            typeof(TextInputAssist),
            defaultValue: null,
            validate: static v => v is null || v >= 0);

    /// <summary>Defines the <c>Minimum</c> attached property.</summary>
    public static readonly AttachedProperty<decimal?> MinimumProperty =
        AvaloniaProperty.RegisterAttached<TextBox, decimal?>(
            "Minimum",
            typeof(TextInputAssist),
            defaultValue: null);

    /// <summary>Defines the <c>Maximum</c> attached property.</summary>
    public static readonly AttachedProperty<decimal?> MaximumProperty =
        AvaloniaProperty.RegisterAttached<TextBox, decimal?>(
            "Maximum",
            typeof(TextInputAssist),
            defaultValue: null);

    /// <summary>Defines the <c>AllowNegative</c> attached property.</summary>
    public static readonly AttachedProperty<bool?> AllowNegativeProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool?>(
            "AllowNegative",
            typeof(TextInputAssist),
            defaultValue: null);

    /// <summary>Defines the <c>AllowWhitespace</c> attached property.</summary>
    public static readonly AttachedProperty<bool> AllowWhitespaceProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>(
            "AllowWhitespace",
            typeof(TextInputAssist),
            defaultValue: false);

    /// <summary>Defines the <c>PadDecimalPlaces</c> attached property.</summary>
    public static readonly AttachedProperty<bool> PadDecimalPlacesProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>(
            "PadDecimalPlaces",
            typeof(TextInputAssist),
            defaultValue: false);

    /// <summary>Defines the <c>NormalizeFullWidth</c> attached property.</summary>
    public static readonly AttachedProperty<bool> NormalizeFullWidthProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>(
            "NormalizeFullWidth",
            typeof(TextInputAssist),
            defaultValue: true);

    /// <summary>Defines the <c>TrimOnCommit</c> attached property.</summary>
    public static readonly AttachedProperty<bool> TrimOnCommitProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>(
            "TrimOnCommit",
            typeof(TextInputAssist),
            defaultValue: false);

    /// <summary>Defines the <c>CharacterCasing</c> attached property.</summary>
    public static readonly AttachedProperty<TextInputCharacterCasing> CharacterCasingProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextInputCharacterCasing>(
            "CharacterCasing",
            typeof(TextInputAssist),
            defaultValue: TextInputCharacterCasing.Normal);

    /// <summary>Defines the <c>CoerceTrigger</c> attached property.</summary>
    public static readonly AttachedProperty<TextInputCoerceTrigger> CoerceTriggerProperty =
        AvaloniaProperty.RegisterAttached<TextBox, TextInputCoerceTrigger>(
            "CoerceTrigger",
            typeof(TextInputAssist),
            defaultValue: TextInputCoerceTrigger.LostFocusAndEnter);

    /// <summary>Defines the <c>AllowedCharacters</c> attached property.</summary>
    public static readonly AttachedProperty<string?> AllowedCharactersProperty =
        AvaloniaProperty.RegisterAttached<TextBox, string?>(
            "AllowedCharacters",
            typeof(TextInputAssist),
            defaultValue: null);

    /// <summary>Defines the <c>DisallowedCharacters</c> attached property.</summary>
    public static readonly AttachedProperty<string?> DisallowedCharactersProperty =
        AvaloniaProperty.RegisterAttached<TextBox, string?>(
            "DisallowedCharacters",
            typeof(TextInputAssist),
            defaultValue: null);

    /// <summary>Defines the <c>Pattern</c> attached property.</summary>
    public static readonly AttachedProperty<string?> PatternProperty =
        AvaloniaProperty.RegisterAttached<TextBox, string?>(
            "Pattern",
            typeof(TextInputAssist),
            defaultValue: null);

    /// <summary>Defines the <c>Culture</c> attached property.</summary>
    public static readonly AttachedProperty<CultureInfo?> CultureProperty =
        AvaloniaProperty.RegisterAttached<TextBox, CultureInfo?>(
            "Culture",
            typeof(TextInputAssist),
            defaultValue: null);

    /// <summary>Defines the <c>CustomFilter</c> attached property.</summary>
    public static readonly AttachedProperty<ITextInputFilter?> CustomFilterProperty =
        AvaloniaProperty.RegisterAttached<TextBox, ITextInputFilter?>(
            "CustomFilter",
            typeof(TextInputAssist),
            defaultValue: null);

    /// <summary>
    /// Routed event raised when candidate text input is rejected or sanitized by <see cref="TextInputAssist"/>.
    /// </summary>
    public static readonly RoutedEvent<TextInputRejectedEventArgs> InputRejectedEvent =
        RoutedEvent.Register<TextBox, TextInputRejectedEventArgs>(
            "InputRejected",
            RoutingStrategies.Bubble);

    static TextInputAssist()
    {
        IsEnabledProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        ModeProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        DecimalPlacesProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        MinimumProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        MaximumProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        AllowNegativeProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        AllowWhitespaceProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        PadDecimalPlacesProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        NormalizeFullWidthProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        TrimOnCommitProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        CharacterCasingProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        CoerceTriggerProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        AllowedCharactersProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        DisallowedCharactersProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        PatternProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        CultureProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
        CustomFilterProperty.Changed.AddClassHandler<TextBox>((tb, _) => SynchronizeAttachment(tb));
    }

    /// <summary>Gets whether input filtering is enabled for <paramref name="element"/>.</summary>
    public static bool GetIsEnabled(TextBox element) => element.GetValue(IsEnabledProperty);

    /// <summary>Sets whether input filtering is enabled for <paramref name="element"/>.</summary>
    public static void SetIsEnabled(TextBox element, bool value) => element.SetValue(IsEnabledProperty, value);

    /// <summary>Gets the built-in restriction mode for <paramref name="element"/>.</summary>
    public static TextInputMode GetMode(TextBox element) => element.GetValue(ModeProperty);

    /// <summary>Sets the built-in restriction mode for <paramref name="element"/>.</summary>
    public static void SetMode(TextBox element, TextInputMode value) => element.SetValue(ModeProperty, value);

    /// <summary>Gets the maximum fractional digit precision for <paramref name="element"/>.</summary>
    public static int? GetDecimalPlaces(TextBox element) => element.GetValue(DecimalPlacesProperty);

    /// <summary>Sets the maximum fractional digit precision for <paramref name="element"/>.</summary>
    public static void SetDecimalPlaces(TextBox element, int? value) => element.SetValue(DecimalPlacesProperty, value);

    /// <summary>Gets the inclusive numeric minimum for <paramref name="element"/>.</summary>
    public static decimal? GetMinimum(TextBox element) => element.GetValue(MinimumProperty);

    /// <summary>Sets the inclusive numeric minimum for <paramref name="element"/>.</summary>
    public static void SetMinimum(TextBox element, decimal? value) => element.SetValue(MinimumProperty, value);

    /// <summary>Gets the inclusive numeric maximum for <paramref name="element"/>.</summary>
    public static decimal? GetMaximum(TextBox element) => element.GetValue(MaximumProperty);

    /// <summary>Sets the inclusive numeric maximum for <paramref name="element"/>.</summary>
    public static void SetMaximum(TextBox element, decimal? value) => element.SetValue(MaximumProperty, value);

    /// <summary>Gets whether negative numeric values are permitted on <paramref name="element"/>.</summary>
    public static bool? GetAllowNegative(TextBox element) => element.GetValue(AllowNegativeProperty);

    /// <summary>Sets whether negative numeric values are permitted on <paramref name="element"/>.</summary>
    public static void SetAllowNegative(TextBox element, bool? value) => element.SetValue(AllowNegativeProperty, value);

    /// <summary>Gets whether whitespace is permitted in letter and alphanumeric modes on <paramref name="element"/>.</summary>
    public static bool GetAllowWhitespace(TextBox element) => element.GetValue(AllowWhitespaceProperty);

    /// <summary>Sets whether whitespace is permitted in letter and alphanumeric modes on <paramref name="element"/>.</summary>
    public static void SetAllowWhitespace(TextBox element, bool value) => element.SetValue(AllowWhitespaceProperty, value);

    /// <summary>Gets whether commit-time normalization pads decimal places on <paramref name="element"/>.</summary>
    public static bool GetPadDecimalPlaces(TextBox element) => element.GetValue(PadDecimalPlacesProperty);

    /// <summary>Sets whether commit-time normalization pads decimal places on <paramref name="element"/>.</summary>
    public static void SetPadDecimalPlaces(TextBox element, bool value) => element.SetValue(PadDecimalPlacesProperty, value);

    /// <summary>Gets whether full-width characters are normalized to half-width on <paramref name="element"/>.</summary>
    public static bool GetNormalizeFullWidth(TextBox element) => element.GetValue(NormalizeFullWidthProperty);

    /// <summary>Sets whether full-width characters are normalized to half-width on <paramref name="element"/>.</summary>
    public static void SetNormalizeFullWidth(TextBox element, bool value) => element.SetValue(NormalizeFullWidthProperty, value);

    /// <summary>Gets whether whitespace is trimmed on commit for <paramref name="element"/>.</summary>
    public static bool GetTrimOnCommit(TextBox element) => element.GetValue(TrimOnCommitProperty);

    /// <summary>Sets whether whitespace is trimmed on commit for <paramref name="element"/>.</summary>
    public static void SetTrimOnCommit(TextBox element, bool value) => element.SetValue(TrimOnCommitProperty, value);

    /// <summary>Gets the automatic character casing transform for <paramref name="element"/>.</summary>
    public static TextInputCharacterCasing GetCharacterCasing(TextBox element) => element.GetValue(CharacterCasingProperty);

    /// <summary>Sets the automatic character casing transform for <paramref name="element"/>.</summary>
    public static void SetCharacterCasing(TextBox element, TextInputCharacterCasing value) => element.SetValue(CharacterCasingProperty, value);

    /// <summary>Gets when commit-time normalization runs for <paramref name="element"/>.</summary>
    public static TextInputCoerceTrigger GetCoerceTrigger(TextBox element) => element.GetValue(CoerceTriggerProperty);

    /// <summary>Sets when commit-time normalization runs for <paramref name="element"/>.</summary>
    public static void SetCoerceTrigger(TextBox element, TextInputCoerceTrigger value) => element.SetValue(CoerceTriggerProperty, value);

    /// <summary>Gets the allowed character whitelist/extension string for <paramref name="element"/>.</summary>
    public static string? GetAllowedCharacters(TextBox element) => element.GetValue(AllowedCharactersProperty);

    /// <summary>Sets the allowed character whitelist/extension string for <paramref name="element"/>.</summary>
    public static void SetAllowedCharacters(TextBox element, string? value) => element.SetValue(AllowedCharactersProperty, value);

    /// <summary>Gets the disallowed character blacklist string for <paramref name="element"/>.</summary>
    public static string? GetDisallowedCharacters(TextBox element) => element.GetValue(DisallowedCharactersProperty);

    /// <summary>Sets the disallowed character blacklist string for <paramref name="element"/>.</summary>
    public static void SetDisallowedCharacters(TextBox element, string? value) => element.SetValue(DisallowedCharactersProperty, value);

    /// <summary>Gets the optional regular expression pattern enforced on <paramref name="element"/>.</summary>
    public static string? GetPattern(TextBox element) => element.GetValue(PatternProperty);

    /// <summary>Sets the optional regular expression pattern enforced on <paramref name="element"/>.</summary>
    public static void SetPattern(TextBox element, string? value) => element.SetValue(PatternProperty, value);

    /// <summary>Gets the optional culture used for numeric parsing and casing on <paramref name="element"/>.</summary>
    public static CultureInfo? GetCulture(TextBox element) => element.GetValue(CultureProperty);

    /// <summary>Sets the optional culture used for numeric parsing and casing on <paramref name="element"/>.</summary>
    public static void SetCulture(TextBox element, CultureInfo? value) => element.SetValue(CultureProperty, value);

    /// <summary>Gets the optional custom <see cref="ITextInputFilter"/> attached to <paramref name="element"/>.</summary>
    public static ITextInputFilter? GetCustomFilter(TextBox element) => element.GetValue(CustomFilterProperty);

    /// <summary>Sets the optional custom <see cref="ITextInputFilter"/> attached to <paramref name="element"/>.</summary>
    public static void SetCustomFilter(TextBox element, ITextInputFilter? value) => element.SetValue(CustomFilterProperty, value);

    /// <summary>Adds a handler for <see cref="InputRejectedEvent"/> on <paramref name="element"/>.</summary>
    public static void AddInputRejectedHandler(Interactive element, EventHandler<TextInputRejectedEventArgs> handler) =>
        element.AddHandler(InputRejectedEvent, handler);

    /// <summary>Removes a handler for <see cref="InputRejectedEvent"/> from <paramref name="element"/>.</summary>
    public static void RemoveInputRejectedHandler(Interactive element, EventHandler<TextInputRejectedEventArgs> handler) =>
        element.RemoveHandler(InputRejectedEvent, handler);

    /// <summary>
    /// Builds a <see cref="TextInputFilterOptions"/> snapshot from the attached properties currently set on <paramref name="textBox"/>.
    /// </summary>
    public static TextInputFilterOptions GetFilterOptions(TextBox textBox)
    {
        ArgumentNullException.ThrowIfNull(textBox);

        return new TextInputFilterOptions
        {
            Mode = GetMode(textBox),
            DecimalPlaces = GetDecimalPlaces(textBox),
            Minimum = GetMinimum(textBox),
            Maximum = GetMaximum(textBox),
            AllowNegative = GetAllowNegative(textBox),
            AllowWhitespace = GetAllowWhitespace(textBox),
            PadDecimalPlaces = GetPadDecimalPlaces(textBox),
            NormalizeFullWidth = GetNormalizeFullWidth(textBox),
            TrimOnCommit = GetTrimOnCommit(textBox),
            CharacterCasing = GetCharacterCasing(textBox),
            CoerceTrigger = GetCoerceTrigger(textBox),
            AllowedCharacters = GetAllowedCharacters(textBox),
            DisallowedCharacters = GetDisallowedCharacters(textBox),
            Pattern = GetPattern(textBox),
            Culture = GetCulture(textBox),
            CustomFilter = GetCustomFilter(textBox),
        };
    }

    /// <summary>
    /// Explicitly runs commit-time normalization (trimming, range clamping, and decimal padding)
    /// on <paramref name="textBox"/> and returns the resulting text.
    /// </summary>
    public static string Coerce(TextBox textBox)
    {
        ArgumentNullException.ThrowIfNull(textBox);

        if (!GetIsEnabled(textBox))
        {
            return textBox.Text ?? string.Empty;
        }

        if (Attachments.TryGetValue(textBox, out TextInputAttachment? attachment))
        {
            return attachment.CoerceNow(force: true);
        }

        TextInputFilterOptions options = GetFilterOptions(textBox);
        string current = textBox.Text ?? string.Empty;
        if (!options.HasActiveRules)
        {
            return current;
        }

        string coerced = TextInputFilterEngine.CoerceCommit(current, options);
        if (!string.Equals(coerced, current, StringComparison.Ordinal))
        {
            textBox.SetCurrentValue(TextBox.TextProperty, coerced);
            int clampedCaret = Math.Min(textBox.CaretIndex, coerced.Length);
            textBox.SelectionStart = clampedCaret;
            textBox.SelectionEnd = clampedCaret;
            textBox.CaretIndex = clampedCaret;
        }

        return coerced;
    }

    private static void SynchronizeAttachment(TextBox textBox)
    {
        TextInputFilterOptions options = GetFilterOptions(textBox);
        bool shouldAttach = GetIsEnabled(textBox) && options.HasActiveRules;

        if (shouldAttach)
        {
            TextInputAttachment attachment = Attachments.GetValue(textBox, static tb => new TextInputAttachment(tb));
            attachment.UpdateOptions(options);
        }
        else if (Attachments.TryGetValue(textBox, out TextInputAttachment? existing))
        {
            existing.Detach();
            Attachments.Remove(textBox);
        }
    }

    private sealed class TextInputAttachment
    {
        private readonly TextBox _textBox;
        private TextInputFilterOptions _options;
        private string _lastAcceptedText;
        private bool _isAttached;
        private bool _isUpdating;
        private bool _pendingPaste;

        public TextInputAttachment(TextBox textBox)
        {
            _textBox = textBox;
            _options = GetFilterOptions(textBox);
            _lastAcceptedText = textBox.Text ?? string.Empty;
            Attach();
        }

        public void UpdateOptions(TextInputFilterOptions options)
        {
            _options = options;
            if (!_isAttached)
            {
                Attach();
            }
        }

        public void Detach()
        {
            if (!_isAttached)
            {
                return;
            }

            _isAttached = false;
            _textBox.RemoveHandler(InputElement.TextInputEvent, OnTextInput);
            _textBox.RemoveHandler(TextBox.PastingFromClipboardEvent, OnPastingFromClipboard);
            _textBox.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
            _textBox.LostFocus -= OnLostFocus;
            _textBox.PropertyChanged -= OnTextBoxPropertyChanged;
        }

        public string CoerceNow(bool force)
        {
            if (_isUpdating)
            {
                return _textBox.Text ?? string.Empty;
            }

            if (!force && _options.CoerceTrigger == TextInputCoerceTrigger.None)
            {
                return _textBox.Text ?? string.Empty;
            }

            string current = _textBox.Text ?? string.Empty;
            TextInputFilterOptions effectiveOptions = force && _options.CoerceTrigger == TextInputCoerceTrigger.None
                ? CloneWithCommitTrigger(_options)
                : _options;

            string coerced = ApplyMaxLength(TextInputFilterEngine.CoerceCommit(current, effectiveOptions));
            if (!string.Equals(coerced, current, StringComparison.Ordinal))
            {
                int nextCaret = Math.Min(_textBox.CaretIndex, coerced.Length);
                ApplyText(coerced, nextCaret);
            }
            else
            {
                _lastAcceptedText = current;
            }

            return coerced;
        }

        private void Attach()
        {
            if (_isAttached)
            {
                return;
            }

            _isAttached = true;
            _lastAcceptedText = _textBox.Text ?? string.Empty;
            _textBox.AddHandler(InputElement.TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
            _textBox.AddHandler(TextBox.PastingFromClipboardEvent, OnPastingFromClipboard, RoutingStrategies.Tunnel);
            _textBox.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
            _textBox.LostFocus += OnLostFocus;
            _textBox.PropertyChanged += OnTextBoxPropertyChanged;
        }

        private void OnTextInput(object? sender, TextInputEventArgs e)
        {
            if (_isUpdating || e.Handled || string.IsNullOrEmpty(e.Text) || _textBox.IsReadOnly)
            {
                return;
            }

            string currentText = _textBox.Text ?? string.Empty;
            int selStart = Math.Clamp(Math.Min(_textBox.SelectionStart, _textBox.SelectionEnd), 0, currentText.Length);
            int selEnd = Math.Clamp(Math.Max(_textBox.SelectionStart, _textBox.SelectionEnd), selStart, currentText.Length);
            int selLength = selEnd - selStart;

            string incoming = e.Text;
            string proposed = string.Concat(
                currentText.AsSpan(0, selStart),
                incoming.AsSpan(),
                currentText.AsSpan(selEnd));
            int proposedCaret = selStart + incoming.Length;

            TextInputEditContext context = new(
                currentText,
                proposed,
                selStart,
                selLength,
                proposedCaret,
                isPaste: false);
            TextInputFilterResult result = TextInputFilterEngine.FilterEdit(context, _options);

            if (!result.WasModified)
            {
                return;
            }

            e.Handled = true;
            string finalText = ApplyMaxLength(result.Text);
            int finalCaret = Math.Min(result.CaretIndex, finalText.Length);

            if (!string.Equals(finalText, currentText, StringComparison.Ordinal))
            {
                ApplyText(finalText, finalCaret);
            }

            RaiseInputRejected(proposed, finalText);
        }

        private void OnPastingFromClipboard(object? sender, RoutedEventArgs e)
        {
            if (!_isUpdating && !_textBox.IsReadOnly)
            {
                _pendingPaste = true;
            }
        }

        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            if (_isUpdating || e.Handled || _textBox.IsReadOnly)
            {
                return;
            }

            if (e.Key == Key.Enter &&
                !_textBox.AcceptsReturn &&
                (_options.CoerceTrigger == TextInputCoerceTrigger.LostFocusAndEnter ||
                 _options.CoerceTrigger == TextInputCoerceTrigger.Immediate))
            {
                CoerceNow(force: false);
            }
        }

        private void OnLostFocus(object? sender, FocusChangedEventArgs e)
        {
            if (_isUpdating || _textBox.IsReadOnly)
            {
                return;
            }

            if (_options.CoerceTrigger is TextInputCoerceTrigger.LostFocus
                or TextInputCoerceTrigger.LostFocusAndEnter
                or TextInputCoerceTrigger.Immediate)
            {
                CoerceNow(force: false);
            }
        }

        private void OnTextBoxPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (_isUpdating || e.Property != TextBox.TextProperty)
            {
                return;
            }

            bool isPaste = _pendingPaste;
            _pendingPaste = false;

            string current = e.NewValue as string ?? string.Empty;
            string previous = e.OldValue as string ?? _lastAcceptedText;
            int caret = Math.Clamp(_textBox.CaretIndex, 0, current.Length);

            TextInputEditContext context = new(
                previous,
                current,
                Math.Min(previous.Length, caret),
                0,
                caret,
                isPaste);
            TextInputFilterResult result = TextInputFilterEngine.FilterEdit(context, _options);

            if (!result.WasModified)
            {
                _lastAcceptedText = current;
                return;
            }

            string finalText = ApplyMaxLength(result.Text);
            int finalCaret = Math.Min(result.CaretIndex, finalText.Length);
            ApplyText(finalText, finalCaret);
            RaiseInputRejected(current, finalText);
        }

        private void ApplyText(string text, int caretIndex)
        {
            _isUpdating = true;
            try
            {
                _lastAcceptedText = text;
                _textBox.SetCurrentValue(TextBox.TextProperty, text);
                int clamped = Math.Clamp(caretIndex, 0, text.Length);
                _textBox.SelectionStart = clamped;
                _textBox.SelectionEnd = clamped;
                _textBox.CaretIndex = clamped;
            }
            finally
            {
                _isUpdating = false;
            }
        }

        private string ApplyMaxLength(string text)
        {
            int maxLength = _textBox.MaxLength;
            return maxLength > 0 && text.Length > maxLength
                ? text[..maxLength]
                : text;
        }

        private void RaiseInputRejected(string proposedText, string acceptedText) =>
            _textBox.RaiseEvent(new TextInputRejectedEventArgs(InputRejectedEvent, _textBox, proposedText, acceptedText));

        private static TextInputFilterOptions CloneWithCommitTrigger(TextInputFilterOptions source) =>
            new()
            {
                Mode = source.Mode,
                DecimalPlaces = source.DecimalPlaces,
                Minimum = source.Minimum,
                Maximum = source.Maximum,
                AllowNegative = source.AllowNegative,
                AllowWhitespace = source.AllowWhitespace,
                PadDecimalPlaces = source.PadDecimalPlaces,
                NormalizeFullWidth = source.NormalizeFullWidth,
                TrimOnCommit = source.TrimOnCommit,
                CharacterCasing = source.CharacterCasing,
                CoerceTrigger = TextInputCoerceTrigger.LostFocusAndEnter,
                AllowedCharacters = source.AllowedCharacters,
                DisallowedCharacters = source.DisallowedCharacters,
                Pattern = source.Pattern,
                Culture = source.Culture,
                CustomFilter = source.CustomFilter,
            };
    }
}
