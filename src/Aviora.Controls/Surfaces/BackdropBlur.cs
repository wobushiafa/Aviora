using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace Aviora.Controls;

/// <summary>
/// Blurs the already rendered content beneath a tinted, rounded surface and optionally hosts foreground content.
/// </summary>
[TemplatePart(SurfacePartName, typeof(Border))]
[TemplatePart(ContentPresenterPartName, typeof(ContentPresenter))]
public class BackdropBlur : ContentControl
{
    /// <summary>The name of the surface border template part.</summary>
    public const string SurfacePartName = "PART_Surface";

    /// <summary>The name of the content presenter template part.</summary>
    public const string ContentPresenterPartName = "PART_ContentPresenter";

    /// <summary>Defines the <see cref="BlurRadius"/> property.</summary>
    public static readonly StyledProperty<double> BlurRadiusProperty =
        AvaloniaProperty.Register<BackdropBlur, double>(nameof(BlurRadius), 12,
            validate: value => double.IsFinite(value) && value >= 0);

    /// <summary>Defines the <see cref="RenderScale"/> property.</summary>
    public static readonly StyledProperty<double> RenderScaleProperty =
        AvaloniaProperty.Register<BackdropBlur, double>(nameof(RenderScale), 1,
            validate: value => double.IsFinite(value) && value >= 0.25 && value <= 1);

    /// <summary>Defines the <see cref="BoxShadow"/> property.</summary>
    public static readonly StyledProperty<BoxShadows> BoxShadowProperty =
        AvaloniaProperty.Register<BackdropBlur, BoxShadows>(nameof(BoxShadow));

    /// <summary>Defines the <see cref="FallbackBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> FallbackBrushProperty =
        AvaloniaProperty.Register<BackdropBlur, IBrush?>(nameof(FallbackBrush));

    // Fallback Border used only when rendered bare without a ControlTemplate (e.g. direct RenderTargetBitmap tests).
    private Border? _fallbackSurface;
    private bool _hasTemplate;
    private readonly BackdropResourcesOwner _backdropResources = new();

    static BackdropBlur()
    {
        ClipToBoundsProperty.OverrideDefaultValue<BackdropBlur>(false);
        AffectsRender<BackdropBlur>(
            BlurRadiusProperty,
            RenderScaleProperty,
            BackgroundSizingProperty,
            BorderThicknessProperty,
            CornerRadiusProperty,
            FallbackBrushProperty);
        IsVisibleProperty.Changed.AddClassHandler<BackdropBlur>((control, e) =>
        {
            if (!e.GetNewValue<bool>())
            {
                control._backdropResources.ReleaseTransientSurfaces();
            }
        });
        BackgroundProperty.Changed.AddClassHandler<BackdropBlur>((control, _) => control.SyncFallbackSurface());
        BackgroundSizingProperty.Changed.AddClassHandler<BackdropBlur>((control, _) => control.SyncFallbackSurface());
        BorderBrushProperty.Changed.AddClassHandler<BackdropBlur>((control, _) => control.SyncFallbackSurface());
        BorderThicknessProperty.Changed.AddClassHandler<BackdropBlur>((control, _) => control.SyncFallbackSurface());
        CornerRadiusProperty.Changed.AddClassHandler<BackdropBlur>((control, _) => control.SyncFallbackSurface());
        BoxShadowProperty.Changed.AddClassHandler<BackdropBlur>((control, _) => control.SyncFallbackSurface());
        PaddingProperty.Changed.AddClassHandler<BackdropBlur>((control, _) => control.SyncFallbackSurface());
    }

    /// <summary>
    /// Gets or sets the Gaussian blur sigma in device-independent pixels. Zero disables blur.
    /// </summary>
    public double BlurRadius
    {
        get => GetValue(BlurRadiusProperty);
        set => SetValue(BlurRadiusProperty, value);
    }

    /// <summary>
    /// Gets or sets the background sampling resolution, from 0.25 to 1 (the default).
    /// Lower values reduce background detail and can improve large or high-DPI blur
    /// performance. The blur radius in DIPs and the resolution of the corners,
    /// border, and foreground stay unchanged.
    /// </summary>
    public double RenderScale
    {
        get => GetValue(RenderScaleProperty);
        set => SetValue(RenderScaleProperty, value);
    }

