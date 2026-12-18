using Ultron.Core.Tasks;

namespace Ultron.Core.Services;

/// <summary>Moves an unfinished task to Failed after an unexpected execution error.</summary>
public static class TaskFailureHandler
{
    public static bool TryMarkFailed(
        TaskOrchestrator orchestrator,
        Guid taskId,
        string reason = "Execution failed. See application logs for details.")
    {
        ArgumentNullException.ThrowIfNull(orchestrator);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        var current = orchestrator.GetTask(taskId);
        if (!TaskStateMachine.CanTransition(current.Status, WorkItemStatus.Failed))
            return false;

        try
        {
            orchestrator.Transition(taskId, WorkItemStatus.Failed, reason);
            return true;
        }
        catch (InvalidOperationException)
        {
            // A concurrent completion or cancellation wins over a late failure signal.
            return false;
        }
    }
}
