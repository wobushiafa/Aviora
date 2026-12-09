using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Aviora.Controls;

internal sealed class ChartInteractionOverlay : Control
{
    private readonly CartesianChart _owner;

    public ChartInteractionOverlay(CartesianChart owner)
    {
        _owner = owner;
        IsHitTestVisible = false;
    }

    internal int RenderCount { get; private set; }

    public override void Render(DrawingContext context)
    {
        RenderCount++;
        _owner.RenderInteractionOverlay(context);
    }
}
