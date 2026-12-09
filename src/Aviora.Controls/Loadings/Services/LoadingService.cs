using Avalonia.Threading;
using Aviora.Presentation.Loadings;

namespace Aviora.Controls;

/// <summary>Default thread-safe implementation of scoped loading presentations.</summary>
public class LoadingService : ILoadingHostService
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, HostState> _hosts = new(StringComparer.Ordinal);
    private readonly LoadingServiceOptions? _options;

    /// <summary>Initializes a loading service that uses each host's configured defaults.</summary>
    public LoadingService()
        : this(null)
    {
    }

    /// <summary>Initializes a loading service with optional application-wide presentation defaults.</summary>
    public LoadingService(LoadingServiceOptions? options)
    {
        _options = options;
    }

    /// <summary>Gets the application-wide options configured for this service, if any.</summary>
    protected LoadingServiceOptions? Options => _options;

    /// <inheritdoc />
    public virtual ILoadingSession Show(LoadingRequest? request = null) =>
        Show(request, CancellationToken.None);

    /// <inheritdoc />
    public virtual ILoadingSession Show(LoadingRequest? request, CancellationToken cancellationToken)
    {
        request ??= new LoadingRequest();
        ArgumentException.ThrowIfNullOrWhiteSpace(request.HostId);
        cancellationToken.ThrowIfCancellationRequested();

        request = ApplyOptions(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.HostId);

        var operation = new LoadingOperation(this, request, cancellationToken);
        if (request.ContentFactory is null)
        {
            operation.SetResolvedContent(request.Content);
        }
        else if (Dispatcher.UIThread.CheckAccess())
        {
            operation.SetResolvedContent(request.ContentFactory());
        }

        lock (_syncRoot)
        {
            GetOrCreateState(request.HostId).Operations.Add(operation);
        }

        operation.RegisterCancellation();
        ScheduleRefresh(request.HostId);
        return operation;
    }

    /// <summary>Applies service-level default options to an incoming loading request.</summary>
    protected virtual LoadingRequest ApplyOptions(LoadingRequest request)
    {
        if (_options is null)
        {
            return request;
        }

        LoadingRequestOptions? mergedOptions = MergeOptions(request.Options, _options);
        object? content = request.Content;
        if (content is null && request.ContentFactory is null)
        {
            content = _options.DefaultContent ?? _options.DefaultMessage;
        }

        return new LoadingRequest(content)
        {
            ContentFactory = request.ContentFactory,
            HostId = request.HostId,
            Options = mergedOptions,
            Tag = request.Tag,
        };
    }

    /// <inheritdoc />
    public virtual void Attach(ILoadingHost host, string hostId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostId);

        lock (_syncRoot)
        {
            HostState state = GetOrCreateState(hostId);
            if (state.Host is not null && !ReferenceEquals(state.Host, host))
            {
                throw new InvalidOperationException($"A LoadingOverlay with HostId '{hostId}' is already attached.");
            }

            state.Host = host;
        }

        ScheduleRefresh(hostId);
    }

    /// <inheritdoc />
    public virtual void Detach(ILoadingHost host, string hostId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostId);

        lock (_syncRoot)
        {
            if (_hosts.TryGetValue(hostId, out HostState? state) && ReferenceEquals(state.Host, host))
            {
                state.Host = null;
                if (state.Operations.Count == 0)
                {
                    _hosts.Remove(hostId);
                }
            }
        }
    }

    /// <summary>Posts a host synchronization callback to the UI thread.</summary>
    protected virtual void PostToUI(Action action) => Dispatcher.UIThread.Post(action);

    /// <summary>Delivers the synchronized active loading snapshot to the visual host.</summary>
    protected virtual void SynchronizeHost(ILoadingHost host, IReadOnlyList<LoadingPresentation> presentations) =>
        host.Synchronize(presentations);

    private static LoadingRequestOptions? MergeOptions(
        LoadingRequestOptions? requestOptions,
        LoadingServiceOptions serviceOptions)
    {
        TimeSpan? showDelay = requestOptions?.ShowDelay ?? serviceOptions.DefaultShowDelay;
        TimeSpan? minDuration = requestOptions?.MinimumDisplayDuration ?? serviceOptions.DefaultMinimumDisplayDuration;
        TimeSpan? closeDelay = requestOptions?.CloseDelay ?? serviceOptions.DefaultCloseDelay;
        string? indicatorStyle = requestOptions?.IndicatorStyle ?? serviceOptions.DefaultIndicatorStyle;
        bool? isOverlayVisible = requestOptions?.IsOverlayVisible ?? serviceOptions.DefaultIsOverlayVisible;

        if (showDelay is null &&
            minDuration is null &&
            closeDelay is null &&
            indicatorStyle is null &&
            isOverlayVisible is null)
        {
            return null;
        }

        return new LoadingRequestOptions
        {
            ShowDelay = showDelay,
            MinimumDisplayDuration = minDuration,
            CloseDelay = closeDelay,
            IndicatorStyle = indicatorStyle,
            IsOverlayVisible = isOverlayVisible,
        };
    }

    private bool Close(LoadingOperation operation)
    {
        bool removed;
        lock (_syncRoot)
        {
            if (operation.IsClosed || !_hosts.TryGetValue(operation.Request.HostId, out HostState? state))
            {
                return false;
            }

            removed = state.Operations.Remove(operation);
            if (removed)
            {
                operation.MarkClosed();
                if (state.Host is null && state.Operations.Count == 0)
                {
                    _hosts.Remove(operation.Request.HostId);
                }
            }
        }

        if (removed)
        {
            ScheduleRefresh(operation.Request.HostId);
        }

        return removed;
    }

    private void ScheduleRefresh(string hostId) => PostToUI(() => Refresh(hostId));

    private void Refresh(string hostId)
    {
        ILoadingHost? host;
        LoadingOperation[] activeOperations;
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(hostId, out HostState? state) || state.Host is null)
            {
                return;
            }

            host = state.Host;
            activeOperations = state.Operations
                .Where(operation => !operation.IsClosed)
                .ToArray();
        }

        var presentations = new List<LoadingPresentation>(activeOperations.Length);
        foreach (LoadingOperation operation in activeOperations)
        {
            if (operation.IsClosed)
            {
                continue;
            }

            if (!operation.IsContentResolved)
            {
                try
                {
                    operation.EnsureContentResolved();
                }
                catch
                {
                    Close(operation);
                    continue;
                }
            }

            presentations.Add(new LoadingPresentation(operation.Id, operation.Request, operation.Content));
        }

        SynchronizeHost(host, presentations);
    }

    private HostState GetOrCreateState(string hostId)
    {
        if (!_hosts.TryGetValue(hostId, out HostState? state))
        {
            state = new HostState();
            _hosts.Add(hostId, state);
        }

        return state;
    }

    private sealed class HostState
    {
        public ILoadingHost? Host { get; set; }

        public List<LoadingOperation> Operations { get; } = new();
    }

    private sealed class LoadingOperation : ILoadingSession
    {
        private readonly LoadingService _owner;
        private readonly object _registrationLock = new();
        private CancellationTokenRegistration _registration;
        private int _isClosed;
        private bool _isContentResolved;

        public LoadingOperation(LoadingService owner, LoadingRequest request, CancellationToken cancellationToken)
        {
            _owner = owner;
            Request = request;
            CancellationToken = cancellationToken;
        }

        public Guid Id { get; } = Guid.NewGuid();

        public LoadingRequest Request { get; }

        public CancellationToken CancellationToken { get; }

        public object? Content { get; private set; }

        public bool IsContentResolved => _isContentResolved;

        public bool IsClosed => Volatile.Read(ref _isClosed) != 0;

        public void SetResolvedContent(object? content)
        {
            Content = content;
            _isContentResolved = true;
        }

        public void EnsureContentResolved()
        {
            if (_isContentResolved)
            {
                return;
            }

            Content = Request.ContentFactory is not null ? Request.ContentFactory() : Request.Content;
            _isContentResolved = true;
        }

        public void RegisterCancellation()
        {
            if (!CancellationToken.CanBeCanceled || IsClosed)
            {
                return;
            }

            CancellationTokenRegistration registration = CancellationToken.Register(() => _owner.Close(this));
            bool shouldDispose;
            lock (_registrationLock)
            {
                if (IsClosed)
                {
                    shouldDispose = true;
                }
                else
                {
                    _registration = registration;
                    shouldDispose = false;
                }
            }

            if (shouldDispose)
            {
                registration.Dispose();
            }
        }

        public bool Close() => _owner.Close(this);

        public void Dispose() => Close();

        public void MarkClosed()
        {
            if (Interlocked.Exchange(ref _isClosed, 1) != 0)
            {
                return;
            }

            CancellationTokenRegistration registration;
            lock (_registrationLock)
            {
                registration = _registration;
                _registration = default;
            }

            registration.Dispose();
        }
    }
}
