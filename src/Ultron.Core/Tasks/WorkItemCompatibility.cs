namespace Ultron.Core.Tasks;

/// <summary>
/// Explicit compatibility mapping between the legacy Core task DTO and the
/// portable Domain contract. Never rely on enum ordinal alignment.
/// </summary>
internal static class WorkItemCompatibility
{
    internal static Ultron.Domain.Tasks.WorkItemStatus ToDomain(WorkItemStatus status) =>
        status switch
        {
            WorkItemStatus.Queued => Ultron.Domain.Tasks.WorkItemStatus.Queued,
            WorkItemStatus.Planned => Ultron.Domain.Tasks.WorkItemStatus.Planned,
            WorkItemStatus.Assigned => Ultron.Domain.Tasks.WorkItemStatus.Assigned,
            WorkItemStatus.Running => Ultron.Domain.Tasks.WorkItemStatus.Running,
            WorkItemStatus.Waiting => Ultron.Domain.Tasks.WorkItemStatus.Waiting,
            WorkItemStatus.NeedsApproval => Ultron.Domain.Tasks.WorkItemStatus.NeedsApproval,
            WorkItemStatus.Succeeded => Ultron.Domain.Tasks.WorkItemStatus.Succeeded,
            WorkItemStatus.Failed => Ultron.Domain.Tasks.WorkItemStatus.Failed,
            WorkItemStatus.Cancelled => Ultron.Domain.Tasks.WorkItemStatus.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown Core task status.")
        };

    internal static WorkItemStatus ToCore(Ultron.Domain.Tasks.WorkItemStatus status) =>
        status switch
        {
            Ultron.Domain.Tasks.WorkItemStatus.Queued => WorkItemStatus.Queued,
            Ultron.Domain.Tasks.WorkItemStatus.Planned => WorkItemStatus.Planned,
            Ultron.Domain.Tasks.WorkItemStatus.Assigned => WorkItemStatus.Assigned,
            Ultron.Domain.Tasks.WorkItemStatus.Running => WorkItemStatus.Running,
            Ultron.Domain.Tasks.WorkItemStatus.Waiting => WorkItemStatus.Waiting,
            Ultron.Domain.Tasks.WorkItemStatus.NeedsApproval => WorkItemStatus.NeedsApproval,
            Ultron.Domain.Tasks.WorkItemStatus.Succeeded => WorkItemStatus.Succeeded,
            Ultron.Domain.Tasks.WorkItemStatus.Failed => WorkItemStatus.Failed,
            Ultron.Domain.Tasks.WorkItemStatus.Cancelled => WorkItemStatus.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown Domain task status.")
        };

    internal static Ultron.Domain.Tasks.WorkItem ToDomain(WorkItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new Ultron.Domain.Tasks.WorkItem(
            item.Id, item.Title, item.Description, item.CreatedBy, item.CreatedAt,
            item.AssignedAgentId, ToDomain(item.Status), item.Attempt,
            item.ResultSummary, item.BlockReason, item.ParentTaskId, item.DelegationDepth);
    }

    internal static WorkItem ToCore(Ultron.Domain.Tasks.WorkItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new WorkItem(
            item.Id, item.Title, item.Description, item.CreatedBy, item.CreatedAt,
            item.AssignedAgentId, ToCore(item.Status), item.Attempt,
            item.ResultSummary, item.BlockReason, item.ParentTaskId, item.DelegationDepth);
    }
}
