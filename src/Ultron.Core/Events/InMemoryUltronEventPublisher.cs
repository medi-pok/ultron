namespace Ultron.Core.Events;

/// <summary>
/// Process-local ordered event publisher. Subscriber failures are retained for
/// inspection and do not roll back or fail the state mutation that emitted an event.
/// </summary>
public sealed class InMemoryUltronEventPublisher : IUltronEventPublisher
{
    private readonly object _sync = new();
    private readonly Queue<UltronEvent> _pending = new();
    private readonly Queue<UltronEventSubscriberFailure> _failures = new();
    private bool _isDraining;

    public event Action<UltronEvent>? EventPublished;

    public void Publish(UltronEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);

        lock (_sync)
        {
            _pending.Enqueue(item);
            if (_isDraining)
                return;

            _isDraining = true;
        }

        while (true)
        {
            UltronEvent next;
            Action<UltronEvent>[] subscribers;
            lock (_sync)
            {
                if (_pending.Count == 0)
                {
                    _isDraining = false;
                    return;
                }

                next = _pending.Dequeue();
                subscribers = EventPublished?.GetInvocationList()
                    .Cast<Action<UltronEvent>>()
                    .ToArray() ?? [];
            }

            foreach (var subscriber in subscribers)
            {
                try
                {
                    subscriber(next);
                }
                catch (Exception exception)
                {
                    lock (_sync)
                        _failures.Enqueue(new UltronEventSubscriberFailure(next, exception));
                }
            }
        }
    }

    /// <summary>Returns and clears subscriber failures recorded since the previous drain.</summary>
    public IReadOnlyList<UltronEventSubscriberFailure> DrainSubscriberFailures()
    {
        lock (_sync)
        {
            var failures = _failures.ToArray();
            _failures.Clear();
            return failures;
        }
    }
}

/// <summary>A subscriber exception associated with the event it failed to process.</summary>
public sealed record UltronEventSubscriberFailure(UltronEvent Event, Exception Exception);
