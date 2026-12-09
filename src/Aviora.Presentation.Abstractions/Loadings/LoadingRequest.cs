namespace Aviora.Presentation.Loadings;

/// <summary>Describes a framework-independent loading overlay request.</summary>
public sealed class LoadingRequest
{
    /// <summary>Initializes a loading request with optional content or a ViewModel.</summary>
    public LoadingRequest(object? content = null)
    {
        Content = content;
    }

    /// <summary>Gets the optional content or ViewModel displayed by the host.</summary>
    public object? Content { get; }

    /// <summary>Gets an optional factory used to create loading content on the UI thread.</summary>
    public Func<object?>? ContentFactory { get; init; }

    /// <summary>Creates a request whose content is produced lazily by a factory.</summary>
    public static LoadingRequest Create(
        Func<object?> contentFactory,
        LoadingRequestOptions? options = null)
    {
        if (contentFactory is null)
        {
            throw new ArgumentNullException(nameof(contentFactory));
        }

        return new LoadingRequest
        {
            ContentFactory = contentFactory,
            Options = options,
        };
    }

    /// <summary>Gets the identifier of the target loading overlay host.</summary>
    public string HostId { get; init; } = LoadingHostIds.DefaultId;

    /// <summary>Gets optional per-request presentation overrides.</summary>
    public LoadingRequestOptions? Options { get; init; }

    /// <summary>Gets caller-defined metadata associated with the request.</summary>
    public object? Tag { get; init; }
}
