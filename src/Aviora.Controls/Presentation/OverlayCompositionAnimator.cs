using System.Diagnostics;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;

namespace Aviora.Controls.Presentation;

/// <summary>
/// Provides unified GPU compositor animations for presentation overlays, surfaces, and hero views
/// via <see cref="ElementComposition.GetElementVisual(Visual)"/>, with safe synchronization helpers
/// and graceful fallback when a <see cref="CompositionVisual"/> is unavailable.
/// </summary>
internal static class OverlayCompositionAnimator
{
    public const string OpacityPropertyName = "Opacity";
    public const string TranslationPropertyName = "Translation";
    public const string OffsetPropertyName = "Offset";
    public const string ScalePropertyName = "Scale";

    public static readonly Vector3D ZeroVector = new(0, 0, 0);
    public static readonly Vector3D UnitScale = new(1, 1, 1);

    private static readonly Easing DefaultEasing = new CubicEaseOut();

    public static bool TryGetVisual(Visual? visual, out CompositionVisual? compositionVisual)
    {
        compositionVisual = visual is not null ? ElementComposition.GetElementVisual(visual) : null;
        return compositionVisual is not null;
    }

    public static bool HasCompositionVisual(Visual? visual) =>
        visual is not null && ElementComposition.GetElementVisual(visual) is not null;

    public static bool TryAnimateOpacity(
        Visual? visual,
        float from,
        float to,
        TimeSpan duration,
        Easing? easing = null)
    {
        if (duration <= TimeSpan.Zero || !TryGetVisual(visual, out CompositionVisual? compositionVisual))
        {
            return false;
        }

        return AnimateOpacity(compositionVisual!, from, to, duration, easing);
    }

    public static bool AnimateOpacity(
        CompositionVisual compositionVisual,
        float from,
        float to,
        TimeSpan duration,
        Easing? easing = null)
    {
        if (duration <= TimeSpan.Zero)
        {
            return false;
        }

        float clampedFrom = Math.Clamp(from, 0.0f, 1.0f);
        float clampedTo = Math.Clamp(to, 0.0f, 1.0f);
        Easing effectiveEasing = easing ?? DefaultEasing;

        compositionVisual.StopAnimation(OpacityPropertyName);
        compositionVisual.Opacity = clampedFrom;

        ScalarKeyFrameAnimation animation = compositionVisual.Compositor.CreateScalarKeyFrameAnimation();
        animation.Duration = duration;
        animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
        animation.InsertKeyFrame(0.0f, clampedFrom);
        animation.InsertKeyFrame(1.0f, clampedTo, effectiveEasing);
        compositionVisual.StartAnimation(OpacityPropertyName, animation);
        return true;
    }

    public static bool TryAnimateTranslation(
        Visual? visual,
        Vector3D from,
        Vector3D to,
        TimeSpan duration,
        Easing? easing = null)
    {
        if (duration <= TimeSpan.Zero || !TryGetVisual(visual, out CompositionVisual? compositionVisual))
        {
            return false;
        }

        return AnimateTranslation(compositionVisual!, from, to, duration, easing);
    }

    public static bool AnimateTranslation(
        CompositionVisual compositionVisual,
        Vector3D from,
        Vector3D to,
        TimeSpan duration,
        Easing? easing = null)
    {
        if (duration <= TimeSpan.Zero)
        {
            return false;
        }

        Easing effectiveEasing = easing ?? DefaultEasing;

        compositionVisual.StopAnimation(TranslationPropertyName);
        compositionVisual.Translation = from;

        Vector3DKeyFrameAnimation animation = compositionVisual.Compositor.CreateVector3DKeyFrameAnimation();
        animation.Duration = duration;
        animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
        animation.InsertKeyFrame(0.0f, from);
        animation.InsertKeyFrame(1.0f, to, effectiveEasing);
        compositionVisual.StartAnimation(TranslationPropertyName, animation);
        return true;
    }

    public static bool TryAnimateOffset(
        Visual? visual,
        Vector3D from,
        Vector3D to,
        TimeSpan duration,
        Easing? easing = null)
    {
        if (duration <= TimeSpan.Zero || !TryGetVisual(visual, out CompositionVisual? compositionVisual))
        {
            return false;
        }

        return AnimateOffset(compositionVisual!, from, to, duration, easing);
    }

    public static bool AnimateOffset(
        CompositionVisual compositionVisual,
        Vector3D from,
        Vector3D to,
        TimeSpan duration,
        Easing? easing = null)
    {
        if (duration <= TimeSpan.Zero)
        {
            return false;
        }

        Easing effectiveEasing = easing ?? DefaultEasing;

        compositionVisual.StopAnimation(OffsetPropertyName);
        compositionVisual.Offset = from;

        Vector3DKeyFrameAnimation animation = compositionVisual.Compositor.CreateVector3DKeyFrameAnimation();
        animation.Duration = duration;
        animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
        animation.InsertKeyFrame(0.0f, from);
        animation.InsertKeyFrame(1.0f, to, effectiveEasing);
        compositionVisual.StartAnimation(OffsetPropertyName, animation);
        return true;
    }

