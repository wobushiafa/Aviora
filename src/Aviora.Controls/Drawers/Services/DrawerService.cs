using Avalonia.Threading;
using Aviora.Presentation.Drawers;

namespace Aviora.Controls;

/// <summary>
/// Default queued implementation of <see cref="IDrawerService"/>.
/// </summary>
public class DrawerService : IDrawerHostService
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, HostState> _hosts = new(StringComparer.Ordinal);
    private readonly DrawerServiceOptions? _options;

    /// <summary>Initializes a drawer service that uses each host's configured defaults.</summary>
    public DrawerService()
        : this(null)
    {
    }

    /// <summary>Initializes a drawer service with optional application-wide presentation defaults.</summary>
    public DrawerService(DrawerServiceOptions? options)
    {
        _options = options;
    }

    /// <summary>Gets the application-wide options configured for this service, if any.</summary>
    protected DrawerServiceOptions? Options => _options;

    /// <inheritdoc />
    public virtual Task<DrawerResult> ShowAsync(DrawerRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.HostId);

        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<DrawerResult>(cancellationToken);
        }

        request = ApplyOptions(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.HostId);

        var operation = new DrawerOperation(this, request, cancellationToken);
        if (request.ContentFactory is null)
        {
            operation.SetResolvedContent(request.Content);
        }
        else if (Dispatcher.UIThread.CheckAccess())
        {
            try
            {
                operation.SetResolvedContent(request.ContentFactory(operation));
            }
            catch (Exception exception)
            {
                return Task.FromException<DrawerResult>(exception);
            }
        }

        lock (_syncRoot)
        {
            var state = GetOrCreateState(request.HostId);
            state.Queue.Enqueue(operation);
        }

        operation.RegisterCancellation(this);
        ScheduleNext(request.HostId);
        return operation.Completion.Task;
    }

    /// <summary>Applies service-level default options to an incoming drawer request.</summary>
    protected virtual DrawerRequest ApplyOptions(DrawerRequest request)
    {
        if (_options is null)
        {
            return request;
        }

        return new DrawerRequest(request.Content)
        {
            ContentFactory = request.ContentFactory,
            HostId = request.HostId,
            Placement = request.Placement ?? _options.DefaultPlacement,
            DisplayMode = request.DisplayMode ?? _options.DefaultDisplayMode,
            Size = request.Size ?? _options.DefaultSize,
            IsLightDismissEnabled = request.IsLightDismissEnabled ?? _options.DefaultLightDismiss,
            IsEscapeKeyEnabled = request.IsEscapeKeyEnabled ?? _options.DefaultEscapeKey,
            IsOverlayVisible = request.IsOverlayVisible ?? _options.DefaultOverlayVisible,
            IsAnimationEnabled = request.IsAnimationEnabled ?? _options.DefaultAnimationEnabled,
            PaneAnimationDuration = request.PaneAnimationDuration ?? _options.DefaultPaneAnimationDuration,
            OverlayAnimationDuration = request.OverlayAnimationDuration ?? _options.DefaultOverlayAnimationDuration,
            Tag = request.Tag,
        };
    }

    /// <inheritdoc />
    public virtual bool Close(string hostId = DrawerHostIds.DefaultId, object? result = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostId);

        DrawerOperation? operation;
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(hostId, out var state) || state.Active is null || state.Host is null)
            {
                return false;
            }

            operation = state.Active;
        }

        return Close(operation, DrawerCloseReason.Programmatic, result);
    }

    /// <inheritdoc />
    public virtual void Attach(IDrawerHost host, string hostId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostId);

        lock (_syncRoot)
        {
            var state = GetOrCreateState(hostId);
            if (state.Host is not null && !ReferenceEquals(state.Host, host))
            {
                throw new InvalidOperationException($"A Drawer with HostId '{hostId}' is already attached.");
            }

            state.Host = host;
        }

        ScheduleNext(hostId);
    }

    /// <inheritdoc />
    public virtual void Detach(IDrawerHost host, string hostId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostId);

        List<DrawerOperation>? detached = null;
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(hostId, out var state) || !ReferenceEquals(state.Host, host))
            {
                return;
            }

            state.Host = null;
            detached = [];
            if (state.Active is not null)
            {
                detached.Add(state.Active);
            }

            while (state.Queue.Count > 0)
            {
                detached.Add(state.Queue.Dequeue());
            }

            state.Active = null;
            if (state.Active is null && state.Queue.Count == 0)
            {
                _hosts.Remove(hostId);
            }
        }

        foreach (DrawerOperation operation in detached)
        {
            operation.Complete(new DrawerResult(null, DrawerCloseReason.HostDetached));
        }
    }

    /// <inheritdoc />
    public virtual void Complete(IDrawerHost host, string hostId, object? result, DrawerCloseReason reason)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostId);

        DrawerOperation? operation;
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(hostId, out var state) || !ReferenceEquals(state.Host, host))
            {
                return;
            }

            operation = state.Active;
            state.Active = null;
        }

        operation?.Complete(new DrawerResult(result, reason));
        ScheduleNext(hostId);
    }

    /// <summary>Posts a host interaction callback to the UI thread.</summary>
    protected virtual void PostToUI(Action action) => Dispatcher.UIThread.Post(action);

    /// <summary>Invokes presentation on the resolved visual host.</summary>
    protected virtual void PresentOnHost(IDrawerHost host, DrawerRequest request, object? content) =>
        host.Present(request, content);

    /// <summary>Invokes close on the resolved visual host.</summary>
    protected virtual bool CloseOnHost(IDrawerHost host, DrawerCloseReason reason, object? result) =>
        host.TryClose(reason, result);

    private void Cancel(DrawerOperation operation)
    {
        IDrawerHost? host = null;
        var removed = false;
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(operation.Request.HostId, out var state))
            {
                return;
            }

            if (ReferenceEquals(state.Active, operation))
            {
                host = state.Host;
            }
            else
            {
                removed = RemoveFromQueue(state.Queue, operation);
                if (removed && state.Host is null && state.Active is null && state.Queue.Count == 0)
                {
                    _hosts.Remove(operation.Request.HostId);
                }
            }
        }

        if (removed)
        {
            operation.Complete(new DrawerResult(null, DrawerCloseReason.Canceled));
        }
        else if (host is not null)
        {
            PostToUI(() => CancelActive(operation, host));
        }
    }

    private void ScheduleNext(string hostId) => PostToUI(() => PresentNext(hostId));

    private void PresentNext(string hostId)
    {
        IDrawerHost? host;
        DrawerOperation? operation;
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(hostId, out var state) || state.Host is null || state.Active is not null)
            {
                return;
            }

            do
            {
                operation = state.Queue.Count > 0 ? state.Queue.Dequeue() : null;
            }
            while (operation is not null && operation.IsCompleted);

            if (operation is null)
            {
                return;
            }

            state.Active = operation;
            host = state.Host;
        }

        if (!operation.IsContentResolved)
        {
            try
            {
                operation.EnsureContentResolved();
            }
            catch (Exception exception)
            {
                FailActiveOperation(operation, host, exception);
                return;
            }
        }

        PresentOnHost(host, operation.Request, operation.Content);
    }

    private void FailActiveOperation(DrawerOperation operation, IDrawerHost host, Exception exception)
    {
        bool cleared = false;
        lock (_syncRoot)
        {
            if (_hosts.TryGetValue(operation.Request.HostId, out var state) &&
                ReferenceEquals(state.Host, host) &&
                ReferenceEquals(state.Active, operation))
            {
                state.Active = null;
                cleared = true;
            }
        }

        operation.Fail(exception);
        if (cleared)
        {
            ScheduleNext(operation.Request.HostId);
        }
    }

    private bool Close(DrawerOperation operation, DrawerCloseReason reason, object? result)
    {
        IDrawerHost? host = null;
        var removed = false;
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(operation.Request.HostId, out var state) || operation.IsCompleted)
            {
                return false;
            }

            if (ReferenceEquals(state.Active, operation))
            {
                host = state.Host;
            }
            else
            {
                removed = RemoveFromQueue(state.Queue, operation);
                if (removed && state.Host is null && state.Active is null && state.Queue.Count == 0)
                {
                    _hosts.Remove(operation.Request.HostId);
                }
            }
        }

        if (removed)
        {
            operation.Complete(new DrawerResult(result, reason));
            return true;
        }

        if (host is null)
        {
            return false;
        }

        PostToUI(() => CloseActive(operation, host, reason, result));
        return true;
    }

    private void CloseActive(DrawerOperation operation, IDrawerHost host, DrawerCloseReason reason, object? result)
    {
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(operation.Request.HostId, out var state) ||
                !ReferenceEquals(state.Active, operation) ||
                !ReferenceEquals(state.Host, host))
            {
                return;
            }
        }

        CloseOnHost(host, reason, result);
    }

    private void CancelActive(DrawerOperation operation, IDrawerHost host)
    {
        lock (_syncRoot)
        {
            if (!_hosts.TryGetValue(operation.Request.HostId, out var state) ||
                !ReferenceEquals(state.Active, operation) ||
                !ReferenceEquals(state.Host, host))
            {
                return;
            }
        }

        if (!CloseOnHost(host, DrawerCloseReason.Canceled, null))
        {
            CompleteIfActive(operation, host, DrawerCloseReason.Canceled);
        }
    }

    private void CompleteIfActive(DrawerOperation operation, IDrawerHost host, DrawerCloseReason reason)
    {
        bool completed = false;
        lock (_syncRoot)
        {
            if (_hosts.TryGetValue(operation.Request.HostId, out var state) &&
                ReferenceEquals(state.Host, host) &&
                ReferenceEquals(state.Active, operation))
            {
                state.Active = null;
                completed = true;
            }
        }

        if (completed)
        {
            operation.Complete(new DrawerResult(null, reason));
            ScheduleNext(operation.Request.HostId);
        }
    }

    private HostState GetOrCreateState(string hostId)
    {
        if (!_hosts.TryGetValue(hostId, out var state))
        {
            state = new HostState();
            _hosts.Add(hostId, state);
        }

        return state;
    }

    private static bool RemoveFromQueue(Queue<DrawerOperation> queue, DrawerOperation target)
    {
        var removed = false;
        var count = queue.Count;
        for (var i = 0; i < count; i++)
        {
            var item = queue.Dequeue();
            if (ReferenceEquals(item, target))
            {
                removed = true;
            }
            else
            {
                queue.Enqueue(item);
            }
        }

        return removed;
    }

    private sealed class HostState
    {
        public IDrawerHost? Host { get; set; }

        public DrawerOperation? Active { get; set; }

        public Queue<DrawerOperation> Queue { get; } = new();
    }

    private sealed class DrawerOperation : IDrawerSession
    {
        private readonly DrawerService _owner;
        private readonly object _registrationLock = new();
        private CancellationTokenRegistration _registration;
        private int _isCompleted;
        private bool _isContentResolved;

        public DrawerOperation(DrawerService owner, DrawerRequest request, CancellationToken cancellationToken)
        {
            _owner = owner;
            Request = request;
            CancellationToken = cancellationToken;
        }

        public DrawerRequest Request { get; }

        public CancellationToken CancellationToken { get; }

        public object? Content { get; private set; }

        public bool IsContentResolved => _isContentResolved;

        public TaskCompletionSource<DrawerResult> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsCompleted => Volatile.Read(ref _isCompleted) != 0;

        public bool IsClosed => IsCompleted;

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

            Content = Request.ContentFactory?.Invoke(this) ?? Request.Content;
            _isContentResolved = true;
        }

        public bool Close(object? result = null) =>
            _owner.Close(this, DrawerCloseReason.Programmatic, result);

        public bool Cancel() =>
            _owner.Close(this, DrawerCloseReason.Canceled, null);

        public void RegisterCancellation(DrawerService owner)
        {
            if (!CancellationToken.CanBeCanceled || IsCompleted)
            {
                return;
            }

            CancellationTokenRegistration registration = CancellationToken.Register(() => owner.Cancel(this));
            bool shouldDispose;
            lock (_registrationLock)
            {
                if (IsCompleted)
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

        public void Complete(DrawerResult result)
        {
            if (Interlocked.Exchange(ref _isCompleted, 1) != 0)
            {
                return;
            }

            DisposeRegistration();
            Completion.TrySetResult(result);
        }

        public void Fail(Exception exception)
        {
            if (Interlocked.Exchange(ref _isCompleted, 1) != 0)
            {
                return;
            }

            DisposeRegistration();
            Completion.TrySetException(exception);
        }

        private void DisposeRegistration()
        {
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
