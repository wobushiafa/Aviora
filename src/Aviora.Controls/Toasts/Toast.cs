using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Aviora.Presentation.Toasts;

namespace Aviora.Controls;

/// <summary>Displays one styleable toast notification.</summary>
[TemplatePart(SeverityIndicatorPartName, typeof(Border))]
[TemplatePart(SeverityIconPartName, typeof(Avalonia.Controls.Shapes.Path))]
[TemplatePart(CustomIconPartName, typeof(ContentPresenter))]
[TemplatePart(TitlePartName, typeof(TextBlock))]
[TemplatePart(ActionPartName, typeof(Button))]
[TemplatePart(ClosePartName, typeof(Button))]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
[PseudoClasses(":information", ":success", ":warning", ":error", ":dismissible", ":actionable", ":untitled", ":custom-icon", ":no-icon", ":stacked", ":stack-front", ":stack-hidden")]
public class Toast : ContentControl
{
    internal const string SeverityIndicatorPartName = "PART_SeverityIndicator";
    internal const string SeverityIconPartName = "PART_SeverityIcon";
    internal const string CustomIconPartName = "PART_CustomIcon";
    internal const string TitlePartName = "PART_Title";
    internal const string ActionPartName = "PART_Action";
    internal const string ClosePartName = "PART_Close";
    internal const string ContentPresenterPartName = "PART_ContentPresenter";
    /// <summary>Defines the <see cref="Title"/> property.</summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<Toast, string?>(nameof(Title));

    /// <summary>Defines the <see cref="Severity"/> property.</summary>
    public static readonly StyledProperty<ToastSeverity> SeverityProperty =
        AvaloniaProperty.Register<Toast, ToastSeverity>(nameof(Severity));

    /// <summary>Defines the <see cref="Icon"/> property.</summary>
    public static readonly StyledProperty<object?> IconProperty =
        AvaloniaProperty.Register<Toast, object?>(nameof(Icon));

    /// <summary>Defines the <see cref="IconTemplate"/> property.</summary>
    public static readonly StyledProperty<IDataTemplate?> IconTemplateProperty =
        AvaloniaProperty.Register<Toast, IDataTemplate?>(nameof(IconTemplate));

    /// <summary>Defines the <see cref="IsIconVisible"/> property.</summary>
    public static readonly StyledProperty<bool> IsIconVisibleProperty =
        AvaloniaProperty.Register<Toast, bool>(nameof(IsIconVisible), true);

    /// <summary>Defines the <see cref="Placement"/> property.</summary>
    public static readonly StyledProperty<ToastPlacement> PlacementProperty =
        AvaloniaProperty.Register<Toast, ToastPlacement>(nameof(Placement), ToastPlacement.TopRight);

    /// <summary>Defines the <see cref="IsDismissible"/> property.</summary>
    public static readonly StyledProperty<bool> IsDismissibleProperty =
        AvaloniaProperty.Register<Toast, bool>(nameof(IsDismissible), true);

    /// <summary>Defines the <see cref="IsClickDismissEnabled"/> property.</summary>
    public static readonly StyledProperty<bool> IsClickDismissEnabledProperty =
        AvaloniaProperty.Register<Toast, bool>(nameof(IsClickDismissEnabled), true);

    /// <summary>Defines the <see cref="ActionText"/> property.</summary>
    public static readonly StyledProperty<string?> ActionTextProperty =
        AvaloniaProperty.Register<Toast, string?>(nameof(ActionText));

    /// <summary>Defines the <see cref="ActionCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> ActionCommandProperty =
        AvaloniaProperty.Register<Toast, ICommand?>(nameof(ActionCommand));

    /// <summary>Defines the <see cref="ActionCommandParameter"/> property.</summary>
    public static readonly StyledProperty<object?> ActionCommandParameterProperty =
        AvaloniaProperty.Register<Toast, object?>(nameof(ActionCommandParameter));

    /// <summary>Defines the <see cref="BoxShadow"/> property.</summary>
    public static readonly StyledProperty<BoxShadows> BoxShadowProperty =
        AvaloniaProperty.Register<Toast, BoxShadows>(nameof(BoxShadow));

    /// <summary>Defines the <see cref="DismissAutomationName"/> property.</summary>
    public static readonly StyledProperty<string> DismissAutomationNameProperty =
        AvaloniaProperty.Register<Toast, string>(nameof(DismissAutomationName), "Dismiss notification");

    /// <summary>Defines the read-only <see cref="DismissCommand"/> property.</summary>
    public static readonly DirectProperty<Toast, ICommand> DismissCommandProperty =
        AvaloniaProperty.RegisterDirect<Toast, ICommand>(nameof(DismissCommand), o => o.DismissCommand);

    private readonly DismissToastCommand _dismissCommand;
    private Button? _closeButton;