    public static bool TryAnimateScale(
        Visual? visual,
        Vector3D from,
        Vector3D to,
        Vector3D centerPoint,
        TimeSpan duration,
        Easing? easing = null)
    {
        if (duration <= TimeSpan.Zero || !TryGetVisual(visual, out CompositionVisual? compositionVisual))
        {
            return false;
        }

        return AnimateScale(compositionVisual!, from, to, centerPoint, duration, easing);
    }

    public static bool AnimateScale(
        CompositionVisual compositionVisual,
        Vector3D from,
        Vector3D to,
        Vector3D centerPoint,
        TimeSpan duration,
        Easing? easing = null)
    {
        if (duration <= TimeSpan.Zero)
        {
            return false;
        }

        Easing effectiveEasing = easing ?? DefaultEasing;

        compositionVisual.StopAnimation(ScalePropertyName);
        compositionVisual.CenterPoint = centerPoint;
        compositionVisual.Scale = from;

        Vector3DKeyFrameAnimation animation = compositionVisual.Compositor.CreateVector3DKeyFrameAnimation();
        animation.Duration = duration;
        animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
        animation.InsertKeyFrame(0.0f, from);
        animation.InsertKeyFrame(1.0f, to, effectiveEasing);
        compositionVisual.StartAnimation(ScalePropertyName, animation);
        return true;
    }

    public static Vector3D GetCenterPoint(Visual visual) =>
        new(visual.Bounds.Width * 0.5, visual.Bounds.Height * 0.5, 0);

    public static void StopOpacity(Visual? visual, float? finalOpacity = null)
    {
        if (!TryGetVisual(visual, out CompositionVisual? compositionVisual))
        {
            return;
        }

        compositionVisual!.StopAnimation(OpacityPropertyName);
        if (finalOpacity.HasValue)
        {
            compositionVisual.Opacity = Math.Clamp(finalOpacity.Value, 0.0f, 1.0f);
        }
    }

    public static void StopTranslation(Visual? visual, Vector3D? finalTranslation = null)
    {
        if (!TryGetVisual(visual, out CompositionVisual? compositionVisual))
        {
            return;
        }

        compositionVisual!.StopAnimation(TranslationPropertyName);
        if (finalTranslation.HasValue)
        {
            compositionVisual.Translation = finalTranslation.Value;
        }
    }

    public static void StopScale(Visual? visual, Vector3D? finalScale = null)
    {
        if (!TryGetVisual(visual, out CompositionVisual? compositionVisual))
        {
            return;
        }

        compositionVisual!.StopAnimation(ScalePropertyName);
        if (finalScale.HasValue)
        {
            compositionVisual.Scale = finalScale.Value;
        }
    }

    public static void StopAll(
        Visual? visual,
        float? finalOpacity = null,
        Vector3D? finalTranslation = null,
        Vector3D? finalScale = null)
    {
        if (!TryGetVisual(visual, out CompositionVisual? compositionVisual))
        {
            return;
        }

        compositionVisual!.StopAnimation(OpacityPropertyName);
        compositionVisual.StopAnimation(TranslationPropertyName);
        compositionVisual.StopAnimation(OffsetPropertyName);
        compositionVisual.StopAnimation(ScalePropertyName);

        if (finalOpacity.HasValue)
        {
            compositionVisual.Opacity = Math.Clamp(finalOpacity.Value, 0.0f, 1.0f);
        }

        if (finalTranslation.HasValue)
        {
            compositionVisual.Translation = finalTranslation.Value;
        }

        if (finalScale.HasValue)
        {
            compositionVisual.Scale = finalScale.Value;
        }
    }

    public static double EvaluateProgress(long startTimestamp, TimeSpan duration, Easing? easing, long nowTimestamp)
    {
        double durationMs = duration.TotalMilliseconds;
        if (durationMs <= 0)
        {
            return 1.0;
        }

        double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp, nowTimestamp).TotalMilliseconds;
        double rawT = Math.Clamp(elapsedMs / durationMs, 0.0, 1.0);
        return (easing ?? DefaultEasing).Ease(rawT);
    }

    public static void SetOpacityWithoutTransition(Visual visual, double opacity)
    {
        if (visual is Animatable animatable && animatable.Transitions is { } saved)
        {
            animatable.Transitions = null;
            visual.Opacity = opacity;
            animatable.Transitions = saved;
        }
        else
        {
            visual.Opacity = opacity;
        }
    }

    public static void SetTranslateWithoutTransition(TranslateTransform transform, double x, double y)
    {
        if (transform.Transitions is { } saved)
        {
            transform.Transitions = null;
            transform.X = x;
            transform.Y = y;
            transform.Transitions = saved;
        }
        else
        {
            transform.X = x;
            transform.Y = y;
        }
    }

    public static void SetScaleWithoutTransition(ScaleTransform transform, double scaleX, double scaleY)
    {
        if (transform.Transitions is { } saved)
        {
            transform.Transitions = null;
            transform.ScaleX = scaleX;
            transform.ScaleY = scaleY;
            transform.Transitions = saved;
        }
        else
        {
            transform.ScaleX = scaleX;
            transform.ScaleY = scaleY;
        }
    }
}
