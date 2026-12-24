using Avalonia;
using Aviora.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public partial class BadgePageViewModel : DemoPageViewModel
{
    public BadgePageViewModel()
        : base("标记")
    {
    }

    public IReadOnlyList<BadgeType> BadgeTypes { get; } = Enum.GetValues<BadgeType>();

    public IReadOnlyList<BadgePlacement> Placements { get; } = Enum.GetValues<BadgePlacement>();

    [ObservableProperty]
    private int _count = 5;

    [ObservableProperty]
    private bool _showBadge = true;

    [ObservableProperty]
    private bool _showZero;

    [ObservableProperty]
    private bool _isProcessing = true;

    [ObservableProperty]
    private string _playgroundValue = "18";

    [ObservableProperty]
    private BadgeType _playgroundType = BadgeType.Default;

    [ObservableProperty]
    private BadgePlacement _playgroundPlacement = BadgePlacement.TopRight;

    [ObservableProperty]
    private bool _playgroundIsDot;

    [ObservableProperty]
    private bool _playgroundIsProcessing;

    [ObservableProperty]
    private bool _playgroundShow = true;

    [ObservableProperty]
    private bool _playgroundShowZero = true;

    [ObservableProperty]
    private double _playgroundDotSize = 8;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlaygroundOffset))]
    private double _playgroundOffsetX;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlaygroundOffset))]
    private double _playgroundOffsetY;

    public Point PlaygroundOffset => new(PlaygroundOffsetX, PlaygroundOffsetY);

    [RelayCommand]
    private void IncrementCount() => Count++;

    [RelayCommand]
    private void DecrementCount() => Count = Math.Max(0, Count - 1);

    [RelayCommand]
    private void ResetCount() => Count = 0;

    [RelayCommand]
    private void SetOverflowCount() => Count = 105;

    [RelayCommand]
    private void ResetOffset()
    {
        PlaygroundOffsetX = 0;
        PlaygroundOffsetY = 0;
    }
}
