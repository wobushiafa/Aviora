using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Aviora.Controls.Extensions;

namespace Aviora.Controls.Tests;

public class ThemeAndResourceBindingTests
{
    [AvaloniaFact]
    public void ResourceKeyBinding_reacts_to_theme_variant_changes_and_handles_missing_keys_safely()
    {
        var border = new Border();
        var binding = new ResourceKeyBinding { Key = "AvioraSurfaceBrush" };
        object dynamicBinding = binding.ProvideValue(new EmptyServiceProvider());
        border.Bind(Border.BackgroundProperty, Assert.IsAssignableFrom<Avalonia.Data.BindingBase>(dynamicBinding));

        var missingBinding = new ResourceKeyBinding { Key = "NonExistentAvioraResourceKey" };
        Assert.NotNull(missingBinding.ProvideValue(new EmptyServiceProvider()));

        var emptyBinding = new ResourceKeyBinding();
        Assert.Equal(AvaloniaProperty.UnsetValue, emptyBinding.ProvideValue(new EmptyServiceProvider()));

        var scope = new ThemeVariantScope
        {
            RequestedThemeVariant = ThemeVariant.Light,
            Child = border,
        };
        var window = new Window { Width = 200, Height = 200, Content = scope };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var lightBrush = Assert.IsAssignableFrom<ISolidColorBrush>(border.Background);
            Assert.Equal(Color.Parse("#FFFFFF"), lightBrush.Color);

            scope.RequestedThemeVariant = ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs();
            var darkBrush = Assert.IsAssignableFrom<ISolidColorBrush>(border.Background);
            Assert.Equal(Color.Parse("#111827"), darkBrush.Color);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Drawer_and_dialog_surface_backgrounds_adapt_to_dark_theme_and_loading_has_no_hardcoded_size()
    {
        var drawer = new Drawer();
        var dialog = new Dialog();
        var loading = new Loading();
        var progressRing = new ProgressRing();
        var panel = new StackPanel
        {
            Children = { drawer, dialog, loading, progressRing },
        };
        var scope = new ThemeVariantScope
        {
            RequestedThemeVariant = ThemeVariant.Dark,
            Child = panel,
        };
        var window = new Window { Width = 400, Height = 300, Content = scope };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var drawerSurface = Assert.IsAssignableFrom<ISolidColorBrush>(drawer.SurfaceBackground);
            var dialogSurface = Assert.IsAssignableFrom<ISolidColorBrush>(dialog.SurfaceBackground);
            Assert.Equal(Color.Parse("#111827"), drawerSurface.Color);
            Assert.Equal(Color.Parse("#111827"), dialogSurface.Color);

            Assert.True(double.IsNaN(loading.Width));
            Assert.True(double.IsNaN(loading.Height));
            Assert.True(double.IsNaN(progressRing.Width));
            Assert.True(double.IsNaN(progressRing.Height));
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
