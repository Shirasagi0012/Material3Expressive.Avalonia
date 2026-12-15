namespace ComposeAnimation.Runtime;

/// <summary>Priority used to arbitrate long-running mutations.</summary>
public enum MutatePriority
{
    Default,
    UserInput,
    PreventUserInput,
}

/// <summary>
/// Serializes long-running mutations, adapted from AndroidX InternalMutatorMutex (Apache-2.0).
/// An equal or higher priority mutation interrupts the current one; a lower priority mutation is
/// rejected instead of being queued. The new mutation does not start until the interrupted one
/// has fully unwound, including its cancellation cleanup.
/// </summary>
public sealed class MutatorMutex
{
    // Only the latest accepted request may enter. The previous body can still be unwinding.
    private readonly Lock _gate = new();
    private Current? _current;
    private Current? _writer;

    // User converters and specs can stop or replace a run during preparation.
    // A rejected lower-priority request does not invalidate that preparation.
    internal long Revision { get; private set; }

    private sealed class Current(MutatePriority priority, CancellationToken token, Task completion, bool waiting)
    {
        public MutatePriority Priority { get; } = priority;
        public Task Completion { get; } = completion;
        public TaskCompletionSource? Ready { get; } = waiting ? new() : null;
        private readonly CancellationTokenSource _cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        public CancellationToken Token => _cancellation.Token;

        // Completion can race with or run synchronously inside Cancel. Reserve under _gate
        // while this request is still published, then call user registrations outside it.
        private int _references = 1;
        public void ReserveCancellation() => Interlocked.Increment(ref _references);
        public void Cancel()
        {
            try { _cancellation.Cancel(); }
            finally { Release(); }
        }

        public void Release()
        {
            if (Interlocked.Decrement(ref _references) == 0) _cancellation.Dispose();
        }
    }

    /// <summary>
    /// Completion task of the latest accepted request, or of the previous writer if a waiting
    /// request stopped while it was still unwinding. Null when idle. Capture this before
    /// calling <see cref="CancelCurrent"/> to observe the selected operation's cleanup.
    /// </summary>
    public Task? CurrentCompletion
    {
        get
        {
            lock (_gate)
                return (_current ?? _writer)?.Completion;
        }
    }

    /// <summary>Cancels the mutation currently in flight, if any, without waiting for it.</summary>
    public void CancelCurrent()
    {
        Current? request;
        lock (_gate)
        {
            ++Revision;
            request = _current ?? _writer;
            request?.ReserveCancellation();
        }
        request?.Cancel();
    }

    /// <summary>Runs a mutation with exclusive access, subject to its priority.</summary>
    /// <param name="mutation">
    /// The operation to run. It must observe the supplied cancellation token so that an interrupting
    /// mutation can start after this operation and its cleanup have finished.
    /// </param>
    /// <param name="priority">Priority relative to the current mutation.</param>
    /// <param name="cancellationToken">Token used to cancel the requested mutation.</param>
    /// <param name="interruptedResult">Optional result for priority rejection or cancellation before
    /// entering the body. The body must also return its stop status. Without this factory, generic
    /// coroutine callers retain task cancellation semantics. Faults are never converted to a result.</param>
    /// <returns>
    /// The operation's result, or the interrupted result when supplied; real faults propagate.
    /// </returns>
    /// <typeparam name="TResult">The result returned by the mutation.</typeparam>
    public Task<TResult> MutateAsync<TResult>(
        Func<CancellationToken, Task<TResult>> mutation,
        MutatePriority priority = MutatePriority.Default,
        CancellationToken cancellationToken = default,
        Func<TResult>? interruptedResult = null)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        Current? previous;
        Current? current = null;
        var completion = new TaskCompletionSource<TResult>();
        lock (_gate)
        {
            previous = _current;
            if (previous is null || priority >= previous.Priority)
            {
                current = new Current(priority, cancellationToken, completion.Task, _writer is not null);
                // As in InternalMutatorMutex.tryMutateOrCancel, publish before canceling.
                // A cancellation handler may immediately compete for this very mutex.
                _current = current;
                ++Revision;
                previous?.ReserveCancellation();
            }
        }

        if (current is null)
        {
            if (interruptedResult is null) completion.SetCanceled(new CancellationToken(true));
            else completion.SetResult(interruptedResult());
            return completion.Task;
        }

        try { previous?.Cancel(); }
        catch (Exception error)
        {
            Finish(current, entered: false);
            completion.SetException(error);
            _ = completion.Task.Exception; // propagated synchronously to the invoking caller
            throw;
        }

        _ = Execute();
        return completion.Task;

        async Task Execute()
        {
            var token = current.Token;
            Task<TResult>? operation = null;
            Exception? failure = null;
            var entered = false;
            try
            {
                if (current.Ready is { } ready && !ready.Task.IsCompleted)
                {
                    using var registration = token.UnsafeRegister(static state =>
                        ((TaskCompletionSource)state!).TrySetResult(), ready);
                    await ready.Task.ConfigureAwait(true);
                }

                lock (_gate)
                {
                    // Another request can take over between the wakeup and this continuation.
                    if (ReferenceEquals(current, _current) && !token.IsCancellationRequested)
                    {
                        _writer = current;
                        entered = true;
                    }
                }

                if (entered)
                {
                    operation = interruptedResult is null ? RunCoroutine(token) : mutation(token);
                    await ((Task)operation).ConfigureAwait(
                        ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
                }
            }
            catch (Exception error) { failure = error; }
            finally { Finish(current, entered); }

            if (failure is not null) completion.SetException(failure);
            else if (operation is null)
            {
                if (interruptedResult is null) completion.SetCanceled(token);
                else
                {
                    try { completion.SetResult(interruptedResult()); }
                    catch (Exception error) { completion.SetException(error); }
                }
            }
            else if (interruptedResult is not null && operation.IsCanceled)
            {
                // Explicit stops are results. An unrelated cancellation thrown by an async
                // body must stay a failure, even though its Task has canceled status.
                try { operation.GetAwaiter().GetResult(); }
                catch (Exception error) { completion.SetException(error); }
            }
            else completion.SetFromTask(operation);
        }

        // Ordinary callers keep the original cancellation exception, token and task status
        // even if the body throws synchronously, before returning a Task.
        async Task<TResult> RunCoroutine(CancellationToken token) => await mutation(token).ConfigureAwait(true);
    }

    private void Finish(Current current, bool entered)
    {
        TaskCompletionSource? wake = null;
        lock (_gate)
        {
            if (ReferenceEquals(current, _current)) _current = null;
            if (entered)
            {
                _writer = null;
                wake = _current?.Ready;
            }
        }
        current.Release();
        wake?.TrySetResult();
    }
}
