using Ultron.Domain.Tasks;

namespace Ultron.Core.Tasks;

/// <summary>
/// Compatibility facade for the legacy Godot/Core API. All transition policy is delegated
/// to the portable Domain state machine so the two runtimes cannot maintain separate rules.
/// </summary>
public static class TaskStateMachine
{
    public static bool CanTransition(WorkItemStatus current, WorkItemStatus next) =>
        Ultron.Domain.Tasks.TaskStateMachine.CanTransition(
            (Ultron.Domain.Tasks.WorkItemStatus)(int)current,
            (Ultron.Domain.Tasks.WorkItemStatus)(int)next);

    public static WorkItem Transition(WorkItem item, WorkItemStatus next)
    {
        ArgumentNullException.ThrowIfNull(item);
        var domainItem = new Ultron.Domain.Tasks.WorkItem(
            item.Id, item.Title, item.Description, item.CreatedBy, item.CreatedAt,
            item.AssignedAgentId,
            (Ultron.Domain.Tasks.WorkItemStatus)(int)item.Status,
            item.Attempt, item.ResultSummary, item.BlockReason,
            item.ParentTaskId, item.DelegationDepth);

        var transitioned = Ultron.Domain.Tasks.TaskStateMachine.Transition(
            domainItem, (Ultron.Domain.Tasks.WorkItemStatus)(int)next);

        return item with
        {
            Status = (WorkItemStatus)(int)transitioned.Status,
            Attempt = transitioned.Attempt,
            BlockReason = transitioned.BlockReason
        };
    }
}