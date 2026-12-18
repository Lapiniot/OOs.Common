using ASL = OOs.Threading.AsyncSemaphoreLight;

namespace OOs.Common.Threading.Tests.AsyncSemaphoreLight;

[TestClass]
public class AsyncSemaphoreLightTryReleaseShould
{
    public TestContext TestContext { get; set; }

    [TestMethod]
    public void ReturnTrue_IncrementCurrentCount_WhenCurrentCountIsGreaterThanZero()
    {
        var semaphore = new ASL(1, 2);

        var actual = semaphore.TryRelease();

        Assert.IsTrue(actual);
        Assert.AreEqual(2, semaphore.CurrentCount);
    }

    [TestMethod]
    public void ReturnTrue_IncrementCurrentCount_WhenCurrentCountIsZeroAndNoPendingWaiter()
    {
        var semaphore = new ASL(0, 2);

        var actual = semaphore.TryRelease();

        Assert.IsTrue(actual);
        Assert.AreEqual(1, semaphore.CurrentCount);
    }

    [TestMethod]
    public void ReturnTrue_NotIncrementCurrentCount_UnblockWaiter_WhenCurrentCountIsZeroAndWaiting()
    {
        var semaphore = new ASL(0, 2);
        var vt = semaphore.WaitAsync(default);

        Assert.IsFalse(vt.IsCompleted);

        var actual = semaphore.TryRelease();

        Assert.IsTrue(actual);
        Assert.AreEqual(0, semaphore.CurrentCount);
        Assert.IsTrue(vt.IsCompletedSuccessfully);
    }

    [TestMethod]
    [Description("""
    Verifies that the cancellation token registration is disposed 
    when a released wait is properly awaited, so cancellation token 
    is not erroneously associated with subsequent WaitAsync calls.
    """)]
    public async Task DisposeCancellationRegistration_WhenReleasedWaitIsAwaited()
    {
        using var cts = new CancellationTokenSource();
        var semaphore = new ASL(0, 1);
        var releasedWait = semaphore.WaitAsync(cts.Token);

        semaphore.Release();
        await releasedWait;

        var nextWait = semaphore.WaitAsync(default);
        cts.Cancel();

        Assert.IsFalse(nextWait.IsCompleted);

        semaphore.Release();
        await nextWait;
    }

    [TestMethod]
    public void ReturnFalse_NotIncrementCurrentCount_WhenCurrentCountIsEqualToMaxCount()
    {
        var semaphore = new ASL(2, 2);

        var actual = semaphore.TryRelease();

        Assert.IsFalse(actual);
        Assert.AreEqual(2, semaphore.CurrentCount);
    }

    [TestMethod]
    public void IncrementCountWithoutChangingWaiterState_WhenCalledAfterCancellationRequested()
    {
        using var cts = new CancellationTokenSource();
        var semaphore = new ASL(0, 1);
        var vt = semaphore.WaitAsync(cts.Token);

        Assert.IsFalse(vt.IsCompleted);

        cts.Cancel();
        semaphore.TryRelease();

        Assert.IsTrue(vt.IsCanceled);
        Assert.AreEqual(1, semaphore.CurrentCount);
    }

    [TestMethod]
    [Description("""
    Verifies that a release which wins before cancellation is requested completes
    the pending wait successfully and does not increment the semaphore count.
    """)]
    public void CompleteSuccessfully_NotIncrementCurrentCount_WhenReleasePrecedesCancellation()
    {
        using var cts = new CancellationTokenSource();
        var semaphore = new ASL(0, 1);
        var vt = semaphore.WaitAsync(cts.Token);

        semaphore.TryRelease();
        cts.Cancel();

        Assert.IsTrue(vt.IsCompletedSuccessfully);
        Assert.AreEqual(0, semaphore.CurrentCount);
    }

    [TestMethod]
    [Description("""
    Stress-tests the release/cancellation race from both threads. Verifies that
    the pending wait completes exactly once by either success or cancellation
    and that the semaphore count remains consistent after the race.
    """)]
    [Timeout(5000, CooperativeCancellation = true)]
    public void CompleteExactlyOnceAndPreserveCount_WhenReleaseAndCancellationRace()
    {
        const int iterations = 250;
        ParallelOptions parallelOptions = new() { CancellationToken = TestContext.CancellationToken };
        Parallel.For(0, iterations, parallelOptions, _ =>
        {
            using var cts = new CancellationTokenSource();
            var semaphore = new ASL(0, 1);
            var wait = semaphore.WaitAsync(cts.Token);

            Parallel.Invoke(parallelOptions,
                cts.Cancel,
                semaphore.Release);

            Assert.IsTrue(wait.IsCompletedSuccessfully || wait.IsCanceled);

            if (wait.IsCompletedSuccessfully)
            {
                Assert.AreEqual(0, semaphore.CurrentCount);
                wait.GetAwaiter().GetResult();
            }
            else
            {
                Assert.AreEqual(1, semaphore.CurrentCount);
                Assert.ThrowsExactly<OperationCanceledException>(() =>
                    wait.GetAwaiter().GetResult());
            }
        });
    }

    [TestMethod]
    [Description("""
    Verifies cancellation remains usable with synchronous continuations.
    A canceled wait must release the cancellation registration and reset the
    wait state so the semaphore can accept and release a subsequent wait.
    """)]
    [Timeout(5000, CooperativeCancellation = true)]
    public async Task AllowReuse_WhenCanceledWaitHasSynchronousContinuation()
    {
        using var cts = new CancellationTokenSource();
        var semaphore = new ASL(0, 1, runContinuationsAsynchronously: false);
        var wait = semaphore.WaitAsync(cts.Token);

        cts.Cancel();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => wait.AsTask())
            .WaitAsync(TestContext.CancellationToken);

        var nextWait = semaphore.WaitAsync(default);
        Assert.IsFalse(nextWait.IsCompleted);

        semaphore.Release();
        await nextWait;
    }

    [TestMethod]
    [Description("""
    Verifies that currentCount + 1 is checked against maxCount limit in a proper way, 
    that prevents detection failure due to the integer math overflow issues,
    when currentCount == int.MaxValue for example.
    """)]
    public void ReturnFalse_CheckCurrentCountIncrementValidationWillNotFailDueToIntegerOverflow()
    {
        // Arrange instance in a way it is full, so CurrentCount == int.MaxValue
        var semaphore = new ASL(int.MaxValue - 1, int.MaxValue);
        semaphore.TryRelease();

        // Act: try to increment CurrentCount by 1 when it is already int.MaxValue
        var actual = semaphore.TryRelease();

        // Assert
        Assert.IsFalse(actual);
        Assert.AreEqual(int.MaxValue, semaphore.CurrentCount);
    }
}