namespace Ultron.Core.Execution;

/// <summary>
/// Operator control for task dispatch. Pause holds tasks before they acquire an
/// execution slot; already-running handlers continue. Emergency stop is latched,
/// cancels active executions, and cannot be reset within the current process.
/// </summary>
public sealed class ExecutionControl : IDisposable
{
    private readonly object _sync = new();
    private readonly CancellationTokenSource _emergencyStop = new();
    private TaskCompletionSource _resumeSignal = CompletedSignal();
    private bool _paused;
    private bool _stopped;
    private bool _disposed;

    public bool IsPaused
    {
        get { lock (_sync) return _paused; }
    }

    public bool IsEmergencyStopped
    {
        get { lock (_sync) return _stopped; }
    }

    public CancellationToken EmergencyStopToken => _emergencyStop.Token;

    public void Pause()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_stopped || _paused)
                return;

            _paused = true;
            _resumeSignal = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public void Resume()
    {
        TaskCompletionSource? signal = null;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_stopped || !_paused)
                return;

            _paused = false;
            signal = _resumeSignal;
        }

        signal.TrySetResult();
    }

    public void EmergencyStop()
    {
        TaskCompletionSource? signal = null;
        lock (_sync)
        {
            // Emergency stop is idempotent; a concurrent Dispose may win the race.
            if (_disposed || _stopped)
                return;

            _stopped = true;
            _paused = false;
            signal = _resumeSignal;
        }

        signal.TrySetResult();
        try
        {
            _emergencyStop.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Dispose already cancelled the shared token before releasing its resources.
        }
    }

    public async Task WaitUntilResumedAsync(CancellationToken cancellationToken = default)
    {
        Task resumeTask;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_stopped)
                throw new OperationCanceledException(_emergencyStop.Token);

            resumeTask = _resumeSignal.Task;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _emergencyStop.Token);
        await resumeTask.WaitAsync(linked.Token).ConfigureAwait(false);
    }

    public void Dispose()
    {
        TaskCompletionSource signal;
        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;
            _stopped = true;
            _paused = false;
            signal = _resumeSignal;
        }

        // Cancellation must win over the resume signal during disposal. Releasing
        // waiters first can let WaitAsync observe a successful resume and hide disposal.
        try
        {
            _emergencyStop.Cancel();
        }
        finally
        {
            signal.TrySetResult();
            _emergencyStop.Dispose();
        }
    }

    private static TaskCompletionSource CompletedSignal()
    {
        var signal = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        signal.SetResult();
        return signal;
    }
}
