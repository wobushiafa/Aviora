using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace Aviora.Controls;

internal sealed class ChartTextLayout
{
    internal const int MaxCacheEntries = 512;

    private readonly Dictionary<TextKey, LinkedListNode<CacheEntry>> _cache = [];
    private readonly LinkedList<CacheEntry> _lru = new();

    internal int CacheCount => _cache.Count;

    public FormattedText Format(string value, double fontSize, IBrush brush) =>
        Format(value, fontSize, brush, FontFamily.Default, FontStyle.Normal, FontWeight.Normal);

    public FormattedText Format(
        string value,
        double fontSize,
        IBrush brush,
        FontFamily? fontFamily,
        FontStyle fontStyle,
        FontWeight fontWeight)
    {
        FontFamily resolvedFamily = fontFamily ?? FontFamily.Default;
        var key = new TextKey(value, Math.Max(1, fontSize), brush, resolvedFamily, fontStyle, fontWeight);
        if (_cache.TryGetValue(key, out LinkedListNode<CacheEntry>? existing))
        {
            if (!ReferenceEquals(_lru.First, existing))
            {
                _lru.Remove(existing);
                _lru.AddFirst(existing);
            }

            return existing.Value.Text;
        }

        var text = new FormattedText(
            value,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(resolvedFamily, fontStyle, fontWeight),
            key.FontSize,
            brush);

        if (_cache.Count >= MaxCacheEntries && _lru.Last is { } oldest)
        {
            _lru.RemoveLast();
            _cache.Remove(oldest.Value.Key);
        }

        LinkedListNode<CacheEntry> node = _lru.AddFirst(new CacheEntry(key, text));
        _cache.Add(key, node);
        return text;
    }

    public void Clear()
    {
        _cache.Clear();
        _lru.Clear();
    }

    private readonly record struct CacheEntry(TextKey Key, FormattedText Text);

    private readonly record struct TextKey(
        string Value,
        double FontSize,
        IBrush Brush,
        FontFamily FontFamily,
        FontStyle FontStyle,
        FontWeight FontWeight);
}
