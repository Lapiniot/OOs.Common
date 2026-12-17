using ASL = OOs.Threading.AsyncSemaphoreLight;

namespace OOs.Common.Threading.Tests.AsyncSemaphoreLight;

[TestClass]
public class AsyncSemaphoreLightTryReleaseShould
{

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
    public void NotThrow_NotChangeWaiterValueTaskState_WhenCalledAfterCancellationRequested()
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