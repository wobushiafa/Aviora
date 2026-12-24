using Avalonia.Controls;
using Aviora.Controls;
using Aviora.Demo.ViewModels;

namespace Aviora.Demo.Views;

public partial class TextInputPage : UserControl
{
    public TextInputPage()
    {
        InitializeComponent();
        TextInputAssist.AddInputRejectedHandler(this, OnInputRejected);
    }

    private void OnInputRejected(object? sender, TextInputRejectedEventArgs e)
    {
        if (DataContext is TextInputPageViewModel vm)
        {
            vm.RecordRejection(e.ProposedText, e.AcceptedText);
        }
    }
}
