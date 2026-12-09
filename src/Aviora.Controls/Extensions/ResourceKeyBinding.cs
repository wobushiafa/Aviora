using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace Aviora.Controls.Extensions;

/// <summary>
/// Creates a dynamic resource binding that resolves a resource by key across the target's
/// local resource tree, <see cref="Avalonia.Controls.ThemeVariantScope"/>, and application theme variants.
/// </summary>
public class ResourceKeyBinding : MarkupExtension
{
    /// <summary>Initializes a new empty <see cref="ResourceKeyBinding"/>.</summary>
    public ResourceKeyBinding()
    {
    }

    /// <summary>Initializes a new <see cref="ResourceKeyBinding"/> for the specified resource key.</summary>
    /// <param name="key">The resource key to resolve.</param>
    public ResourceKeyBinding(string key)
    {
        Key = key;
    }

    /// <summary>Gets or sets the resource key to resolve.</summary>
    public string? Key { get; set; }

    /// <summary>Creates the dynamic resource binding used to resolve <see cref="Key"/>.</summary>
    /// <param name="serviceProvider">The XAML service provider.</param>
    /// <returns>
    /// A dynamic resource binding for <see cref="Key"/>, or <see cref="AvaloniaProperty.UnsetValue"/> when <see cref="Key"/> is null or whitespace.
    /// </returns>
    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        if (string.IsNullOrWhiteSpace(Key))
        {
            return AvaloniaProperty.UnsetValue;
        }

        return new DynamicResourceExtension(Key).ProvideValue(serviceProvider);
    }
}
