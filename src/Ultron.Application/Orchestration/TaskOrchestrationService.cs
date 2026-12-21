using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ultron.Application.Ports;
using Ultron.Domain.Agents;
using Ultron.Domain.Tasks;

namespace Ultron.Application.Orchestration
{
    /// <summary>
    /// Coordinates task lifecycle changes through one atomic task-and-event persistence boundary.
    /// </summary>
    public sealed class TaskOrchestrationService
    {
        private readonly ITaskEventStore _store;
        private readonly IAgentCapabilityDirectory _agents;
        private readonly IWorkItemExecutor _executor;
        private readonly IClock _clock;
        private readonly object _taskGatesSync = new object();
        private readonly Dictionary<Guid, TaskGate> _taskGates = new Dictionary<Guid, TaskGate>();

        private sealed class TaskGate
        {
            public readonly SemaphoreSlim Semaphore = new SemaphoreSlim(1, 1);
            public int References;
        }

        private sealed class TaskGateLease : IDisposable
        {
            private readonly TaskOrchestrationService _owner;
            private readonly Guid _taskId;
            private readonly TaskGate _gate;
            private int _disposed;

            public TaskGateLease(TaskOrchestrationService owner, Guid taskId, TaskGate gate)
            {
                _owner = owner;
                _taskId = taskId;
                _gate = gate;
            }

            public void Dispose()
            {
                if (System.Threading.Interlocked.Exchange(ref _disposed, 1) != 0)
                    return;

                _gate.Semaphore.Release();
                lock (_owner._taskGatesSync)
                {
                    _gate.References--;
                    if (_gate.References == 0 &&
                        _owner._taskGates.TryGetValue(_taskId, out var current) &&
                        ReferenceEquals(current, _gate))
                    {
                        _owner._taskGates.Remove(_taskId);
                        _gate.Semaphore.Dispose();
                    }
                }
            }
        }

        private async Task<TaskGateLease> AcquireTaskGateAsync(Guid taskId, CancellationToken token)
        {
            TaskGate gate;
            lock (_taskGatesSync)
            {
                if (!_taskGates.TryGetValue(taskId, out gate!))
                {
                    gate = new TaskGate();
                    _taskGates.Add(taskId, gate);
                }
                gate.References++;
            }

            try
            {
                await gate.Semaphore.WaitAsync(token).ConfigureAwait(false);
                return new TaskGateLease(this, taskId, gate);
            }
            catch
            {
                lock (_taskGatesSync)
                {
                    gate.References--;
                    if (gate.References == 0 &&
                        _taskGates.TryGetValue(taskId, out var current) &&
                        ReferenceEquals(current, gate))
                    {
                        _taskGates.Remove(taskId);
                        gate.Semaphore.Dispose();
                    }
                }
                throw;
            }
        }

        public TaskOrchestrationService(
            ITaskEventStore store,
            IAgentCapabilityDirectory agents,
            IWorkItemExecutor executor,
            IClock clock)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _agents = agents ?? throw new ArgumentNullException(nameof(agents));
            _executor = executor ?? throw new ArgumentNullException(nameof(executor));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public async Task<WorkItem> SubmitAsync(
            string title,
            string description,
            string createdBy,
            CancellationToken cancellationToken)
        {
            var task = new WorkItem(Guid.NewGuid(), title, description, createdBy, _clock.UtcNow);
            await PersistAsync("task.submitted", task, cancellationToken).ConfigureAwait(false);
            return task;
        }

        public async Task<WorkItem> AssignAsync(Guid taskId, string agentId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(agentId))
                throw new ArgumentException("Agent ID is required.", nameof(agentId));

            await RequireTaskAsync(taskId, cancellationToken).ConfigureAwait(false);
            using (await AcquireTaskGateAsync(taskId, cancellationToken).ConfigureAwait(false))
            {
            {
                var current = await RequireTaskAsync(taskId, cancellationToken).ConfigureAwait(false);
                var agent = await RequireAgentAsync(agentId.Trim(), cancellationToken).ConfigureAwait(false);
                var assigned = TaskStateMachine.Transition(current, WorkItemStatus.Assigned);
                assigned = new WorkItem(
                    assigned.Id, assigned.Title, assigned.Description, assigned.CreatedBy, assigned.CreatedAt,
                    agent.Id, assigned.Status, assigned.Attempt, assigned.ResultSummary, assigned.BlockReason,
                    assigned.ParentTaskId, assigned.DelegationDepth);

                await PersistAsync("task.assigned", assigned, cancellationToken).ConfigureAwait(false);
                return assigned;
            }
            }
        }

        public async Task<WorkItem> ExecuteAsync(Guid taskId, CancellationToken cancellationToken)
        {
            await RequireTaskAsync(taskId, cancellationToken).ConfigureAwait(false);
            using (await AcquireTaskGateAsync(taskId, cancellationToken).ConfigureAwait(false))
            {
            {
                var current = await RequireTaskAsync(taskId, cancellationToken).ConfigureAwait(false);
                if (current.Status != WorkItemStatus.Assigned || string.IsNullOrWhiteSpace(current.AssignedAgentId))
                    throw new InvalidOperationException("Only assigned tasks with an agent can execute.");

                await RequireAgentAsync(current.AssignedAgentId, cancellationToken).ConfigureAwait(false);
                var running = TaskStateMachine.Transition(current, WorkItemStatus.Running);
                await PersistAsync("task.started", running, cancellationToken).ConfigureAwait(false);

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
                    await PersistAsync("task.cancelled", cancelled, CancellationToken.None).ConfigureAwait(false);
                    throw;
                }
                catch (Exception exception)
                {
                    var failed = running.WithState(
                        WorkItemStatus.Failed,
                        blockReason: "Executor threw " + exception.GetType().Name + ".");
                    await PersistAsync("task.failed", failed, CancellationToken.None).ConfigureAwait(false);
                    throw;
                }

                var final = result.Succeeded
                    ? new WorkItem(
                        running.Id, running.Title, running.Description, running.CreatedBy, running.CreatedAt,
                        running.AssignedAgentId, WorkItemStatus.Succeeded, running.Attempt, result.Summary, null,
                        running.ParentTaskId, running.DelegationDepth)
                    : new WorkItem(
                        running.Id, running.Title, running.Description, running.CreatedBy, running.CreatedAt,
                        running.AssignedAgentId, WorkItemStatus.Failed, running.Attempt, null,
                        string.IsNullOrWhiteSpace(result.FailureReason)
                            ? "Executor reported failure."
                            : result.FailureReason,
                        running.ParentTaskId, running.DelegationDepth);

                await PersistAsync(
                    final.Status == WorkItemStatus.Succeeded ? "task.succeeded" : "task.failed",
                    final,
                    CancellationToken.None).ConfigureAwait(false);
                return final;
            }
            }
        }

        private Task PersistAsync(string eventType, WorkItem task, CancellationToken token)
        {
            var payload = "{\"taskId\":\"" + task.Id.ToString("D") +
                "\",\"status\":\"" + task.Status + "\"}";
            var item = new ApplicationEvent(0, Guid.NewGuid(), eventType, _clock.UtcNow, payload);
            return _store.SaveAndAppendAsync(task, item, token);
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
            var task = await _store.GetAsync(id, token).ConfigureAwait(false);
            return task ?? throw new InvalidOperationException("Task was not found.");
        }
    }
}