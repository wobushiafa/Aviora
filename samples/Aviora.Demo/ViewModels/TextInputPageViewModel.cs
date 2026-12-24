using Aviora.Core.Input;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aviora.Demo.ViewModels;

public partial class TextInputPageViewModel : DemoPageViewModel
{
    public TextInputPageViewModel()
        : base("输入限制")
    {
    }

    public IReadOnlyList<TextInputMode> Modes { get; } = Enum.GetValues<TextInputMode>();

    public IReadOnlyList<TextInputCharacterCasing> Casings { get; } = Enum.GetValues<TextInputCharacterCasing>();

    public IReadOnlyList<TextInputCoerceTrigger> CoerceTriggers { get; } = Enum.GetValues<TextInputCoerceTrigger>();

    [ObservableProperty]
    private string _digitsCode = "004289";

    [ObservableProperty]
    private string _integerRangeText = "25";

    [ObservableProperty]
    private string _priceText = "128.50";

    [ObservableProperty]
    private string _temperatureText = "-12.5";

    [ObservableProperty]
    private string _lettersOnlyText = "AVIORA";

    [ObservableProperty]
    private string _identifierText = "hero_card_01";

    [ObservableProperty]
    private string _hexColorText = "0F766E";

    [ObservableProperty]
    private TextInputMode _playgroundMode = TextInputMode.Decimal;

    [ObservableProperty]
    private TextInputCharacterCasing _playgroundCasing = TextInputCharacterCasing.Normal;

    [ObservableProperty]
    private TextInputCoerceTrigger _playgroundCoerceTrigger = TextInputCoerceTrigger.LostFocusAndEnter;

    [ObservableProperty]
    private int _playgroundDecimalPlaces = 2;

    [ObservableProperty]
    private decimal? _playgroundMinimum = 0m;

    [ObservableProperty]
    private decimal? _playgroundMaximum = 999.99m;

    [ObservableProperty]
    private bool _playgroundPadDecimals = true;

    [ObservableProperty]
    private bool _playgroundAllowWhitespace;

    [ObservableProperty]
    private bool _playgroundNormalizeFullWidth = true;

    [ObservableProperty]
    private string _playgroundText = string.Empty;

    [ObservableProperty]
    private string _rejectionStatus = "可在上方任意输入框尝试键入或粘贴非法字符以查看过滤反馈。";

    public void RecordRejection(string proposed, string accepted)
    {
        RejectionStatus = $"已过滤输入：\"{proposed}\" → \"{accepted}\"";
    }
}
