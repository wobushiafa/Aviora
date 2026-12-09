using Avalonia;
using Avalonia.Media;

namespace Aviora.Controls;

/// <summary>
/// Represents a colored range band rendered along a gauge or thermometer scale.
/// </summary>
public class GaugeZone : StyledElement
{
    /// <summary>Defines the <see cref="From"/> property.</summary>
    public static readonly StyledProperty<double> FromProperty =
        AvaloniaProperty.Register<GaugeZone, double>(
            nameof(From),
            0.0,
            validate: double.IsFinite);

    /// <summary>Defines the <see cref="To"/> property.</summary>
    public static readonly StyledProperty<double> ToProperty =
        AvaloniaProperty.Register<GaugeZone, double>(
            nameof(To),
            100.0,
            validate: double.IsFinite);

    /// <summary>Defines the <see cref="Brush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> BrushProperty =
        AvaloniaProperty.Register<GaugeZone, IBrush?>(nameof(Brush));

    /// <summary>Defines the <see cref="Thickness"/> property.</summary>
    public static readonly StyledProperty<double> ThicknessProperty =
        AvaloniaProperty.Register<GaugeZone, double>(
            nameof(Thickness),
            double.NaN,
            validate: value => double.IsNaN(value) || (double.IsFinite(value) && value > 0));

    /// <summary>Defines the <see cref="Opacity"/> property.</summary>
    public static readonly StyledProperty<double> OpacityProperty =
        AvaloniaProperty.Register<GaugeZone, double>(
            nameof(Opacity),
            1.0,
            validate: value => double.IsFinite(value) && value >= 0.0 && value <= 1.0);

    /// <summary>Occurs when any visual property of this zone changes.</summary>
    internal event EventHandler? Changed;

    /// <summary>Gets or sets the starting scale value of the zone.</summary>
    public double From
    {
        get => GetValue(FromProperty);
        set => SetValue(FromProperty, value);
    }

    /// <summary>Gets or sets the ending scale value of the zone.</summary>
    public double To
    {
        get => GetValue(ToProperty);
        set => SetValue(ToProperty, value);
    }

    /// <summary>Gets or sets the brush used to paint the zone band.</summary>
    public IBrush? Brush
    {
        get => GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    /// <summary>Gets or sets the band stroke thickness, or <see cref="double.NaN"/> for the control default.</summary>
    public double Thickness
    {
        get => GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    /// <summary>Gets or sets the opacity applied when painting the zone band.</summary>
    public double Opacity
    {
        get => GetValue(OpacityProperty);
        set => SetValue(OpacityProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FromProperty ||
            change.Property == ToProperty ||
            change.Property == BrushProperty ||
            change.Property == ThicknessProperty ||
            change.Property == OpacityProperty)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
