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
    // Preserve the original ten-field positional deconstruction contract.
    public void Deconstruct(
        out Guid id,
        out string title,
        out string description,
        out string createdBy,
        out DateTimeOffset createdAt,
        out string? assignedAgentId,
        out WorkItemStatus status,
        out int attempt,
        out string? resultSummary,
        out string? blockReason)
    {
        id = Id;
        title = Title;
        description = Description;
        createdBy = CreatedBy;
        createdAt = CreatedAt;
        assignedAgentId = AssignedAgentId;
        status = Status;
        attempt = Attempt;
        resultSummary = ResultSummary;
        blockReason = BlockReason;
    }

    public static WorkItem Create(string title, string description, string createdBy) =>
        new(Guid.NewGuid(), title.Trim(), description.Trim(), createdBy,
            DateTimeOffset.UtcNow);
}
