namespace Ultron.Core.Events;

/// <summary>Publishes events after the corresponding state change has been committed.</summary>
public interface IUltronEventPublisher
{
    event Action<UltronEvent>? EventPublished;
    void Publish(UltronEvent item);
}
