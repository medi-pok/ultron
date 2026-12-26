using Ultron.Core.Agents;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Core.Tasks;

namespace Ultron.Core.Execution;

/// <summary>
/// Runs assigned tasks through explicitly registered role handlers.
/// Concurrency is bounded by AutonomyPolicy.MaxActiveTasks.
/// </summary>
public sealed class TaskExecutionEngine
{
    private readonly TaskOrchestrator _orchestrator;
    private readonly IReadOnlyDictionary<AgentRole, IAgentTaskHandler> _handlers;
    private readonly SemaphoreSlim _capacity;
    private readonly ExecutionControl _executionControl;

    public TaskExecutionEngine(
        TaskOrchestrator orchestrator,
        AutonomyPolicy policy,
        IEnumerable<IAgentTaskHandler> handlers,
        ExecutionControl? executionControl = null)
    {
        ArgumentNullException.ThrowIfNull(orchestrator);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(handlers);

        if (policy.MaxActiveTasks < 1)
            throw new ArgumentOutOfRangeException(
                nameof(policy), "MaxActiveTasks must be at least 1.");

        _orchestrator = orchestrator;
        _executionControl = executionControl ?? new ExecutionControl();
        var handlerMap = new Dictionary<AgentRole, IAgentTaskHandler>();
        foreach (var handler in handlers)
        {
            ArgumentNullException.ThrowIfNull(handler);
            if (!handlerMap.TryAdd(handler.Role, handler))
                throw new ArgumentException(
                    $"A task handler for role '{handler.Role}' is already registered.",
                    nameof(handlers));
        }

        _handlers = handlerMap;
        _capacity = new SemaphoreSlim(policy.MaxActiveTasks, policy.MaxActiveTasks);
    }

    public async Task<WorkItem> ExecuteAsync(
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        var queuedTask = _orchestrator.GetTask(taskId);
        if (queuedTask.Status != WorkItemStatus.Assigned)
            throw new InvalidOperationException(
                $"Only assigned tasks can execute. Current status: {queuedTask.Status}.");
        if (string.IsNullOrWhiteSpace(queuedTask.AssignedAgentId))
            throw new InvalidOperationException("The task has no assigned agent.");

        var agent = _orchestrator.GetAgent(queuedTask.AssignedAgentId);
        if (!_handlers.TryGetValue(agent.Role, out var handler))
            throw new InvalidOperationException(
                $"No task handler is registered for agent role '{agent.Role}'.");

        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _executionControl.EmergencyStopToken);
        var executionToken = linkedCancellation.Token;
        var capacityAcquired = false;
        try
        {
            await _executionControl.WaitUntilResumedAsync(executionToken).ConfigureAwait(false);
            await _capacity.WaitAsync(executionToken).ConfigureAwait(false);
            capacityAcquired = true;
            executionToken.ThrowIfCancellationRequested();

            var current = _orchestrator.GetTask(taskId);
            if (current.Status != WorkItemStatus.Assigned
                || !string.Equals(current.AssignedAgentId, agent.Id, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "The task changed while waiting for an execution slot.");

            var running = _orchestrator.Transition(taskId, WorkItemStatus.Running);
            var context = new TaskExecutionContext(
                running, agent, DateTimeOffset.UtcNow, executionToken);

            try
            {
                var result = await handler.ExecuteAsync(context, executionToken)
                    .ConfigureAwait(false);
                executionToken.ThrowIfCancellationRequested();

                if (result is null)
                    return _orchestrator.Transition(
                        taskId, WorkItemStatus.Failed,
                        "The task handler returned no result.");

                return result.Outcome switch
                {
                    TaskExecutionOutcome.Succeeded when !string.IsNullOrWhiteSpace(result.Summary) =>
                        _orchestrator.Transition(
                            taskId, WorkItemStatus.Succeeded, null,
                            result.Summary.Trim()),

                    TaskExecutionOutcome.Succeeded =>
                        _orchestrator.Transition(
                            taskId, WorkItemStatus.Failed,
                            "The handler reported success without a result summary."),

                    TaskExecutionOutcome.Waiting =>
                        _orchestrator.Transition(
                            taskId, WorkItemStatus.Waiting,
                            string.IsNullOrWhiteSpace(result.Reason)
                                ? "The handler requested a wait."
                                : result.Reason.Trim()),

                    TaskExecutionOutcome.NeedsApproval =>
                        _orchestrator.Transition(
                            taskId, WorkItemStatus.NeedsApproval,
                            string.IsNullOrWhiteSpace(result.Reason)
                                ? "The handler requested operator approval."
                                : result.Reason.Trim()),

                    TaskExecutionOutcome.Failed =>
                        _orchestrator.Transition(
                            taskId, WorkItemStatus.Failed,
                            string.IsNullOrWhiteSpace(result.Reason)
                                ? "The handler reported a failure."
                                : result.Reason.Trim()),

                    _ => _orchestrator.Transition(
                        taskId, WorkItemStatus.Failed,
                        "The handler returned an unsupported outcome.")
                };
            }
            catch (OperationCanceledException) when (executionToken.IsCancellationRequested)
            {
                return _executionControl.IsEmergencyStopped
                    ? _orchestrator.Transition(
                        taskId, WorkItemStatus.Waiting,
                        "Execution was interrupted by emergency stop or application shutdown. Review before retrying.")
                    : _orchestrator.Transition(taskId, WorkItemStatus.Cancelled);
            }
            catch (Exception)
            {
                return _orchestrator.Transition(
                    taskId, WorkItemStatus.Failed,
                    "Execution failed due to an internal error.");
            }
        }
        catch (OperationCanceledException) when (executionToken.IsCancellationRequested)
        {
            // Cancellation while queued for a bounded execution slot must not leave
            // the task permanently Assigned.
            var current = _orchestrator.GetTask(taskId);
            if (current.Status is not (WorkItemStatus.Assigned or WorkItemStatus.Running))
                return current;

            return _executionControl.IsEmergencyStopped
                ? _orchestrator.Transition(
                    taskId, WorkItemStatus.Waiting,
                    "Execution was interrupted by emergency stop or application shutdown. Review before retrying.")
                : _orchestrator.Transition(taskId, WorkItemStatus.Cancelled);
        }
        finally
        {
            if (capacityAcquired)
                _capacity.Release();
        }
    }
}
