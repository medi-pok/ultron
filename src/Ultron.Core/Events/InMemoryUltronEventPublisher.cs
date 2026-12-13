namespace Ultron.Core.Events;

/// <summary>Process-local event publisher. It does not provide persistence or cross-process delivery.</summary>
public sealed class InMemoryUltronEventPublisher : IUltronEventPublisher
{
    public event Action<UltronEvent>? EventPublished;

    public void Publish(UltronEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        EventPublished?.Invoke(item);
    }
}
