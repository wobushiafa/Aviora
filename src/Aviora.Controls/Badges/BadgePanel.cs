using Avalonia;
using Avalonia.Controls;

namespace Aviora.Controls;

/// <summary>
/// Layout panel used inside <see cref="Badge"/> templates to anchor the badge indicator
/// relative to wrapped content without altering the wrapped content's layout footprint,
/// or to flow inline when used standalone.
/// </summary>
public class BadgePanel : Panel
{
    /// <summary>Defines the <see cref="Placement"/> property.</summary>
    public static readonly StyledProperty<BadgePlacement> PlacementProperty =
        AvaloniaProperty.Register<BadgePanel, BadgePlacement>(nameof(Placement), BadgePlacement.TopRight);

    /// <summary>Defines the <see cref="Offset"/> property.</summary>
    public static readonly StyledProperty<Point> OffsetProperty =
        AvaloniaProperty.Register<BadgePanel, Point>(nameof(Offset));

    /// <summary>Defines the <see cref="IsStandalone"/> property.</summary>
    public static readonly StyledProperty<bool> IsStandaloneProperty =
        AvaloniaProperty.Register<BadgePanel, bool>(nameof(IsStandalone));

    static BadgePanel()
    {
        AffectsMeasure<BadgePanel>(IsStandaloneProperty);
        AffectsArrange<BadgePanel>(PlacementProperty, OffsetProperty, IsStandaloneProperty);
    }

    /// <summary>
    /// Initializes a new <see cref="BadgePanel"/>.
    /// </summary>
    public BadgePanel()
    {
        ClipToBounds = false;
    }

    /// <summary>
    /// Gets or sets the corner anchor used when wrapping target content.
    /// </summary>
    public BadgePlacement Placement
    {
        get => GetValue(PlacementProperty);
        set => SetValue(PlacementProperty, value);
    }

    /// <summary>
    /// Gets or sets the pixel offset applied to the badge indicator position.
    /// </summary>
    public Point Offset
    {
        get => GetValue(OffsetProperty);
        set => SetValue(OffsetProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the badge renders inline without wrapped target content.
    /// </summary>
    public bool IsStandalone
    {
        get => GetValue(IsStandaloneProperty);
        set => SetValue(IsStandaloneProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count == 0)
        {
            return default;
        }

        Control contentChild = Children[0];
        Control? badgeChild = Children.Count > 1 ? Children[1] : null;

        if (IsStandalone)
        {
            contentChild.Measure(default);
            if (badgeChild is { IsVisible: true })
            {
                badgeChild.Measure(availableSize);
                return badgeChild.DesiredSize;
            }

            badgeChild?.Measure(default);
            return default;
        }

        contentChild.Measure(availableSize);
        Size contentSize = contentChild.DesiredSize;

        if (badgeChild is { IsVisible: true })
        {
            badgeChild.Measure(Size.Infinity);
        }
        else
        {
            badgeChild?.Measure(default);
        }

        return contentSize;
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count == 0)
        {
            return finalSize;
        }

        Control contentChild = Children[0];
        Control? badgeChild = Children.Count > 1 ? Children[1] : null;
        Point offset = Offset;

        if (IsStandalone)
        {
            contentChild.Arrange(default);
            if (badgeChild is { IsVisible: true })
            {
                Size badgeSize = badgeChild.DesiredSize;
                double x = ((finalSize.Width - badgeSize.Width) * 0.5) + offset.X;
                double y = ((finalSize.Height - badgeSize.Height) * 0.5) + offset.Y;
                badgeChild.Arrange(new Rect(x, y, badgeSize.Width, badgeSize.Height));
            }
            else
            {
                badgeChild?.Arrange(default);
            }

            return finalSize;
        }

        contentChild.Arrange(new Rect(finalSize));

        if (badgeChild is { IsVisible: true })
        {
            Size badgeSize = badgeChild.DesiredSize;
            (double anchorX, double anchorY) = Placement switch
            {
                BadgePlacement.TopLeft => (0.0, 0.0),
                BadgePlacement.BottomRight => (finalSize.Width, finalSize.Height),
                BadgePlacement.BottomLeft => (0.0, finalSize.Height),
                _ => (finalSize.Width, 0.0),
            };

            double x = anchorX - (badgeSize.Width * 0.5) + offset.X;
            double y = anchorY - (badgeSize.Height * 0.5) + offset.Y;
            badgeChild.Arrange(new Rect(x, y, badgeSize.Width, badgeSize.Height));
        }
        else
        {
            badgeChild?.Arrange(default);
        }

        return finalSize;
    }
}
