using System.Runtime.InteropServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Aviora.Core.Input;

namespace Aviora.Controls.Tests;

public class OtpInputTests
{
    [Fact]
    public void OtpInput_has_safe_defaults_and_validates_bounds()
    {
        var otp = new OtpInput();

        Assert.Equal(6, otp.Length);
        Assert.Equal(string.Empty, otp.Value);
        Assert.Equal(OtpInputSize.Medium, otp.Size);
        Assert.Equal(OtpInputStatus.Default, otp.Status);
        Assert.Equal(TextInputMode.DigitsOnly, otp.InputMode);
        Assert.False(otp.IsPassword);
        Assert.Equal('●', otp.PasswordChar);
        Assert.False(otp.IsReadOnly);
        Assert.False(otp.IsComplete);
        Assert.True(otp.Focusable);

        Assert.Throws<ArgumentException>(() => otp.Length = 0);
        Assert.Throws<ArgumentException>(() => otp.Length = 33);
        Assert.Throws<ArgumentException>(() => otp.SlotSpacing = -1);
        Assert.Throws<ArgumentException>(() => otp.SeparatorInterval = 0);
        Assert.Throws<ArgumentException>(() => otp.SlotWidth = 0);
        Assert.Throws<ArgumentException>(() => otp.SlotHeight = -5);
    }

