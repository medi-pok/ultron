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
        WorkItemStatus? previousStatus = null) =>
        new(Guid.NewGuid(), 1, DateTimeOffset.UtcNow, eventType,
            "core.task-orchestrator", summary, agentId, taskId, status, previousStatus);
}
