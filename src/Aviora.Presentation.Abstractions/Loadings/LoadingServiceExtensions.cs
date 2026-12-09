namespace Aviora.Presentation.Loadings;

/// <summary>Provides exception-safe loading scopes and convenience overloads for <see cref="ILoadingService"/>.</summary>
public static class LoadingServiceExtensions
{
    /// <summary>Shows a loading presentation whose content is produced by a factory.</summary>
    public static ILoadingSession Show(
        this ILoadingService service,
        Func<object?> contentFactory,
        LoadingRequestOptions? options = null,
        string hostId = LoadingHostIds.DefaultId,
        CancellationToken cancellationToken = default)
    {
        if (service is null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (contentFactory is null)
        {
            throw new ArgumentNullException(nameof(contentFactory));
        }

        var request = new LoadingRequest
        {
            ContentFactory = contentFactory,
            Options = options,
            HostId = hostId,
        };
        return service.Show(request, cancellationToken);
    }

    /// <summary>Shows a loading presentation with per-request options.</summary>
    public static ILoadingSession Show(
        this ILoadingService service,
        LoadingRequestOptions options,
        object? content = null,
        string hostId = LoadingHostIds.DefaultId,
        CancellationToken cancellationToken = default)
    {
        if (service is null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        var request = new LoadingRequest(content)
        {
            Options = options,
            HostId = hostId,
        };
        return service.Show(request, cancellationToken);
    }

    /// <summary>Shows a loading presentation with explicit content and optional per-request options.</summary>
    public static ILoadingSession Show(
        this ILoadingService service,
        object? content,
        LoadingRequestOptions? options,
        string hostId = LoadingHostIds.DefaultId,
        CancellationToken cancellationToken = default)
    {
        if (service is null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        var request = new LoadingRequest(content)
        {
            Options = options,
            HostId = hostId,
        };
        return service.Show(request, cancellationToken);
    }

    /// <summary>Runs an asynchronous operation while a loading presentation is active.</summary>
    public static async Task RunAsync(
        this ILoadingService service,
        Func<Task> operation,
        LoadingRequest? request = null)
    {
        if (service is null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (operation is null)
        {
            throw new ArgumentNullException(nameof(operation));
        }

        using ILoadingSession session = service.Show(request);
        await operation().ConfigureAwait(false);
    }

    /// <summary>Runs an asynchronous operation while a loading presentation is active.</summary>
    public static async Task<TResult> RunAsync<TResult>(
        this ILoadingService service,
        Func<Task<TResult>> operation,
        LoadingRequest? request = null)
    {
        if (service is null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (operation is null)
        {
            throw new ArgumentNullException(nameof(operation));
        }

        using ILoadingSession session = service.Show(request);
        return await operation().ConfigureAwait(false);
    }

    /// <summary>Runs a cancellable asynchronous operation while a loading presentation is active.</summary>
    public static async Task RunAsync(
        this ILoadingService service,
        Func<CancellationToken, Task> operation,
        LoadingRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        if (service is null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (operation is null)
        {
            throw new ArgumentNullException(nameof(operation));
        }
        cancellationToken.ThrowIfCancellationRequested();

        using ILoadingSession session = service.Show(request, cancellationToken);
        await operation(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs a cancellable asynchronous operation with a result while loading is active.</summary>
    public static async Task<TResult> RunAsync<TResult>(
        this ILoadingService service,
        Func<CancellationToken, Task<TResult>> operation,
        LoadingRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        if (service is null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (operation is null)
        {
            throw new ArgumentNullException(nameof(operation));
        }
        cancellationToken.ThrowIfCancellationRequested();

        using ILoadingSession session = service.Show(request, cancellationToken);
        return await operation(cancellationToken).ConfigureAwait(false);
    }
}
