using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class MutatorMutexTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CoroutineCancellation_PreservesStatusExceptionAndToken(bool asynchronous)
    {
        var mutex = new MutatorMutex();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var expected = new OperationCanceledException("mutation cancellation detail", cancellation.Token);
        var task = mutex.MutateAsync<int>(_ => asynchronous ? ThrowAsync() : throw expected);

        async Task<int> ThrowAsync()
        {
            await Task.Yield();
            throw expected;
        }

        var actual = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(task.IsCanceled);
        Assert.Same(expected, actual);
        Assert.Equal(cancellation.Token, actual.CancellationToken);
        Assert.Null(mutex.CurrentCompletion);
        Assert.Equal(42, await mutex.MutateAsync(_ => Task.FromResult(42)));
    }

    [Theory]
    [InlineData(MutatePriority.Default, 2)]
    [InlineData(MutatePriority.UserInput, 3)]
    [InlineData(MutatePriority.PreventUserInput, 3)]
    public async Task CancellationCallback_CompetesWithThePublishedReplacement(MutatePriority priority, int winner)
    {
        var mutex = new MutatorMutex();
        var cleanup = new TaskCompletionSource<int>();
        var ran = new List<int>();
        Task? seen = null;
        Task<int>? third = null;
        var first = mutex.MutateAsync(async token =>
        {
            using var registration = token.Register(() =>
            {
                seen = mutex.CurrentCompletion;
                third = Request(3, priority);
            });
            return await cleanup.Task;
        });

        var second = Request(2, MutatePriority.UserInput);
        var current = mutex.CurrentCompletion;
        Assert.Empty(ran);
        cleanup.SetResult(1);
        Assert.Equal(1, await first);
        Assert.Equal(winner == 2 ? 2 : -2, await second);
        Assert.Equal(winner == 3 ? 3 : -3, await third!);
        Assert.Same(second, seen);
        Assert.Same(winner == 2 ? second : third, current);
        Assert.Equal([winner], ran);
        Assert.Null(mutex.CurrentCompletion);

        Task<int> Request(int id, MutatePriority requestPriority) => mutex.MutateAsync(_ =>
        {
            ran.Add(id);
            return Task.FromResult(id);
        }, requestPriority, interruptedResult: () => -id);
    }

    [Fact]
    public async Task CurrentCompletion_IsAvailableFromSynchronousBodyAndBeforeFirstAwait()
    {
        var mutex = new MutatorMutex();
        Task? seen = null;
        var task = mutex.MutateAsync(_ =>
        {
            seen = mutex.CurrentCompletion;
            return Task.FromResult(42);
        });

        Assert.Equal(42, await task);
        Assert.Same(task, seen);
        Assert.Null(mutex.CurrentCompletion);
    }

    [Fact]
    public async Task CancelCurrent_AllowsAMonitorOnAnotherThreadToObserveTheOwner()
    {
        var mutex = new MutatorMutex();
        var cleanup = new TaskCompletionSource<int>();
        Task? seen = null;
        var observer = new Thread(() => seen = mutex.CurrentCompletion);
        var joined = false;
        var task = mutex.MutateAsync(async token =>
        {
            using var registration = token.Register(() =>
            {
                observer.Start();
                joined = observer.Join(TimeSpan.FromSeconds(2));
            });
            return await cleanup.Task;
        });
        mutex.CancelCurrent();
        cleanup.SetResult(1);
        observer.Join();

        Assert.Equal(1, await task);
        Assert.True(joined);
        Assert.Same(task, seen);
    }

    [Fact]
    public async Task CanceledWaiter_KeepsTheUnwindingWriterObservableAndCannotUnblockANewWriter()
    {
        var mutex = new MutatorMutex();
        var cleanup = new TaskCompletionSource<int>();
        var writer = mutex.MutateAsync(_ => cleanup.Task);
        using var stop = new CancellationTokenSource();
        var waiting = mutex.MutateAsync(_ => Task.FromResult(2), cancellationToken: stop.Token,
            interruptedResult: () => -2);
        Assert.Same(waiting, mutex.CurrentCompletion);
        stop.Cancel();
        Assert.Equal(-2, await waiting);
        var unwinding = mutex.CurrentCompletion;
        var next = mutex.MutateAsync(_ => Task.FromResult(3));
        Assert.False(next.IsCompleted);
        cleanup.SetResult(1);
        Assert.Equal(1, await writer);
        Assert.Equal(3, await next);
        Assert.Same(writer, unwinding);
        Assert.Null(mutex.CurrentCompletion);
    }

    [Fact]
    public async Task ThrowingCancellationRegistration_DoesNotLeaveAStaleOwnerOrBypassCleanup()
    {
        var mutex = new MutatorMutex();
        var cleanup = new TaskCompletionSource<int>();
        var failure = new InvalidOperationException();
        Task? replacement = null;
        var first = mutex.MutateAsync(async token =>
        {
            using var registration = token.Register(() =>
            {
                replacement = mutex.CurrentCompletion;
                throw failure;
            });
            return await cleanup.Task;
        });

        var error = Assert.Throws<AggregateException>(() =>
        {
            _ = mutex.MutateAsync(_ => Task.FromResult(2), MutatePriority.PreventUserInput);
        });
        Assert.Same(failure, Assert.Single(error.InnerExceptions));
        Assert.Same(error, await Assert.ThrowsAsync<AggregateException>(() => replacement!));
        var next = mutex.MutateAsync(_ => Task.FromResult(3));
        Assert.False(next.IsCompleted);
        cleanup.SetResult(1);
        Assert.Equal(1, await first);
        Assert.Equal(3, await next);
        Assert.Null(mutex.CurrentCompletion);
    }

    [Fact]
    public async Task EqualPriority_InterruptsCurrentMutation()
    {
        var mutex = new MutatorMutex();
        var firstStarted = new TaskCompletionSource();
        var neverComplete = new TaskCompletionSource();

        var first = mutex.MutateAsync(async ct =>
        {
            firstStarted.SetResult();
            await neverComplete.Task.WaitAsync(ct);
            return 1;
        });
        await firstStarted.Task;

        var second = mutex.MutateAsync(ct => Task.FromResult(2));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.Equal(2, await second);
    }

    [Fact]
    public async Task NewMutation_StartsOnlyAfterPreviousCleanup()
    {
        var mutex = new MutatorMutex();
        var firstStarted = new TaskCompletionSource();
        var neverComplete = new TaskCompletionSource();
        var cleanupDone = false;

        var first = mutex.MutateAsync(async ct =>
        {
            firstStarted.SetResult();
            try
            {
                await neverComplete.Task.WaitAsync(ct);
                return 0;
            }
            finally
            {
                cleanupDone = true;
            }
        });
        await firstStarted.Task;

        var second = mutex.MutateAsync(ct =>
        {
            Assert.True(cleanupDone, "New mutation must not start before the interrupted one's cleanup.");
            return Task.FromResult(1);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        await second;
    }

    [Fact]
    public async Task LowerPriority_IsRejectedWithoutRunning()
    {
        var mutex = new MutatorMutex();
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();

        var first = mutex.MutateAsync(async ct =>
        {
            started.SetResult();
            await release.Task;
            return 1;
        }, MutatePriority.UserInput);
        await started.Task;

        var bodyRan = false;
        var rejected = mutex.MutateAsync(ct =>
        {
            bodyRan = true;
            return Task.FromResult(2);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => rejected);
        Assert.False(bodyRan);

        release.SetResult();
        Assert.Equal(1, await first);
    }

    [Fact]
    public async Task CancelCurrent_CancelsRunningMutation()
    {
        var mutex = new MutatorMutex();
        var started = new TaskCompletionSource();

        var task = mutex.MutateAsync(async ct =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return 1;
        });
        await started.Task;

        mutex.CancelCurrent();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Null(mutex.CurrentCompletion);
    }

    [Theory]
    [InlineData(MutatePriority.Default)]
    [InlineData(MutatePriority.UserInput)]
    [InlineData(MutatePriority.PreventUserInput)]
    public async Task CancellationListenerCompetesWithTheIncomingPriority(MutatePriority listenerPriority)
    {
        var mutex = new MutatorMutex();
        var cleanup = new TaskCompletionSource();
        var ran = new List<string>();
        Task<string>? listener = null;

        Task<string> Request(string name, MutatePriority priority) =>
            mutex.MutateAsync(_ =>
            {
                ran.Add(name);
                return Task.FromResult(name);
            }, priority, interruptedResult: () => "interrupted");

        var first = mutex.MutateAsync(async token =>
        {
            using var registration = token.Register(() => listener = Request("listener", listenerPriority));
            await cleanup.Task;
            token.ThrowIfCancellationRequested();
            return 1;
        });
        var incoming = Request("incoming", MutatePriority.UserInput);
        Assert.NotNull(listener);
        Assert.Empty(ran);
        cleanup.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);

        var listenerWins = listenerPriority >= MutatePriority.UserInput;
        Assert.Equal(listenerWins ? "listener" : "interrupted", await listener);
        Assert.Equal(listenerWins ? "interrupted" : "incoming", await incoming);
        Assert.Equal(listenerWins ? "listener" : "incoming", Assert.Single(ran));
        Assert.Null(mutex.CurrentCompletion);
    }

    [Fact]
    public async Task StopFromCancellationListenerAlsoStopsTheIncomingMutation()
    {
        var mutex = new MutatorMutex();
        var cleanup = new TaskCompletionSource();
        var first = mutex.MutateAsync(async token =>
        {
            using var registration = token.Register(mutex.CancelCurrent);
            await cleanup.Task;
            token.ThrowIfCancellationRequested();
            return 1;
        });

        var incoming = mutex.MutateAsync(_ => Task.FromResult(2));
        cleanup.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => incoming);
        Assert.Null(mutex.CurrentCompletion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ThrowingCancellationListenerRetiresOnlyTheFailedRequest(bool replace)
    {
        var mutex = new MutatorMutex();
        var cleanup = new TaskCompletionSource();
        var error = new InvalidOperationException("Cancellation listener failed");
        Task<int>? replacement = null;
        var first = mutex.MutateAsync(async token =>
        {
            using var registration = token.Register(() =>
            {
                if (replace)
                {
                    replacement = mutex.MutateAsync(_ => Task.FromResult(3), MutatePriority.UserInput);
                }
                throw error;
            });
            await cleanup.Task;
            token.ThrowIfCancellationRequested();
            return 1;
        });

        var failure = await Assert.ThrowsAsync<AggregateException>(() =>
            mutex.MutateAsync(_ => Task.FromResult(2), MutatePriority.UserInput));
        Assert.Same(error, Assert.Single(failure.InnerExceptions));
        var lowPriority = mutex.MutateAsync(_ => Task.FromResult(4));
        cleanup.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        if (replace)
        {
            Assert.NotNull(replacement);
            Assert.Equal(3, await replacement);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lowPriority);
        }
        else
        {
            Assert.Equal(4, await lowPriority);
        }
        Assert.Null(mutex.CurrentCompletion);
    }

    [Fact]
    public async Task CallerToken_CancelsMutation()
    {
        var mutex = new MutatorMutex();
        var started = new TaskCompletionSource();
        using var cts = new CancellationTokenSource();

        var task = mutex.MutateAsync(async ct =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return 1;
        }, cancellationToken: cts.Token);
        await started.Task;

        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }
}
