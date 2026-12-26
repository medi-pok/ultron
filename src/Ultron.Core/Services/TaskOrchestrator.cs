using System.Linq;
using Ultron.Core.Agents;
using Ultron.Core.Events;
using Ultron.Core.Tasks;
using Ultron.Core.Persistence;

namespace Ultron.Core.Services;

/// <summary>
/// Single authoritative task orchestrator. Optional durable commits precede all visible mutations.
/// The legacy TaskChanged event is retained as a safe compatibility adapter for the desktop UI.
/// </summary>
public sealed class TaskOrchestrator
{
    private const int MaxRecordedPublishFailures = 256;
    private readonly Dictionary<string, AgentProfile> _agents = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, WorkItem> _tasks = [];
    private readonly object _sync = new();
    private readonly object _mutationSync = new();
    private readonly object _publishFailureSync = new();
    private readonly Queue<UltronEventPublishFailure> _publishFailures = new();
    private readonly IUltronEventPublisher _events;
    private readonly ITaskMutationPersistence? _persistence;

    public TaskOrchestrator() : this(null, null) { }
    public TaskOrchestrator(IUltronEventPublisher? events) : this(events, null) { }
    public TaskOrchestrator(IUltronEventPublisher? events, ITaskMutationPersistence? persistence)
    {
        _events = events ?? new InMemoryUltronEventPublisher();
        _persistence = persistence;
        if (_persistence is not null)
        {
            foreach (var task in _persistence.LoadAll())
                _tasks.Add(task.Id, task);

            // Interrupted execution is never resumed automatically. Require an explicit
            // operator retry after restart by returning active work to the review queue.
            var recovered = _tasks.Values
                .Where(task => task.Status is WorkItemStatus.Queued or WorkItemStatus.Planned
                    or WorkItemStatus.Assigned or WorkItemStatus.Running)
                .Select(task => task with
                {
                    Status = WorkItemStatus.Waiting,
                    BlockReason = task.Status is WorkItemStatus.Queued or WorkItemStatus.Planned
                        ? "Task was not assigned before the previous session ended. Review and assign it before execution."
                        : "Interrupted by application shutdown or crash. Review before retrying."
                }).ToArray();
            if (recovered.Length > 0)
            {
                var recoveryEvents = recovered.Select(task =>
                {
                    var previous = _tasks[task.Id].Status;
                    return UltronEvent.Create(UltronEventType.TaskStatusChanged,
                        $"Task '{task.Title}' recovered for operator review.",
                        agentId: task.AssignedAgentId, taskId: task.Id,
                        status: task.Status, previousStatus: previous);
                }).ToArray();
                _persistence.Commit(recovered, recoveryEvents);
                foreach (var task in recovered) _tasks[task.Id] = task;
                foreach (var item in recoveryEvents) PublishSafely(item);
            }
        }
    }

    /// <summary>Compatibility notification; each subscriber is isolated from committed mutations.</summary>
    public event Action<WorkItem>? TaskChanged;

    public IReadOnlyCollection<AgentProfile> Agents
    {
        get { lock (_sync) return _agents.Values.ToArray(); }
    }

    public IReadOnlyCollection<WorkItem> Tasks
    {
        get { lock (_sync) return _tasks.Values.ToArray(); }
    }

    public IReadOnlyList<UltronEventPublishFailure> DrainPublishFailures()
    {
        lock (_publishFailureSync)
        {
            var failures = _publishFailures.ToArray();
            _publishFailures.Clear();
            return failures;
        }
    }

