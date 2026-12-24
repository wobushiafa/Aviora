using Aviora.Controls;
using Aviora.Core.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aviora.Demo.ViewModels;

public partial class OtpInputPageViewModel : DemoPageViewModel
{
    public OtpInputPageViewModel()
        : base("验证码输入")
    {
    }

    public IReadOnlyList<OtpInputSize> Sizes { get; } = Enum.GetValues<OtpInputSize>();

    public IReadOnlyList<OtpInputStatus> Statuses { get; } = Enum.GetValues<OtpInputStatus>();

    public IReadOnlyList<TextInputMode> InputModes { get; } =
    [
        TextInputMode.DigitsOnly,
        TextInputMode.AlphaNumeric,
        TextInputMode.LettersOnly,
        TextInputMode.Hex,
    ];

    [ObservableProperty]
    private string _verifyCode = string.Empty;

    [ObservableProperty]
    private OtpInputStatus _verifyStatus = OtpInputStatus.Default;

    [ObservableProperty]
    private string _verifyFeedback = "请输入 123456 进行校验（输入其他任意 6 位数字将触发 Error 状态）。";

    [ObservableProperty]
    private string _passwordCode = "482910";

    [ObservableProperty]
    private string _alphaCode = "AV9K2M";

    [ObservableProperty]
    private string _playgroundValue = string.Empty;

    [ObservableProperty]
    private int _playgroundLength = 6;

    [ObservableProperty]
    private OtpInputSize _playgroundSize = OtpInputSize.Medium;

    [ObservableProperty]
    private OtpInputStatus _playgroundStatus = OtpInputStatus.Default;

    [ObservableProperty]
    private TextInputMode _playgroundInputMode = TextInputMode.DigitsOnly;

    [ObservableProperty]
    private bool _playgroundIsPassword;

    [ObservableProperty]
    private bool _playgroundIsReadOnly;

    [ObservableProperty]
    private double _playgroundSpacing = 8;

    [ObservableProperty]
    private string _playgroundPlaceholder = "○";

    [ObservableProperty]
    private string _playgroundSeparator = "—";

    [ObservableProperty]
    private int _playgroundSeparatorInterval = 3;

    [ObservableProperty]
    private string _playgroundEventLog = "等待输入...";

    partial void OnVerifyCodeChanged(string value)
    {
        if (value.Length < 6)
        {
            VerifyStatus = OtpInputStatus.Default;
            VerifyFeedback = $"已输入 {value.Length} / 6 位数字（正确验证码为 123456）。";
        }
    }

    [RelayCommand]
    private void VerifyOtp(string? code)
    {
        if (string.Equals(code, "123456", StringComparison.Ordinal))
        {
            VerifyStatus = OtpInputStatus.Success;
            VerifyFeedback = "验证成功！验证码 123456 匹配。";
        }
        else
        {
            VerifyStatus = OtpInputStatus.Error;
            VerifyFeedback = $"验证码 \"{code}\" 无效，正确值应为 123456。";
        }
    }

    [RelayCommand]
    private void ResetVerify()
    {
        VerifyCode = string.Empty;
        VerifyStatus = OtpInputStatus.Default;
        VerifyFeedback = "已清空，请重新输入 123456 进行校验。";
    }

    [RelayCommand]
    private void ClearPlayground()
    {
        PlaygroundValue = string.Empty;
        PlaygroundEventLog = "演练场内容已清空。";
    }

    [RelayCommand]
    private void PlaygroundCompleted(string? code)
    {
        PlaygroundEventLog = $"已触发 Completed 事件，完整输入值为：\"{code}\"";
    }
}