    /// <summary>
    /// Gets or sets the box shadows rendered around the surface.
    /// </summary>
    public BoxShadows BoxShadow
    {
        get => GetValue(BoxShadowProperty);
        set => SetValue(BoxShadowProperty, value);
    }

    /// <summary>
    /// Gets or sets an optional brush painted beneath the surface when the platform renderer
    /// does not support Skia backdrop sampling.
    /// </summary>
    public IBrush? FallbackBrush
    {
        get => GetValue(FallbackBrushProperty);
        set => SetValue(FallbackBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        DetachFallbackSurface();
        _hasTemplate = true;
        base.OnApplyTemplate(e);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (!_hasTemplate && Template is null)
        {
            EnsureFallbackSurface();
            _fallbackSurface!.Measure(availableSize);
            return base.MeasureOverride(availableSize);
        }

        return base.MeasureOverride(availableSize);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (!_hasTemplate && Template is null && _fallbackSurface is not null)
        {
            _fallbackSurface.Arrange(new Rect(finalSize));
            return finalSize;
        }

        return base.ArrangeOverride(finalSize);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _backdropResources.ReleaseTransientSurfaces();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        if (BlurRadius > 0)
        {
            (Rect clipBounds, CornerRadius clipCorners) = ResolveBackdropClip(bounds);
            if (clipBounds.Width > 0 && clipBounds.Height > 0)
            {
                context.Custom(new BackdropOperation(
                    clipBounds,
                    clipCorners,
                    BlurRadius,
                    RenderScale,
                    FallbackBrush,
                    _backdropResources));
            }
        }
    }

    /// <summary>
    /// Computes the clip rectangle and corner radii used for backdrop sampling, honoring
    /// <see cref="TemplatedControl.BackgroundSizing"/> and <see cref="TemplatedControl.BorderThickness"/>.
    /// </summary>
    protected virtual (Rect ClipRect, CornerRadius ClipCorners) ResolveBackdropClip(Rect bounds)
    {
        Thickness thickness = BorderThickness;
        CornerRadius corners = CornerRadius;

        if (thickness == default)
        {
            return (bounds, corners);
        }

        double insetScale = BackgroundSizing switch
        {
            BackgroundSizing.OuterBorderEdge => 0.0,
            BackgroundSizing.CenterBorder => 0.5,
            _ => 1.0,
        };

        if (insetScale == 0.0)
        {
            return (bounds, corners);
        }

        var inset = new Thickness(
            thickness.Left * insetScale,
            thickness.Top * insetScale,
            thickness.Right * insetScale,
            thickness.Bottom * insetScale);
        Rect clipped = bounds.Deflate(inset);
        var clippedCorners = new CornerRadius(
            Math.Max(0, corners.TopLeft - Math.Max(inset.Left, inset.Top)),
            Math.Max(0, corners.TopRight - Math.Max(inset.Right, inset.Top)),
            Math.Max(0, corners.BottomRight - Math.Max(inset.Right, inset.Bottom)),
            Math.Max(0, corners.BottomLeft - Math.Max(inset.Left, inset.Bottom)));
        return (clipped, clippedCorners);
    }

    private void EnsureFallbackSurface()
    {
        if (_fallbackSurface is not null)
        {
            SyncFallbackSurface();
            return;
        }

        _fallbackSurface = new Border { IsHitTestVisible = false };
        LogicalChildren.Add(_fallbackSurface);
        VisualChildren.Add(_fallbackSurface);
        SyncFallbackSurface();
    }

    private void DetachFallbackSurface()
    {
        if (_fallbackSurface is null)
        {
            return;
        }

        VisualChildren.Remove(_fallbackSurface);
        LogicalChildren.Remove(_fallbackSurface);
        _fallbackSurface = null;
    }

    private void SyncFallbackSurface()
    {
        if (_fallbackSurface is null)
        {
            return;
        }

        _fallbackSurface.Background = Background;
        _fallbackSurface.BackgroundSizing = BackgroundSizing;
        _fallbackSurface.BorderBrush = BorderBrush;
        _fallbackSurface.BorderThickness = BorderThickness;
        _fallbackSurface.CornerRadius = CornerRadius;
        _fallbackSurface.BoxShadow = BoxShadow;
        _fallbackSurface.Padding = Padding;
    }

    // Operations keep immutable drawing parameters. Only their render resources are
    // shared across replacements; the owner is weak so removing a scene frees them.
    private sealed class BackdropResourcesOwner
    {
        private WeakReference<BackdropResources>? _last;

        public BackdropResources Acquire()
        {
            lock (this)
            {
                if (_last is not null && _last.TryGetTarget(out var resources) && resources.TryRetain())
                    return resources;
                resources = new BackdropResources();
                _last = new WeakReference<BackdropResources>(resources);
                return resources;
            }
        }

        public void ReleaseTransientSurfaces()
        {
            BackdropResources? resources;
            lock (this)
            {
                if (_last is null || !_last.TryGetTarget(out resources))
                {
                    return;
                }
            }

            resources.ReleaseTransientSurfaces();
        }
    }

    private sealed class BackdropOperation : ICustomDrawOperation
    {
        private readonly Rect _bounds;
        private readonly CornerRadius _corners;
        private readonly double _radius;
        private readonly double _renderScale;
        private readonly IBrush? _fallbackBrush;
        private BackdropResources? _resources;

        public BackdropOperation(
            Rect bounds,
            CornerRadius corners,
            double radius,
            double renderScale,
            IBrush? fallbackBrush,
            BackdropResourcesOwner owner)
        {
            _bounds = bounds;
            _corners = corners;
            _radius = radius;
            _renderScale = renderScale;
            _fallbackBrush = fallbackBrush;
            _resources = owner.Acquire();
        }

        public Rect Bounds => _bounds;
        public bool HitTest(Point point) => _bounds.Contains(point);
        public bool Equals(ICustomDrawOperation? other) => other is BackdropOperation operation
            && ReferenceEquals(operation._resources, _resources)
            && ReferenceEquals(operation._fallbackBrush, _fallbackBrush)
            && operation._bounds == _bounds && operation._corners == _corners
            && operation._radius == _radius && operation._renderScale == _renderScale;
        public void Dispose() => Interlocked.Exchange(ref _resources, null)?.Release();
        public void Render(ImmediateDrawingContext context)
        {
            if (Volatile.Read(ref _resources)?.Render(context, _bounds, _corners, _radius, _renderScale) == true)
            {
                return;
            }

            if (_fallbackBrush is not null)
            {
                IImmutableBrush? immutable = _fallbackBrush as IImmutableBrush
                    ?? (_fallbackBrush as Brush)?.ToImmutable()
                    ?? (_fallbackBrush is ISolidColorBrush solid
                        ? new Avalonia.Media.Immutable.ImmutableSolidColorBrush(solid.Color, solid.Opacity)
                        : null);
                if (immutable is not null)
                {
                    using (context.PushClip(new RoundedRect(_bounds, _corners)))
                    {
                        context.DrawRectangle(immutable, null, _bounds);
                    }
                }
            }
        }
    }

    private sealed class BackdropResources
    {
        private int _references = 1;
        private SKPaint? _paint;
        private SKPaint? _copyPaint;
        private SKPaint? _compositePaint;
        private SKRoundRect? _clip;
        private Rect _clipBounds;
        private CornerRadius _clipCorners;
        private SKImageFilter? _blur;
        private SKImageFilter? _previousBlur;
        private float _sigmaX;
        private float _sigmaY;
        private float _previousSigmaX;
        private float _previousSigmaY;
        private SKSurface? _blurSurface;
        private WeakReference<GRContext>? _workContext;
        private SKImageInfo _workInfo;
        private IntPtr _workColorSpaceHandle;
        private SKSurface? _cleanBackdrop;
        private WeakReference<SKSurface>? _cleanSourceSurface;
        private WeakReference<GRContext>? _cleanContext;
        private SKImageInfo _cleanInfo;
        private IntPtr _cleanColorSpaceHandle;
        private SKRectI _cleanRect;
        private SKRect _cleanDeviceRect;
        private static readonly SKSamplingOptions LinearSampling = new(SKFilterMode.Linear);
        private static readonly SKSamplingOptions NearestSampling = new(SKFilterMode.Nearest);

        public bool TryRetain()
        {
            int count = Volatile.Read(ref _references);
            while (count > 0)
            {
                int observed = Interlocked.CompareExchange(ref _references, count + 1, count);
                if (observed == count) return true;
                count = observed;
            }
            return false;
        }

        public void Release()
        {
            if (Interlocked.Decrement(ref _references) != 0) return;
            lock (this)
            {
                _paint?.Dispose();
                _copyPaint?.Dispose();
                _compositePaint?.Dispose();
                _blur?.Dispose();
                _previousBlur?.Dispose();
                _clip?.Dispose();
                DisposeWorkSurfaces();
                DisposeCleanBackdrop();
                _paint = null;
                _copyPaint = null;
                _compositePaint = null;
                _blur = null;
                _previousBlur = null;
                _clip = null;
            }
        }

        public void ReleaseTransientSurfaces()
        {
            lock (this)
            {
                DisposeWorkSurfaces();
                DisposeCleanBackdrop();
            }
        }

        public bool Render(ImmediateDrawingContext context, Rect bounds, CornerRadius corners, double radius, double renderScale)
        {
            // Protect resource updates when the same control is also rendered to a
            // bitmap. UI code never mutates the native paints, filters, or surfaces.
            lock (this)
            {
                if (_references <= 0) return true;
                if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return false;
                using var lease = feature.Lease();
                if (lease.CurrentOpacity <= 0) return true;
                var canvas = lease.SkCanvas;
                var matrix = canvas.TotalMatrix;
                var rect = new SKRect((float)bounds.Left, (float)bounds.Top, (float)bounds.Right, (float)bounds.Bottom);
                var deviceRect = matrix.MapRect(rect);
                if (!float.IsFinite(deviceRect.Left) || !float.IsFinite(deviceRect.Top)
                    || !float.IsFinite(deviceRect.Right) || !float.IsFinite(deviceRect.Bottom)) return true;
                var sigmaX = (float)radius * MathF.Sqrt(matrix.ScaleX * matrix.ScaleX + matrix.SkewX * matrix.SkewX);
                var sigmaY = (float)radius * MathF.Sqrt(matrix.SkewY * matrix.SkewY + matrix.ScaleY * matrix.ScaleY);
                if (!float.IsFinite(sigmaX) || !float.IsFinite(sigmaY) || sigmaX <= 0 || sigmaY <= 0) return true;
                var visible = canvas.DeviceClipBounds;
                if (deviceRect.Right <= visible.Left || deviceRect.Left >= visible.Right
                    || deviceRect.Bottom <= visible.Top || deviceRect.Top >= visible.Bottom) return true;
                UpdateClip(bounds, corners, rect);

                var captureRect = new SKRect(Math.Max(deviceRect.Left, visible.Left - 1f), Math.Max(deviceRect.Top, visible.Top - 1f),
                    Math.Min(deviceRect.Right, visible.Right + 1f), Math.Min(deviceRect.Bottom, visible.Bottom + 1f));
                captureRect.Inflate(3 * sigmaX, 3 * sigmaY);

                SKImage? snapshot = lease.SkSurface?.Snapshot();
                try
                {
                    var gpu = lease.GrContext;
                    if (snapshot is null || (snapshot.IsTextureBacked && gpu is null))
                    {
                        snapshot?.Dispose();
                        snapshot = null;
                        if (renderScale == 1 && _blurSurface is not null) DisposeWorkSurfaces();
                        RenderNativeBackdrop(canvas, deviceRect, sigmaX, sigmaY, lease.CurrentOpacity);
                        return true;
                    }

                    if (!EnsureAndPatchCleanBackdrop(lease.SkSurface!, snapshot, gpu, deviceRect, sigmaX, sigmaY, visible, captureRect, out bool fullCleanVisible, out var renderCapture))
                    {
                        snapshot.Dispose();
                        snapshot = null;
                        if (renderScale == 1 && _blurSurface is not null) DisposeWorkSurfaces();
                        RenderNativeBackdrop(canvas, deviceRect, sigmaX, sigmaY, lease.CurrentOpacity);
                        return true;
                    }

                    if (renderScale == 1)
                    {
                        snapshot.Dispose();
                        snapshot = null;
                        if (_blurSurface is not null) DisposeWorkSurfaces();
                        if (fullCleanVisible)
                        {
                            RenderNativeBackdrop(canvas, deviceRect, sigmaX, sigmaY, lease.CurrentOpacity);
                            return true;
                        }

                        using var cleanImage = _cleanBackdrop!.Snapshot();
                        if (cleanImage is null)
                        {
                            RenderNativeBackdrop(canvas, deviceRect, sigmaX, sigmaY, lease.CurrentOpacity);
                            return true;
                        }
                        RenderCleanBackdrop(canvas, cleanImage, _cleanRect, sigmaX, sigmaY, lease.CurrentOpacity);
                        return true;
                    }

                    using var downsampledSource = fullCleanVisible ? null : _cleanBackdrop!.Snapshot();
                    var sourceImage = downsampledSource ?? snapshot;
                    var sourceOffset = fullCleanVisible ? default : new SKPoint(_cleanRect.Left, _cleanRect.Top);
                    using var image = CaptureBackdrop(sourceImage, sourceOffset, gpu, renderCapture, sigmaX, sigmaY, renderScale, out var sampleRect);
                    snapshot.Dispose();
                    snapshot = null;
                    if (image is null)
                    {
                        if (fullCleanVisible)
                            RenderNativeBackdrop(canvas, deviceRect, sigmaX, sigmaY, lease.CurrentOpacity);
                        else if (downsampledSource is not null)
                            RenderCleanBackdrop(canvas, downsampledSource, _cleanRect, sigmaX, sigmaY, lease.CurrentOpacity);
                        return true;
                    }
                    _compositePaint ??= new SKPaint();
                    _compositePaint.Color = SKColors.White.WithAlpha((byte)Math.Clamp(lease.CurrentOpacity * 255, 0, 255));
                    canvas.Save();
                    try
                    {
                        canvas.ClipRoundRect(_clip!, SKClipOperation.Intersect, antialias: true);
                        canvas.ResetMatrix();
                        var destination = new SKRect(renderCapture.Left, renderCapture.Top, renderCapture.Right, renderCapture.Bottom);
                        if (sampleRect.Width == image.Width && sampleRect.Height == image.Height)
                            canvas.DrawImage(image, destination, LinearSampling, _compositePaint);
                        else
                            canvas.DrawImage(image, sampleRect, destination, LinearSampling, _compositePaint);
                    }
                    finally { canvas.Restore(); }
                    return true;
                }
                finally
                {
                    snapshot?.Dispose();
                }
            }
        }

        private void UpdateClip(Rect bounds, CornerRadius corners, SKRect rect)
        {
            if (_clip is not null && _clipBounds == bounds && _clipCorners == corners) return;
            _clip ??= new SKRoundRect();
            ReadOnlySpan<SKPoint> radii = stackalloc SKPoint[4]
            {
                new((float)corners.TopLeft, (float)corners.TopLeft),
                new((float)corners.TopRight, (float)corners.TopRight),
                new((float)corners.BottomRight, (float)corners.BottomRight),
                new((float)corners.BottomLeft, (float)corners.BottomLeft),
            };
            _clip.SetRectRadii(rect, radii);
            _clipBounds = bounds;
            _clipCorners = corners;
        }

        private void RenderNativeBackdrop(SKCanvas canvas, SKRect deviceRect, float sigmaX, float sigmaY, double opacity)
        {
            UpdateFilter(sigmaX, sigmaY);
            _compositePaint ??= new SKPaint();
            _compositePaint.Color = SKColors.White.WithAlpha((byte)Math.Clamp(opacity * 255, 0, 255));
            int saveCount = canvas.Save();
            try
            {
                canvas.ClipRoundRect(_clip!, SKClipOperation.Intersect, antialias: true);
                canvas.ResetMatrix();
                canvas.SaveLayer(new SKCanvasSaveLayerRec
                {
                    Bounds = deviceRect, Backdrop = _blur, Paint = _compositePaint,
                });
            }
            finally { canvas.RestoreToCount(saveCount); }
        }

        private void RenderCleanBackdrop(SKCanvas canvas, SKImage cleanImage, SKRectI cleanRect, float sigmaX, float sigmaY, double opacity)
        {
            UpdateFilter(sigmaX, sigmaY);
            _paint ??= new SKPaint { BlendMode = SKBlendMode.Src, Color = SKColors.White };
            var previousBlend = _paint.BlendMode;
            var previousColor = _paint.Color;
            _paint.BlendMode = SKBlendMode.SrcOver;
            _paint.Color = SKColors.White.WithAlpha((byte)Math.Clamp(opacity * 255, 0, 255));
            _paint.ImageFilter = _blur;
            canvas.Save();
            try
            {
                canvas.ClipRoundRect(_clip!, SKClipOperation.Intersect, antialias: true);
                canvas.ResetMatrix();
                if (cleanImage.Width == cleanRect.Width && cleanImage.Height == cleanRect.Height)
                {
                    canvas.DrawImage(cleanImage, cleanRect.Left, cleanRect.Top, _paint);
                }
                else
                {
                    canvas.DrawImage(
                        cleanImage,
                        new SKRect(0, 0, cleanRect.Width, cleanRect.Height),
                        new SKRect(cleanRect.Left, cleanRect.Top, cleanRect.Right, cleanRect.Bottom),
                        NearestSampling,
                        _paint);
                }
            }
            finally
            {
                canvas.Restore();
                _paint.BlendMode = previousBlend;
                _paint.Color = previousColor;
            }
        }

        private void UpdateFilter(float sigmaX, float sigmaY)
        {
            if (_blur is not null && _sigmaX == sigmaX && _sigmaY == sigmaY) return;
            if (_previousBlur is not null && _previousSigmaX == sigmaX && _previousSigmaY == sigmaY)
            {
                (_blur, _previousBlur) = (_previousBlur, _blur);
                (_sigmaX, _previousSigmaX) = (_previousSigmaX, _sigmaX);
                (_sigmaY, _previousSigmaY) = (_previousSigmaY, _sigmaY);
            }
            else
            {
                _previousBlur?.Dispose();
                _previousBlur = _blur;
                _previousSigmaX = _sigmaX;
                _previousSigmaY = _sigmaY;
                _blur = SKImageFilter.CreateBlur(sigmaX, sigmaY, SKShaderTileMode.Clamp);
                _sigmaX = sigmaX;
                _sigmaY = sigmaY;
            }
            if (_paint is not null) _paint.ImageFilter = _blur;
        }

        private static SKRectI ClampToSnapshot(SKRect rect, int width, int height) => new(
            (int)Math.Clamp(MathF.Floor(rect.Left), 0, width),
            (int)Math.Clamp(MathF.Floor(rect.Top), 0, height),
            (int)Math.Clamp(MathF.Ceiling(rect.Right), 0, width),
            (int)Math.Clamp(MathF.Ceiling(rect.Bottom), 0, height));

        private static SKSurface? CreateSurface(SKImageInfo info, GRContext? gpu) =>
            gpu is null ? SKSurface.Create(info) : SKSurface.Create(gpu, true, info);

        private void CopySnapshotRegion(SKImage source, SKRectI sourceRect, SKSurface target, SKRectI targetOrigin)
        {
            var dst = new SKRect(sourceRect.Left - targetOrigin.Left, sourceRect.Top - targetOrigin.Top,
                sourceRect.Right - targetOrigin.Left, sourceRect.Bottom - targetOrigin.Top);
            target.Canvas.DrawImage(source,
                new SKRect(sourceRect.Left, sourceRect.Top, sourceRect.Right, sourceRect.Bottom),
                dst, NearestSampling, _copyPaint);
        }

        private static int AlignCapacity16(int size) => ((size + 15) / 16) * 16;

        private static float QuantizeSigma(float sigma) =>
            sigma >= 0.1f ? MathF.Max(0.05f, MathF.Round(sigma * 20f) / 20f) : sigma;

        private bool EnsureAndPatchCleanBackdrop(SKSurface sourceSurface, SKImage snapshot, GRContext? gpu,
            SKRect deviceRect, float sigmaX, float sigmaY, SKRectI visible, SKRect neededRectF,
            out bool fullCleanVisible, out SKRectI renderCapture)
        {
            fullCleanVisible = false;
            renderCapture = default;
            var needed = ClampToSnapshot(neededRectF, snapshot.Width, snapshot.Height);
            if (needed.Width <= 0 || needed.Height <= 0) return false;

            var maxRectF = deviceRect;
            maxRectF.Inflate(3 * sigmaX, 3 * sigmaY);
            var maxRect = ClampToSnapshot(maxRectF, snapshot.Width, snapshot.Height);

            var effectiveGpu = snapshot.IsTextureBacked ? gpu : null;
            using var colorSpace = snapshot.ColorSpace;
            var colorSpaceHandle = colorSpace?.Handle ?? IntPtr.Zero;
            bool sameSource = _cleanSourceSurface is not null && _cleanSourceSurface.TryGetTarget(out var previousSource)
                && ReferenceEquals(previousSource, sourceSurface);
            bool sameContext = effectiveGpu is null ? _cleanContext is null
                : _cleanContext is not null && _cleanContext.TryGetTarget(out var previousGpu) && ReferenceEquals(previousGpu, effectiveGpu);
            bool compatible = _cleanBackdrop is not null && sameSource && sameContext
                && _cleanInfo.ColorType == snapshot.ColorType && _cleanColorSpaceHandle == colorSpaceHandle;

            _copyPaint ??= new SKPaint { BlendMode = SKBlendMode.Src, Color = SKColors.White };
            var clampedDevice = ClampToSnapshot(deviceRect, snapshot.Width, snapshot.Height);
            fullCleanVisible = clampedDevice.Width > 0 && clampedDevice.Height > 0
                && visible.Left <= clampedDevice.Left && visible.Top <= clampedDevice.Top
                && visible.Right >= clampedDevice.Right && visible.Bottom >= clampedDevice.Bottom;

            if (!fullCleanVisible && compatible && _cleanDeviceRect == deviceRect)
            {
                if (!_cleanRect.Contains(needed))
                {
                    var expanded = SKRectI.Union(_cleanRect, needed);
                    expanded.Intersect(maxRect);
                    if (expanded.Width <= 0 || expanded.Height <= 0) return false;

                    int capWidth = AlignCapacity16(expanded.Width);
                    int capHeight = AlignCapacity16(expanded.Height);
                    var info = new SKImageInfo(capWidth, capHeight, snapshot.ColorType, SKAlphaType.Premul, colorSpace);
                    var grown = CreateSurface(info, effectiveGpu);
                    if (grown is null) return false;

                    CopySnapshotRegion(snapshot, expanded, grown, expanded);
                    using (var previousImage = _cleanBackdrop!.Snapshot())
                    {
                        if (previousImage is not null)
                        {
                            var oldSrc = new SKRect(0, 0, _cleanRect.Width, _cleanRect.Height);
                            var oldDst = new SKRect(
                                _cleanRect.Left - expanded.Left, _cleanRect.Top - expanded.Top,
                                _cleanRect.Right - expanded.Left, _cleanRect.Bottom - expanded.Top);
                            grown.Canvas.DrawImage(previousImage, oldSrc, oldDst, NearestSampling, _copyPaint);
                        }
                    }
                    _cleanBackdrop.Dispose();
                    _cleanBackdrop = grown;
                    _cleanInfo = new SKImageInfo(info.Width, info.Height, info.ColorType, info.AlphaType);
                    _cleanRect = expanded;
                }

                var patch = SKRectI.Intersect(visible, _cleanRect);
                if (patch.Width > 0 && patch.Height > 0)
                    CopySnapshotRegion(snapshot, patch, _cleanBackdrop!, _cleanRect);
            }
            else
            {
                var initial = fullCleanVisible ? maxRect : needed;
                bool fitsExisting = compatible
                    && _cleanInfo.Width >= initial.Width
                    && _cleanInfo.Height >= initial.Height
                    && _cleanInfo.Width <= Math.Max(64, initial.Width * 2)
                    && _cleanInfo.Height <= Math.Max(64, initial.Height * 2);
                if (!fitsExisting)
                {
                    bool growing = compatible && (initial.Width > _cleanInfo.Width || initial.Height > _cleanInfo.Height);
                    int capWidth = growing ? AlignCapacity16(initial.Width) : initial.Width;
                    int capHeight = growing ? AlignCapacity16(initial.Height) : initial.Height;
                    var info = new SKImageInfo(capWidth, capHeight, snapshot.ColorType, SKAlphaType.Premul, colorSpace);
                    DisposeCleanBackdrop();
                    _cleanBackdrop = CreateSurface(info, effectiveGpu);
                    if (_cleanBackdrop is null) return false;
                    _cleanInfo = new SKImageInfo(info.Width, info.Height, info.ColorType, info.AlphaType);
                    _cleanColorSpaceHandle = colorSpaceHandle;
                    _cleanContext = effectiveGpu is null ? null : new WeakReference<GRContext>(effectiveGpu);
                    _cleanSourceSurface = new WeakReference<SKSurface>(sourceSurface);
                }

                _cleanRect = initial;
                _cleanDeviceRect = deviceRect;
                CopySnapshotRegion(snapshot, initial, _cleanBackdrop!, initial);
            }

            renderCapture = fullCleanVisible ? needed : SKRectI.Intersect(maxRect, _cleanRect);
            return renderCapture.Width > 0 && renderCapture.Height > 0;
        }

        private SKImage? CaptureBackdrop(SKImage source, SKPoint sourceOrigin, GRContext? gpu, SKRectI capture,
            float sigmaX, float sigmaY, double renderScale, out SKRect sampleRect)
        {
            sampleRect = default;
            if (capture.Width <= 0 || capture.Height <= 0) return null;
            int width = Math.Max(1, (int)Math.Ceiling(capture.Width * renderScale));
            int height = Math.Max(1, (int)Math.Ceiling(capture.Height * renderScale));
            sampleRect = new SKRect(0, 0, width, height);
            using var colorSpace = source.ColorSpace;
            var info = new SKImageInfo(width, height, source.ColorType, SKAlphaType.Premul, colorSpace);
            if (!EnsureWorkSurfaces(info, source.IsTextureBacked ? gpu : null)) return null;

            _paint ??= new SKPaint { BlendMode = SKBlendMode.Src, Color = SKColors.White };
            UpdateFilter(
                QuantizeSigma(sigmaX * width / capture.Width),
                QuantizeSigma(sigmaY * height / capture.Height));
            _paint.ImageFilter = _blur;
            _blurSurface!.Canvas.Clear(SKColors.Transparent);
            _blurSurface.Canvas.DrawImage(source,
                new SKRect(capture.Left - sourceOrigin.X, capture.Top - sourceOrigin.Y,
                    capture.Right - sourceOrigin.X, capture.Bottom - sourceOrigin.Y),
                sampleRect, LinearSampling, _paint);
            return _blurSurface.Snapshot();
        }

        private bool EnsureWorkSurfaces(SKImageInfo info, GRContext? gpu)
        {
            bool sameContext = gpu is null ? _workContext is null
                : _workContext is not null && _workContext.TryGetTarget(out var previous) && ReferenceEquals(previous, gpu);
            var colorSpaceHandle = info.ColorSpace?.Handle ?? IntPtr.Zero;
            bool compatible = _blurSurface is not null && sameContext && _workInfo.ColorType == info.ColorType
                && _workColorSpaceHandle == colorSpaceHandle;
            if (_blurSurface is not null && _workInfo.Width >= info.Width && _workInfo.Height >= info.Height
                && _workInfo.Width <= Math.Max(64, info.Width * 2) && _workInfo.Height <= Math.Max(64, info.Height * 2)
                && compatible) return true;
            bool growing = compatible && (info.Width > _workInfo.Width || info.Height > _workInfo.Height);
            DisposeWorkSurfaces();
            var capacity = new SKImageInfo(growing ? (info.Width + 15) / 16 * 16 : info.Width,
                growing ? (info.Height + 15) / 16 * 16 : info.Height,
                info.ColorType, info.AlphaType, info.ColorSpace);
            _blurSurface = gpu is null ? SKSurface.Create(capacity) : SKSurface.Create(gpu, true, capacity);
            if (_blurSurface is null) return false;
            _workInfo = new SKImageInfo(capacity.Width, capacity.Height, capacity.ColorType, capacity.AlphaType);
            _workColorSpaceHandle = colorSpaceHandle;
            _workContext = gpu is null ? null : new WeakReference<GRContext>(gpu);
            return true;
        }

        private void DisposeWorkSurfaces()
        {
            _blurSurface?.Dispose();
            _blurSurface = null;
            _workContext = null;
        }

        private void DisposeCleanBackdrop()
        {
            _cleanBackdrop?.Dispose();
            _cleanBackdrop = null;
            _cleanContext = null;
            _cleanSourceSurface = null;
            _cleanRect = default;
            _cleanDeviceRect = default;
        }
    }
}
