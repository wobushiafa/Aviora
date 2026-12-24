using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Aviora.Core.Input;

namespace Aviora.Controls.Tests;

public class TextInputAssistTests
{
    [AvaloniaFact]
    public void Attached_properties_build_filter_options_and_support_mid_string_selection_replacement()
    {
        TextBox textBox = new();
        TextInputAssist.SetMode(textBox, TextInputMode.Decimal);
        TextInputAssist.SetDecimalPlaces(textBox, 2);
        TextInputAssist.SetMinimum(textBox, 0m);
        TextInputAssist.SetMaximum(textBox, 9999.99m);
        TextInputAssist.SetPadDecimalPlaces(textBox, true);
        TextInputAssist.SetCharacterCasing(textBox, TextInputCharacterCasing.Upper);

        TextInputFilterOptions options = TextInputAssist.GetFilterOptions(textBox);
        Assert.Equal(TextInputMode.Decimal, options.Mode);
        Assert.Equal(2, options.DecimalPlaces);
        Assert.Equal(0m, options.Minimum);
        Assert.Equal(9999.99m, options.Maximum);
        Assert.True(options.PadDecimalPlaces);
        Assert.Equal(TextInputCharacterCasing.Upper, options.CharacterCasing);

        Window window = new() { Width = 320, Height = 120, Content = textBox };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            textBox.Focus();

            textBox.Text = "12.34";
            // Reverse selection (SelectionStart > SelectionEnd) covering "2.3"
            textBox.SelectionStart = 4;
            textBox.SelectionEnd = 1;

            TextInputEventArgs args = RaiseTextInput(textBox, "a9.87b");
            Assert.True(args.Handled);
            Assert.Equal("19.87", textBox.Text);
            Assert.Equal(5, textBox.CaretIndex);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TextInput_blocks_invalid_chars_normalizes_full_width_and_raises_InputRejected()
    {
        TextBox textBox = new();
        TextInputAssist.SetMode(textBox, TextInputMode.DigitsOnly);

        List<TextInputRejectedEventArgs> rejected = [];
        TextInputAssist.AddInputRejectedHandler(textBox, (_, args) => rejected.Add(args));

        Window window = new() { Width = 320, Height = 120, Content = textBox };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            textBox.Focus();

            // Valid ASCII digits pass through to TextBox natively without triggering InputRejected.
            RaiseTextInput(textBox, "012");
            Assert.Equal("012", textBox.Text);
            Assert.Equal(3, textBox.CaretIndex);
            Assert.Empty(rejected);

            // Invalid English letters are blocked at Tunnel stage and raise InputRejected.
            TextInputEventArgs invalid = RaiseTextInput(textBox, "abc");
            Assert.True(invalid.Handled);
            Assert.Equal("012", textBox.Text);
            Assert.Single(rejected);
            Assert.Equal("012abc", rejected[0].ProposedText);
            Assert.Equal("012", rejected[0].AcceptedText);

            // Full-width CJK digits are normalized and inserted accurately.
            TextInputEventArgs fullWidth = RaiseTextInput(textBox, "３４");
            Assert.True(fullWidth.Handled);
            Assert.Equal("01234", textBox.Text);
            Assert.Equal(5, textBox.CaretIndex);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Bulk_paste_sanitizes_decimal_precision_and_Enter_or_LostFocus_clamps_and_pads()
    {
        TextBox priceBox = new();
        TextInputAssist.SetMode(priceBox, TextInputMode.Decimal);
        TextInputAssist.SetDecimalPlaces(priceBox, 2);
        TextInputAssist.SetMinimum(priceBox, 10m);
        TextInputAssist.SetMaximum(priceBox, 500m);
        TextInputAssist.SetPadDecimalPlaces(priceBox, true);

        Button otherFocusTarget = new() { Content = "Other" };
        StackPanel root = new() { Children = { priceBox, otherFocusTarget } };
        Window window = new() { Width = 360, Height = 160, Content = root };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            priceBox.Focus();

            // Simulate paste inserting noisy text with excess precision.
            priceBox.Text = "abc12.3456xyz";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("12.34", priceBox.Text);

            // Type value above maximum, then commit with Enter -> clamped and zero-padded.
            priceBox.Text = "999";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("999", priceBox.Text);

            priceBox.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Enter,
                Source = priceBox,
            });
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("500.00", priceBox.Text);

            // Value below minimum clamps on LostFocus.
            priceBox.Text = "3.5";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("3.5", priceBox.Text);

            otherFocusTarget.Focus();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("10.00", priceBox.Text);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LettersOnly_casing_Coerce_helper_and_IsEnabled_toggle_work()
    {
        TextBox box = new();
        TextInputAssist.SetMode(box, TextInputMode.LettersOnly);
        TextInputAssist.SetCharacterCasing(box, TextInputCharacterCasing.Upper);
        TextInputAssist.SetAllowWhitespace(box, true);
        TextInputAssist.SetTrimOnCommit(box, true);

        Window window = new() { Width = 320, Height = 120, Content = box };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            box.Text = "  aviora 123 ui  ";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("  AVIORA  UI  ", box.Text);

            string coerced = TextInputAssist.Coerce(box);
            Assert.Equal("AVIORA  UI", coerced);
            Assert.Equal("AVIORA  UI", box.Text);

            // Disabling TextInputAssist allows unrestricted input immediately.
            TextInputAssist.SetIsEnabled(box, false);
            box.Text = "123-free!";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("123-free!", box.Text);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void DecimalPlaces_rejects_negative_values()
    {
        TextBox box = new();
        Assert.Throws<ArgumentException>(() => TextInputAssist.SetDecimalPlaces(box, -1));
    }

    private static TextInputEventArgs RaiseTextInput(TextBox textBox, string text)
    {
        TextInputEventArgs args = new()
        {
            RoutedEvent = InputElement.TextInputEvent,
            Text = text,
            Source = textBox,
        };
        textBox.RaiseEvent(args);
        return args;
    }
}
