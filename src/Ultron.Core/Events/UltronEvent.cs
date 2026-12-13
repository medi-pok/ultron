using Ultron.Core.Tasks;

namespace Ultron.Core.Events;

public enum UltronEventType
{
    AgentRegistered,
    TaskSubmitted,
    TaskAssigned,
    TaskStatusChanged
}

/// <summary>A bounded, provider-neutral event describing a real Core state change.</summary>
public sealed record UltronEvent(
    Guid EventId,
    int SchemaVersion,
    DateTimeOffset OccurredAtUtc,
    UltronEventType EventType,
    string Source,
    string Summary,
    string? AgentId = null,
    Guid? TaskId = null,
    WorkItemStatus? Status = null,
    WorkItemStatus? PreviousStatus = null)
{
    public static UltronEvent Create(
        UltronEventType eventType,
        string summary,
        string? agentId = null,
        Guid? taskId = null,
        WorkItemStatus? status = null,
        WorkItemStatus? previousStatus = null)
    {
        if (!Enum.IsDefined(eventType))
            throw new ArgumentOutOfRangeException(nameof(eventType));
        if (string.IsNullOrWhiteSpace(summary))
            throw new ArgumentException("Event summary is required.", nameof(summary));

        switch (eventType)
        {
            case UltronEventType.AgentRegistered when string.IsNullOrWhiteSpace(agentId) || taskId is not null || status is not null || previousStatus is not null:
                throw new ArgumentException("AgentRegistered requires an agent ID and no task status fields.");
            case UltronEventType.TaskSubmitted when taskId is null || status is null || agentId is not null || previousStatus is not null:
                throw new ArgumentException("TaskSubmitted requires a task ID and status, with no agent or previous status.");
            case UltronEventType.TaskAssigned when taskId is null || string.IsNullOrWhiteSpace(agentId) || status is null || previousStatus is null:
                throw new ArgumentException("TaskAssigned requires task, agent, current status, and previous status.");
            case UltronEventType.TaskStatusChanged when taskId is null || status is null || previousStatus is null:
                throw new ArgumentException("TaskStatusChanged requires task, current status, and previous status.");
        }

        return new(Guid.NewGuid(), 1, DateTimeOffset.UtcNow, eventType,
            "core.task-orchestrator", summary, agentId, taskId, status, previousStatus);
    }
}