    public void RegisterAgent(AgentProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.Id))
            throw new ArgumentException("Agent ID is required.", nameof(profile));

        lock (_mutationSync)
        {
            var registeredEvent = UltronEvent.Create(UltronEventType.AgentRegistered,
                $"Agent '{profile.Id}' registered.", agentId: profile.Id);
            lock (_sync)
            {
                if (_agents.ContainsKey(profile.Id))
                    throw new InvalidOperationException($"Agent '{profile.Id}' is already registered.");
                _persistence?.Commit([], [registeredEvent]);
                _agents.Add(profile.Id, profile);
            }
            PublishSafely(registeredEvent);
        }
    }

    public AgentProfile GetAgent(string agentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        lock (_sync)
            return _agents.TryGetValue(agentId, out var agent)
                ? agent : throw new KeyNotFoundException($"Agent '{agentId}' was not found.");
    }

    public WorkItem GetTask(Guid taskId)
    {
        lock (_sync)
            return _tasks.TryGetValue(taskId, out var task)
                ? task : throw new KeyNotFoundException($"Task '{taskId}' was not found.");
    }

    // Preserve the original three-parameter CLR signature for existing consumers.
    public WorkItem Submit(string title, string description, string createdBy = "user") =>
        Submit(title, description, createdBy, null, 0);

    public WorkItem Submit(string title, string description, string createdBy,
        Guid? parentTaskId, int delegationDepth = 0)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Task title is required.", nameof(title));
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Task description is required.", nameof(description));
        if (delegationDepth < 0)
            throw new ArgumentOutOfRangeException(nameof(delegationDepth));
        if (parentTaskId is null && delegationDepth != 0)
            throw new ArgumentException("Root tasks must have delegation depth zero.", nameof(delegationDepth));

        lock (_mutationSync)
        {
            if (parentTaskId is not null)
            {
                lock (_sync)
                {
                    if (!_tasks.TryGetValue(parentTaskId.Value, out var parent))
                        throw new KeyNotFoundException($"Parent task '{parentTaskId}' was not found.");
                    if (delegationDepth != parent.DelegationDepth + 1)
                        throw new ArgumentException(
                            "A child task must have a delegation depth exactly one greater than its parent.",
                            nameof(delegationDepth));
                }
            }

            var item = WorkItem.Create(title, description, createdBy) with
            {
                ParentTaskId = parentTaskId,
                DelegationDepth = delegationDepth
            };
            var submittedEvent = UltronEvent.Create(UltronEventType.TaskSubmitted,
                $"Task '{item.Title}' submitted.", taskId: item.Id, status: item.Status);
            lock (_sync)
            {
                _persistence?.Commit([item], [submittedEvent]);
                _tasks.Add(item.Id, item);
            }
            PublishSafely(submittedEvent);
            NotifyTaskChanged(item);
            return item;
        }
    }

    /// <summary>
    /// Atomically transitions a Director task to Running and creates every assigned child.
    /// Validation and object construction complete before any in-memory state is committed.
    /// </summary>
    public IReadOnlyList<WorkItem> CreateAssignedChildTasks(
        Guid parentTaskId,
        IReadOnlyList<(string AgentId, string Title, string Description)> assignments)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        if (assignments.Count == 0)
            throw new ArgumentException("At least one child assignment is required.", nameof(assignments));

        lock (_mutationSync)
        {
            WorkItem parent;
            WorkItem updatedParent;
            WorkItem[] children;
            var durableEvents = new List<UltronEvent>();
            lock (_sync)
            {
                if (!_tasks.TryGetValue(parentTaskId, out parent!))
                    throw new KeyNotFoundException($"Parent task '{parentTaskId}' was not found.");
                if (parent.Status is not (WorkItemStatus.Assigned or WorkItemStatus.Running))
                    throw new InvalidOperationException("The parent task must be assigned or running.");
                if (string.IsNullOrWhiteSpace(parent.AssignedAgentId) ||
                    !_agents.TryGetValue(parent.AssignedAgentId, out var director) ||
                    director.Role != AgentRole.Director)
                    throw new InvalidOperationException("Only a Director-assigned task can create delegated work.");

                updatedParent = parent.Status == WorkItemStatus.Running
                    ? parent : TaskStateMachine.Transition(parent, WorkItemStatus.Running);
                children = new WorkItem[assignments.Count];
                for (var index = 0; index < assignments.Count; index++)
                {
                    var assignment = assignments[index];
                    if (string.IsNullOrWhiteSpace(assignment.AgentId) ||
                        !_agents.TryGetValue(assignment.AgentId, out var agent))
                        throw new KeyNotFoundException($"Agent '{assignment.AgentId}' is not registered.");
                    if (string.IsNullOrWhiteSpace(assignment.Title) ||
                        string.IsNullOrWhiteSpace(assignment.Description))
                        throw new ArgumentException("Every child task requires a title and description.", nameof(assignments));
                    children[index] = WorkItem.Create(assignment.Title, assignment.Description, parent.AssignedAgentId!) with
                    {
                        ParentTaskId = parent.Id, DelegationDepth = parent.DelegationDepth + 1,
                        AssignedAgentId = agent.Id, Status = WorkItemStatus.Assigned
                    };
                }

                if (updatedParent != parent)
                    durableEvents.Add(UltronEvent.Create(UltronEventType.TaskStatusChanged,
                        $"Task '{updatedParent.Title}' changed from {parent.Status} to {updatedParent.Status}.",
                        agentId: updatedParent.AssignedAgentId, taskId: updatedParent.Id,
                        status: updatedParent.Status, previousStatus: parent.Status));
                foreach (var child in children)
                {
                    durableEvents.Add(UltronEvent.Create(UltronEventType.TaskSubmitted,
                        $"Task '{child.Title}' submitted.", taskId: child.Id, status: child.Status));
                    durableEvents.Add(UltronEvent.Create(UltronEventType.TaskAssigned,
                        $"Task '{child.Title}' assigned to '{child.AssignedAgentId}'.",
                        agentId: child.AssignedAgentId, taskId: child.Id, status: child.Status,
                        previousStatus: WorkItemStatus.Queued));
                }

                var changedTasks = updatedParent == parent ? children : new[] { updatedParent }.Concat(children).ToArray();
                _persistence?.Commit(changedTasks, durableEvents);
                _tasks[parentTaskId] = updatedParent;
                foreach (var child in children) _tasks.Add(child.Id, child);
            }

            foreach (var item in durableEvents) PublishSafely(item);
            if (updatedParent != parent) NotifyTaskChanged(updatedParent);
            foreach (var child in children) NotifyTaskChanged(child);
            return children;
        }
    }

    public WorkItem Assign(Guid taskId, string agentId)
    {
        lock (_mutationSync)
        {
            WorkItem updated;
            UltronEvent assignedEvent;
            lock (_sync)
            {
                if (!_agents.ContainsKey(agentId))
                    throw new KeyNotFoundException($"Agent '{agentId}' is not registered.");
                if (!_tasks.TryGetValue(taskId, out var current))
                    throw new KeyNotFoundException($"Task '{taskId}' was not found.");
                var previousStatus = current.Status;
                updated = TaskStateMachine.Transition(current, WorkItemStatus.Assigned)
                    with { AssignedAgentId = agentId };
                assignedEvent = UltronEvent.Create(UltronEventType.TaskAssigned,
                    $"Task '{updated.Title}' assigned to '{agentId}'.", agentId: agentId,
                    taskId: updated.Id, status: updated.Status, previousStatus: previousStatus);
                _persistence?.Commit([updated], [assignedEvent]);
                _tasks[taskId] = updated;
            }
            PublishSafely(assignedEvent);
            NotifyTaskChanged(updated);
            return updated;
        }
    }

    // Preserve the original three-parameter CLR signature for existing consumers.
    public WorkItem Transition(Guid taskId, WorkItemStatus next, string? reason = null) =>
        Transition(taskId, next, reason, null);

    public WorkItem Transition(Guid taskId, WorkItemStatus next, string? reason,
        string? resultSummary)
    {
        lock (_mutationSync)
        {
            WorkItem updated;
            UltronEvent changedEvent;
            lock (_sync)
            {
                if (!_tasks.TryGetValue(taskId, out var current))
                    throw new KeyNotFoundException($"Task '{taskId}' was not found.");
                updated = TaskStateMachine.Transition(current, next) with
                {
                    BlockReason = next is WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval
                        or WorkItemStatus.Failed ? reason : null,
                    ResultSummary = next == WorkItemStatus.Succeeded
                        ? resultSummary ?? current.ResultSummary : current.ResultSummary
                };
                changedEvent = UltronEvent.Create(UltronEventType.TaskStatusChanged,
                    $"Task '{updated.Title}' changed from {current.Status} to {updated.Status}.",
                    agentId: updated.AssignedAgentId, taskId: updated.Id,
                    status: updated.Status, previousStatus: current.Status);
                _persistence?.Commit([updated], [changedEvent]);
                _tasks[taskId] = updated;
            }
            PublishSafely(changedEvent);
            NotifyTaskChanged(updated);
            return updated;
        }
    }

    private void NotifyTaskChanged(WorkItem item)
    {
        var handlers = TaskChanged;
        if (handlers is null) return;
        foreach (Action<WorkItem> handler in handlers.GetInvocationList())
        {
            try { handler(item); }
            catch { /* Observers cannot make a committed task mutation appear to fail. */ }
        }
    }

    private void PublishSafely(UltronEvent item)
    {
        try { _events.Publish(item); }
        catch (Exception exception)
        {
            lock (_publishFailureSync)
            {
                _publishFailures.Enqueue(new UltronEventPublishFailure(item, exception));
                while (_publishFailures.Count > MaxRecordedPublishFailures)
                    _publishFailures.Dequeue();
            }
        }
    }
}

public sealed record UltronEventPublishFailure(UltronEvent Event, Exception Exception);
