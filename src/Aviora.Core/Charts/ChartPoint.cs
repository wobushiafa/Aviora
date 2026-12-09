using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Aviora.Core.Charts;

/// <summary>
/// Default framework-independent implementation of <see cref="IChartPoint"/> with change notifications.
/// </summary>
public class ChartPoint : IChartPoint, INotifyPropertyChanged
{
    private object? _key;
    private string? _label;
    private double _value;
    private string? _toolTip;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <inheritdoc />
    public virtual object? Key
    {
        get => _key;
        set => SetField(ref _key, value);
    }

    /// <inheritdoc />
    public virtual string? Label
    {
        get => _label;
        set => SetField(ref _label, value);
    }

    /// <inheritdoc />
    public virtual double Value
    {
        get => _value;
        set => SetField(ref _value, value);
    }

    /// <inheritdoc />
    public virtual string? ToolTip
    {
        get => _toolTip;
        set => SetField(ref _toolTip, value);
    }

    /// <summary>
    /// Updates <paramref name="field"/> and raises <see cref="PropertyChanged"/> when the value changes.
    /// </summary>
    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>
    /// Raises <see cref="PropertyChanged"/> for <paramref name="propertyName"/>.
    /// </summary>
    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