    static Toast()
    {
        ClipToBoundsProperty.OverrideDefaultValue<Toast>(false);
        SeverityProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.UpdatePseudoClasses());
        IconProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.UpdatePseudoClasses());
        IsIconVisibleProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.UpdatePseudoClasses());
        IsDismissibleProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.UpdatePseudoClasses());
        IsClickDismissEnabledProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.UpdatePseudoClasses());
        ActionTextProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.UpdatePseudoClasses());
        ActionCommandProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.UpdatePseudoClasses());
        TitleProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.UpdatePseudoClasses());
        DismissAutomationNameProperty.Changed.AddClassHandler<Toast>((toast, _) => toast.ApplyDismissAutomationName());
    }

    /// <summary>Initializes a toast notification.</summary>
    public Toast()
    {
        _dismissCommand = new DismissToastCommand(this);
        DismissCommand = _dismissCommand;
        UpdatePseudoClasses();
    }

    /// <summary>Gets or sets the optional short heading.</summary>
    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    /// <summary>Gets or sets the semantic severity.</summary>
    public ToastSeverity Severity { get => GetValue(SeverityProperty); set => SetValue(SeverityProperty, value); }

    /// <summary>Gets or sets an optional custom icon replacing the default severity vector icon.</summary>
    public object? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    /// <summary>Gets or sets an optional data template used to render <see cref="Icon"/>.</summary>
    public IDataTemplate? IconTemplate { get => GetValue(IconTemplateProperty); set => SetValue(IconTemplateProperty, value); }

    /// <summary>Gets or sets whether the leading severity or custom icon badge is displayed.</summary>
    public bool IsIconVisible { get => GetValue(IsIconVisibleProperty); set => SetValue(IsIconVisibleProperty, value); }

    /// <summary>Gets or sets where this toast is displayed by its host.</summary>
    public ToastPlacement Placement { get => GetValue(PlacementProperty); set => SetValue(PlacementProperty, value); }

    /// <summary>Gets or sets whether the user can dismiss this toast.</summary>
    public bool IsDismissible { get => GetValue(IsDismissibleProperty); set => SetValue(IsDismissibleProperty, value); }

    /// <summary>Gets or sets whether clicking non-interactive toast content requests dismissal.</summary>
    public bool IsClickDismissEnabled
    {
        get => GetValue(IsClickDismissEnabledProperty);
        set => SetValue(IsClickDismissEnabledProperty, value);
    }

    /// <summary>Gets or sets the optional default action label.</summary>
    public string? ActionText { get => GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }

    /// <summary>Gets or sets the command invoked by the default action button.</summary>
    public ICommand? ActionCommand { get => GetValue(ActionCommandProperty); set => SetValue(ActionCommandProperty, value); }

    /// <summary>Gets or sets the parameter passed to <see cref="ActionCommand"/>.</summary>
    public object? ActionCommandParameter
    {
        get => GetValue(ActionCommandParameterProperty);
        set => SetValue(ActionCommandParameterProperty, value);
    }

    /// <summary>Gets or sets the shadow applied to the toast surface.</summary>
    public BoxShadows BoxShadow
    {
        get => GetValue(BoxShadowProperty);
        set => SetValue(BoxShadowProperty, value);
    }

    /// <summary>Gets or sets the automation name and tooltip text assigned to the dismiss button.</summary>
    public string DismissAutomationName
    {
        get => GetValue(DismissAutomationNameProperty);
        set => SetValue(DismissAutomationNameProperty, value);
    }

    /// <summary>Gets the command that requests user dismissal.</summary>
    public ICommand DismissCommand { get; }

    /// <summary>Occurs when the user invokes <see cref="DismissCommand"/>.</summary>
    public event EventHandler? DismissRequested;

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(Toast);

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _closeButton = e.NameScope.Find<Button>(ClosePartName);
        ApplyDismissAutomationName();
    }

    /// <inheritdoc />
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!e.Handled &&
            IsDismissible &&
            IsClickDismissEnabled &&
            e.InitialPressMouseButton == MouseButton.Left &&
            !IsInteractiveSource(e.Source))
        {
            e.Handled = true;
            DismissRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Determines whether the pointer event source resides inside an interactive child element
    /// that should suppress click-to-dismiss.
    /// </summary>
    protected virtual bool IsInteractiveSource(object? source)
    {
        for (Visual? visual = source as Visual; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is Button)
            {
                return true;
            }
        }

        return false;
    }

    private void ApplyDismissAutomationName()
    {
        if (_closeButton is not null)
        {
            AutomationProperties.SetName(_closeButton, DismissAutomationName);
            ToolTip.SetTip(_closeButton, DismissAutomationName);
        }
    }

    internal void SetStackVisualState(bool isStacked, bool isFront, bool isHidden)
    {
        PseudoClasses.Set(":stacked", isStacked);
        PseudoClasses.Set(":stack-front", isFront);
        PseudoClasses.Set(":stack-hidden", isHidden);
    }

    private void UpdatePseudoClasses()
    {
        PseudoClasses.Set(":information", Severity == ToastSeverity.Information);
        PseudoClasses.Set(":success", Severity == ToastSeverity.Success);
        PseudoClasses.Set(":warning", Severity == ToastSeverity.Warning);
        PseudoClasses.Set(":error", Severity == ToastSeverity.Error);
        PseudoClasses.Set(":dismissible", IsDismissible);
        PseudoClasses.Set(":actionable", !string.IsNullOrWhiteSpace(ActionText) && ActionCommand is not null);
        PseudoClasses.Set(":untitled", string.IsNullOrWhiteSpace(Title));
        PseudoClasses.Set(":custom-icon", Icon is not null);
        PseudoClasses.Set(":no-icon", !IsIconVisible);
        _dismissCommand?.RaiseCanExecuteChanged();
    }

    private sealed class DismissToastCommand(Toast owner) : ICommand
    {
        public event EventHandler? CanExecuteChanged;

        public bool CanExecute(object? parameter) => owner.IsDismissible;

        public void Execute(object? parameter)
        {
            if (CanExecute(parameter))
            {
                owner.DismissRequested?.Invoke(owner, EventArgs.Empty);
            }
        }

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
