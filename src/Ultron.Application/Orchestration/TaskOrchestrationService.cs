using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Ultron.Application.Ports;
using Ultron.Domain.Agents;
using Ultron.Domain.Tasks;

namespace Ultron.Application.Orchestration
{
    /// <summary>Portable orchestration vertical slice. Persistence, execution and UI remain adapters.</summary>
    public sealed class TaskOrchestrationService
    {
        private readonly ITaskRepository _tasks;
        private readonly IAgentCapabilityDirectory _agents;
        private readonly IWorkItemExecutor _executor;
        private readonly IEventJournal _events;
        private readonly IClock _clock;
        private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _taskGates =
            new ConcurrentDictionary<Guid, SemaphoreSlim>();

        public TaskOrchestrationService(
            ITaskRepository tasks,
            IAgentCapabilityDirectory agents,
            IWorkItemExecutor executor,
            IEventJournal events,
            IClock clock)
        {
            _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
            _agents = agents ?? throw new ArgumentNullException(nameof(agents));
            _executor = executor ?? throw new ArgumentNullException(nameof(executor));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public async Task<WorkItem> SubmitAsync(string title, string description, string createdBy, CancellationToken cancellationToken)
        {
            var task = new WorkItem(Guid.NewGuid(), title, description, createdBy, _clock.UtcNow);
            await _tasks.SaveAsync(task, cancellationToken).ConfigureAwait(false);
            await RecordAsync("task.submitted", task, cancellationToken).ConfigureAwait(false);
            return task;
        }

        public async Task<WorkItem> AssignAsync(Guid taskId, string agentId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(agentId)) throw new ArgumentException("Agent ID is required.", nameof(agentId));
            await RequireTaskAsync(taskId, cancellationToken).ConfigureAwait(false);
            var gate = _taskGates.GetOrAdd(taskId, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var current = await RequireTaskAsync(taskId, cancellationToken).ConfigureAwait(false);
                var agent = await RequireAgentAsync(agentId.Trim(), cancellationToken).ConfigureAwait(false);
                var assigned = TaskStateMachine.Transition(current, WorkItemStatus.Assigned);
                assigned = new WorkItem(assigned.Id, assigned.Title, assigned.Description, assigned.CreatedBy, assigned.CreatedAt,
                    agent.Id, assigned.Status, assigned.Attempt, assigned.ResultSummary, assigned.BlockReason,
                    assigned.ParentTaskId, assigned.DelegationDepth);
                await _tasks.SaveAsync(assigned, cancellationToken).ConfigureAwait(false);
                await RecordAsync("task.assigned", assigned, cancellationToken).ConfigureAwait(false);
                return assigned;
            }
            finally
            {
                gate.Release();
            }
        }

        public async Task<WorkItem> ExecuteAsync(Guid taskId, CancellationToken cancellationToken)
        {
            await RequireTaskAsync(taskId, cancellationToken).ConfigureAwait(false);
            var gate = _taskGates.GetOrAdd(taskId, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var current = await RequireTaskAsync(taskId, cancellationToken).ConfigureAwait(false);
                if (current.Status != WorkItemStatus.Assigned || string.IsNullOrWhiteSpace(current.AssignedAgentId))
                    throw new InvalidOperationException("Only assigned tasks with an agent can execute.");
                await RequireAgentAsync(current.AssignedAgentId, cancellationToken).ConfigureAwait(false);
                var running = TaskStateMachine.Transition(current, WorkItemStatus.Running);
                await _tasks.SaveAsync(running, cancellationToken).ConfigureAwait(false);
                await RecordAsync("task.started", running, cancellationToken).ConfigureAwait(false);

                WorkItemExecutionResult result;
                try
                {
                    result = await _executor.ExecuteAsync(running, cancellationToken).ConfigureAwait(false);
                    if (result == null)
                        throw new InvalidOperationException("Executor returned no result.");
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    var cancelled = running.WithState(WorkItemStatus.Cancelled);
                    await _tasks.SaveAsync(cancelled, CancellationToken.None).ConfigureAwait(false);
                    await RecordAsync("task.cancelled", cancelled, CancellationToken.None).ConfigureAwait(false);
                    throw;
                }
                catch (Exception exception)
                {
                    var failed = running.WithState(
                        WorkItemStatus.Failed,
                        blockReason: "Executor threw " + exception.GetType().Name + ".");
                    await _tasks.SaveAsync(failed, CancellationToken.None).ConfigureAwait(false);
                    await RecordAsync("task.failed", failed, CancellationToken.None).ConfigureAwait(false);
                    throw;
                }

                var final = result.Succeeded
                    ? new WorkItem(running.Id, running.Title, running.Description, running.CreatedBy, running.CreatedAt,
                        running.AssignedAgentId, WorkItemStatus.Succeeded, running.Attempt, result.Summary, null, running.ParentTaskId, running.DelegationDepth)
                    : new WorkItem(running.Id, running.Title, running.Description, running.CreatedBy, running.CreatedAt,
                        running.AssignedAgentId, WorkItemStatus.Failed, running.Attempt, null,
                        string.IsNullOrWhiteSpace(result.FailureReason) ? "Executor reported failure." : result.FailureReason,
                        running.ParentTaskId, running.DelegationDepth);
                await _tasks.SaveAsync(final, CancellationToken.None).ConfigureAwait(false);
                await RecordAsync(final.Status == WorkItemStatus.Succeeded ? "task.succeeded" : "task.failed", final, CancellationToken.None).ConfigureAwait(false);
                return final;
            }
            finally
            {
                gate.Release();
            }
        }

        private async Task<AgentDescriptor> RequireAgentAsync(string agentId, CancellationToken token)
        {
            var agent = await _agents.FindAsync(agentId, token).ConfigureAwait(false);
            if (agent == null || !string.Equals(agent.Id, agentId, StringComparison.Ordinal))
                throw new InvalidOperationException("The assigned agent is not registered.");
            return agent;
        }

        private async Task<WorkItem> RequireTaskAsync(Guid id, CancellationToken token)
        {
            var task = await _tasks.GetAsync(id, token).ConfigureAwait(false);
            return task ?? throw new InvalidOperationException("Task was not found.");
        }

        private Task RecordAsync(string eventType, WorkItem task, CancellationToken token)
        {
            var payload = "{\\"taskId\\":\\"" + task.Id.ToString("D") + "\\",\\"status\\":\\"" + task.Status + "\\"}";
            return _events.AppendAsync(new ApplicationEvent(0, Guid.NewGuid(), eventType, _clock.UtcNow, payload), token);
        }
    }
}