namespace Ultron.Core.Tasks;

public sealed record WorkItem(
    Guid Id,
    string Title,
    string Description,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? AssignedAgentId = null,
    WorkItemStatus Status = WorkItemStatus.Queued,
    int Attempt = 0,
    string? ResultSummary = null,
    string? BlockReason = null,
    Guid? ParentTaskId = null,
    int DelegationDepth = 0)
{
    public static WorkItem Create(string title, string description, string createdBy) =>
        new(Guid.NewGuid(), title.Trim(), description.Trim(), createdBy,
            DateTimeOffset.UtcNow);
}
