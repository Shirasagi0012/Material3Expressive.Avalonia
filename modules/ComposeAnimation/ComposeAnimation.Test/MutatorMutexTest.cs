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
