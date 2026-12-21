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

    /// <summary>Legacy DTO factory; Domain performs the authoritative task validation.</summary>
    public static WorkItem Create(string title, string description, string createdBy)
    {
        var domain = Ultron.Domain.Tasks.WorkItem.Create(title, description, createdBy);
        return new WorkItem(domain.Id, domain.Title, domain.Description, domain.CreatedBy,
            domain.CreatedAt, domain.AssignedAgentId, WorkItemCompatibility.ToCore(domain.Status),
            domain.Attempt, domain.ResultSummary, domain.BlockReason,
            domain.ParentTaskId, domain.DelegationDepth);
    }
}
