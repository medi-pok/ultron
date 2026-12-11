namespace Ultron.Core.Tasks;

public static class TaskStateMachine
{
    private static readonly IReadOnlyDictionary<WorkItemStatus, WorkItemStatus[]> Allowed =
        new Dictionary<WorkItemStatus, WorkItemStatus[]>
        {
            [WorkItemStatus.Queued] = [WorkItemStatus.Planned, WorkItemStatus.Assigned, WorkItemStatus.Cancelled],
            [WorkItemStatus.Planned] = [WorkItemStatus.Assigned, WorkItemStatus.Cancelled],
            [WorkItemStatus.Assigned] = [WorkItemStatus.Running, WorkItemStatus.Waiting, WorkItemStatus.NeedsApproval, WorkItemStatus.Cancelled],
            [WorkItemStatus.Running] = [WorkItemStatus.Waiting, WorkItemStatus.NeedsApproval, WorkItemStatus.Succeeded, WorkItemStatus.Failed, WorkItemStatus.Cancelled],
            [WorkItemStatus.Waiting] = [WorkItemStatus.Assigned, WorkItemStatus.Running, WorkItemStatus.NeedsApproval, WorkItemStatus.Failed, WorkItemStatus.Cancelled],
            [WorkItemStatus.NeedsApproval] = [WorkItemStatus.Assigned, WorkItemStatus.Cancelled],
            [WorkItemStatus.Failed] = [WorkItemStatus.Queued, WorkItemStatus.Cancelled],
            [WorkItemStatus.Succeeded] = [],
            [WorkItemStatus.Cancelled] = []
        };

    public static bool CanTransition(WorkItemStatus current, WorkItemStatus next) =>
        Allowed.TryGetValue(current, out var permitted) && permitted.Contains(next);

    public static WorkItem Transition(WorkItem item, WorkItemStatus next)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!CanTransition(item.Status, next))
            throw new InvalidOperationException($"Task cannot transition from {item.Status} to {next}.");

        return item with
        {
            Status = next,
            Attempt = next == WorkItemStatus.Running ? item.Attempt + 1 : item.Attempt,
            BlockReason = next == WorkItemStatus.Waiting ? item.BlockReason : null
        };
    }
}
