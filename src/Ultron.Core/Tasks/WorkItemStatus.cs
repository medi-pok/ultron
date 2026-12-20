namespace Ultron.Core.Tasks;

public enum WorkItemStatus
{
    Queued,
    Planned,
    Assigned,
    Running,
    Waiting,
    NeedsApproval,
    Succeeded,
    Failed,
    Cancelled
}