    [AvaloniaFact]
    public void Typing_digits_advances_slots_normalizes_full_width_and_raises_Completed_and_Command()
    {
        var command = new RecordingCommand();
        var otp = new OtpInput
        {
            Length = 4,
            CompletedCommand = command,
        };

        List<string> completedValues = [];
        otp.Completed += (_, args) => completedValues.Add(args.Value);

        Window window = new() { Width = 400, Height = 140, Content = otp };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            otp.Focus();

            // Non-digit is ignored.
            RaiseTextInput(otp, "x");
            Assert.Equal(string.Empty, otp.Value);
            Assert.Equal(0, otp.ActiveIndex);

            RaiseTextInput(otp, "1");
            RaiseTextInput(otp, "２"); // full-width digit normalized
            RaiseTextInput(otp, "3");
            Assert.Equal("123", otp.Value);
            Assert.Equal(3, otp.ActiveIndex);
            Assert.False(otp.IsComplete);
            Assert.Empty(completedValues);

            RaiseTextInput(otp, "4");
            Assert.Equal("1234", otp.Value);
            Assert.True(otp.IsComplete);
            Assert.Equal(["1234"], completedValues);
            Assert.Equal("1234", command.LastParameter);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Password_mode_masks_rendered_glyphs_while_preserving_underlying_Value()
    {
        var otp = new OtpInput
        {
            Length = 4,
            Value = "9876",
            IsPassword = true,
            PasswordChar = '*',
        };
        Window window = new() { Width = 400, Height = 140, Content = otp };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("9876", otp.Value);
            Assert.Contains(":password", otp.Classes);

            TextBlock[] glyphs = GetSlotGlyphs(otp);
            Assert.Equal(4, glyphs.Length);
            Assert.All(glyphs, g => Assert.Equal("*", g.Text));

            otp.IsPassword = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(["9", "8", "7", "6"], glyphs.Select(g => g.Text ?? string.Empty).ToArray());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Navigation_sparse_mid_slot_editing_Backspace_CtrlA_and_smart_PasteText_work()
    {
        var otp = new OtpInput { Length = 6 };
        List<string> completed = [];
        otp.Completed += (_, args) => completed.Add(args.Value);

        Window window = new() { Width = 480, Height = 140, Content = otp };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            otp.Focus();

            // Smart paste strips noise and fills from slot 0 when >= Length digits exist.
            otp.FocusSlot(3);
            otp.PasteText("Verification code: 123-456");
            Assert.Equal("123456", otp.Value);
            Assert.True(otp.IsComplete);
            Assert.Equal(["123456"], completed);

            // Navigate to slot 2, clear with Backspace, replace with '9' -> sparse edit preserves slots 3..5!
            otp.FocusSlot(2);
            RaiseKeyDown(otp, Key.Back);
            Assert.False(otp.IsComplete);
            Assert.Equal("12456", otp.Value);
            Assert.Equal(2, otp.ActiveIndex);

            RaiseTextInput(otp, "9");
            Assert.Equal("129456", otp.Value);
            Assert.True(otp.IsComplete);
            Assert.Equal(["123456", "129456"], completed);

            // Arrow navigation & Home / End
            RaiseKeyDown(otp, Key.Home);
            Assert.Equal(0, otp.ActiveIndex);
            RaiseKeyDown(otp, Key.Right);
            Assert.Equal(1, otp.ActiveIndex);
            RaiseKeyDown(otp, Key.End);
            Assert.Equal(5, otp.ActiveIndex);

            // Ctrl+A then Backspace clears all slots
            RaiseKeyDown(otp, Key.A, KeyModifiers.Control);
            RaiseKeyDown(otp, Key.Back);
            Assert.Equal(string.Empty, otp.Value);
            Assert.Equal(0, otp.ActiveIndex);
            Assert.False(otp.IsComplete);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ReadOnly_blocks_edits_and_AlphaNumeric_casing_and_AllowInputPredicate_work()
    {
        var otp = new OtpInput
        {
            Length = 4,
            InputMode = TextInputMode.AlphaNumeric,
            CharacterCasing = TextInputCharacterCasing.Upper,
            // Only letters in slots 0..1, only digits in slots 2..3
            AllowInputPredicate = (ch, index) => index < 2 ? char.IsLetter(ch) : char.IsDigit(ch),
        };
        Window window = new() { Width = 400, Height = 140, Content = otp };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            otp.Focus();

            RaiseTextInput(otp, "9"); // rejected at slot 0
            Assert.Equal(string.Empty, otp.Value);

            RaiseTextInput(otp, "a");
            RaiseTextInput(otp, "b");
            RaiseTextInput(otp, "c"); // rejected at slot 2
            RaiseTextInput(otp, "4");
            RaiseTextInput(otp, "2");
            Assert.Equal("AB42", otp.Value);

            otp.IsReadOnly = true;
            RaiseKeyDown(otp, Key.Back);
            RaiseTextInput(otp, "9");
            otp.PasteText("ZZ99");
            Assert.Equal("AB42", otp.Value);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Separators_sizes_statuses_and_rendered_status_pixels_work()
    {
        var otp = new OtpInput
        {
            Length = 6,
            Value = "1234",
            Size = OtpInputSize.Large,
            Status = OtpInputStatus.Error,
            Separator = "—",
            SeparatorInterval = 3,
            PlaceholderChar = "○",
            Margin = new Thickness(16),
        };
        Window window = new()
        {
            Width = 520,
            Height = 140,
            Background = Brushes.White,
            Content = otp,
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            Assert.Contains(":large", otp.Classes);
            Assert.Contains(":error", otp.Classes);
            Assert.Equal(48, otp.SlotWidth);
            Assert.Equal(50, otp.SlotHeight);

            StackPanel host = otp.GetTemplateDescendants()
                .OfType<StackPanel>()
                .Single(p => p.Name == OtpInput.SlotsHostPartName);
            // 6 slots + 1 separator after slot 2
            Assert.Equal(7, host.Children.Count);
            ContentPresenter separator = Assert.IsType<ContentPresenter>(host.Children[3]);
            Assert.Equal("—", separator.Content);

            // Empty slots 4..5 show placeholder char
            TextBlock[] glyphs = GetSlotGlyphs(otp);
            Assert.Equal("○", glyphs[4].Text);
            Assert.Equal("○", glyphs[5].Text);

            // Rendered pixel verification: Error status paints visible red border/tint pixels without FluentTheme!
            using WriteableBitmap? bmp = window.CaptureRenderedFrame();
            Assert.NotNull(bmp);
            int redTintedPixels = CountRedTintedPixels(bmp!);
            Assert.True(redTintedPixels > 200, $"Expected visible Error status pixels on OtpInput, found {redTintedPixels}");

            // Custom SeparatorFactory overrides Separator/SeparatorInterval
            otp.SeparatorFactory = index => index is 1 or 3 ? ":" : null;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(8, host.Children.Count); // 6 slots + 2 separators
        }
        finally
        {
            window.Close();
        }
    }

    private static TextBlock[] GetSlotGlyphs(OtpInput otp)
    {
        StackPanel host = otp.GetTemplateDescendants()
            .OfType<StackPanel>()
            .Single(p => p.Name == OtpInput.SlotsHostPartName);

        return host.Children
            .OfType<Border>()
            .Select(border => border.GetVisualDescendants().OfType<TextBlock>().Single())
            .ToArray();
    }

    private static void RaiseTextInput(Control target, string text)
    {
        target.RaiseEvent(new TextInputEventArgs
        {
            RoutedEvent = InputElement.TextInputEvent,
            Text = text,
            Source = target,
        });
    }

    private static void RaiseKeyDown(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        target.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers,
            Source = target,
        });
    }

    private static int CountRedTintedPixels(WriteableBitmap bitmap)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        byte[] row = new byte[fb.RowBytes];
        int count = 0;

        for (int y = 0; y < fb.Size.Height; y++)
        {
            Marshal.Copy(fb.Address + (y * fb.RowBytes), row, 0, row.Length);
            for (int x = 0; x < fb.Size.Width; x++)
            {
                int idx = x * 4;
                byte r = fb.Format == PixelFormats.Rgba8888 ? row[idx] : row[idx + 2];
                byte g = row[idx + 1];
                byte b = fb.Format == PixelFormats.Rgba8888 ? row[idx + 2] : row[idx];
                if (r > g + 25 && r > b + 25)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private sealed class RecordingCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged;

        public object? LastParameter { get; private set; }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => LastParameter = parameter;

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
