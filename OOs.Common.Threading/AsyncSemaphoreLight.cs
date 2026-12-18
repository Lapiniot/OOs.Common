using System.Runtime.ExceptionServices;
using System.Threading.Tasks.Sources;

namespace OOs.Threading;

/// <summary>
/// Provides simplified semaphore with asynchronous waiting behavior. This implementation is only suitable for use-cases with a single 
/// consumer calling <see cref="WaitAsync(CancellationToken)"/>. At the same time any arbitrary thread may call <see cref="Release"/> or 
/// <see cref="TryRelease"/> to increment semaphore counter and potentially unblock pending waiter.
/// </summary>
/// <remarks>
/// Do not use this implementation for other scenarious where concurrent calls to <see cref="WaitAsync(CancellationToken)"/> are potentially possible.
/// </remarks>
public sealed class AsyncSemaphoreLight : IValueTaskSource
{
    private enum State { Reset, Waiting, Released, Canceled }

    private readonly int maxCount;
    private readonly Lock syncLock;
    private int currentCount;
    private ManualResetValueTaskSourceCore<bool> mrvtsc;
    private CancellationTokenRegistration ctr;
    private State state;

    public AsyncSemaphoreLight(int initialCount, int maxCount = int.MaxValue, bool runContinuationsAsynchronously = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
        ArgumentOutOfRangeException.ThrowIfNegative(initialCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(initialCount, maxCount);

        this.maxCount = maxCount;
        currentCount = initialCount;
        mrvtsc = new() { RunContinuationsAsynchronously = runContinuationsAsynchronously };
        syncLock = new();
    }

    public int CurrentCount => Volatile.Read(ref currentCount);

    public int MaxCount => maxCount;

    #region IValueTaskSource implementation

    void IValueTaskSource.GetResult(short token)
    {
        // We should dispose the cancellation token registration outside of the lock
        // to avoid potential dead-locks. We can do it safely here as soon as there shouldn't 
        // be any concurrent accesses to the registration state according to our usage rules.
        ctr.Dispose();

        lock (syncLock)
        {
            try
            {
                mrvtsc.GetResult(token);
            }
            finally
            {
                mrvtsc.Reset();
                ctr = default;
                state = State.Reset;
            }
        }
    }

    ValueTaskSourceStatus IValueTaskSource.GetStatus(short token) => mrvtsc.GetStatus(token);

    void IValueTaskSource.OnCompleted(Action<object?> continuation,
        object? state, short token, ValueTaskSourceOnCompletedFlags flags) =>
        mrvtsc.OnCompleted(continuation, state, token, flags);

    #endregion

    public bool TryRelease()
    {
        lock (syncLock)
        {
            var current = currentCount;

            if (current >= maxCount)
            {
                return false;
            }

            if (state != State.Waiting)
            {
                currentCount++;
                return true;
            }

            state = State.Released;
        }

        mrvtsc.SetResult(true);
        return true;
    }

    public void Release()
    {
        if (!TryRelease())
        {
            ThrowHelper.ThrowSemaphoreFull();
        }
    }

    private void Cancel(CancellationToken cancellationToken)
    {
        lock (syncLock)
        {
            if (state != State.Waiting)
            {
                return;
            }

            state = State.Canceled;
        }

        mrvtsc.SetException(ExceptionDispatchInfo.SetCurrentStackTrace(new OperationCanceledException(cancellationToken)));
    }

    public ValueTask WaitAsync(CancellationToken cancellationToken)
    {
        lock (syncLock)
        {
            // Special guard to protect from the unintended usages 
            // where more than one wait is pending at a time.
            if (state != State.Reset)
            {
                ThrowHelper.ThrowInvalidState("waiting");
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return ValueTask.FromCanceled(cancellationToken);
            }

            if (currentCount > 0)
            {
                currentCount--;
                return ValueTask.CompletedTask;
            }

            state = State.Waiting;

            if (cancellationToken.CanBeCanceled)
            {
                ctr = cancellationToken.UnsafeRegister(CancelCallback, this);
            }

            return new ValueTask(this, mrvtsc.Version);
        }

        static void CancelCallback(object? state, CancellationToken token) =>
            ((AsyncSemaphoreLight)state!).Cancel(token);
    }
}