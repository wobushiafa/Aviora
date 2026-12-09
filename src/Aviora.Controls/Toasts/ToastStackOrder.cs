namespace Aviora.Controls;

/// <summary>Specifies the vertical stacking order of notifications within a <see cref="ToastHost"/> placement panel.</summary>
public enum ToastStackOrder
{
    /// <summary>Places newer notifications at the top of the stack.</summary>
    NewestOnTop,

    /// <summary>Places older notifications at the top of the stack and appends newer ones below.</summary>
    OldestOnTop,
}
