using Ultron.Core.Agents;
using Ultron.Core.Events;
using Ultron.Core.Tasks;

namespace Ultron.Core.Services;

/// <summary>
/// In-memory orchestration foundation. Mutations and event publication are serialized.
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

    public TaskOrchestrator() : this(null) { }
    public TaskOrchestrator(IUltronEventPublisher? events) =>
        _events = events ?? new InMemoryUltronEventPublisher();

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
            lock (_sync)
            {
                if (!_agents.TryAdd(profile.Id, profile))
                    throw new InvalidOperationException($"Agent '{profile.Id}' is already registered.");
            }
            PublishSafely(UltronEvent.Create(UltronEventType.AgentRegistered,
                $"Agent '{profile.Id}' registered.", agentId: profile.Id));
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
            lock (_sync) _tasks.Add(item.Id, item);
            PublishSafely(UltronEvent.Create(UltronEventType.TaskSubmitted,
                $"Task '{item.Title}' submitted.", taskId: item.Id, status: item.Status));
            NotifyTaskChanged(item);
            return item;
        }
    }

    public WorkItem Assign(Guid taskId, string agentId)
    {
        lock (_mutationSync)
        {
            WorkItem updated;
            WorkItemStatus previousStatus;
            lock (_sync)
            {
                if (!_agents.ContainsKey(agentId))
                    throw new KeyNotFoundException($"Agent '{agentId}' is not registered.");
                if (!_tasks.TryGetValue(taskId, out var current))
                    throw new KeyNotFoundException($"Task '{taskId}' was not found.");
                previousStatus = current.Status;
                updated = TaskStateMachine.Transition(current, WorkItemStatus.Assigned)
                    with { AssignedAgentId = agentId };
                _tasks[taskId] = updated;
            }
            PublishSafely(UltronEvent.Create(UltronEventType.TaskAssigned,
                $"Task '{updated.Title}' assigned to '{agentId}'.", agentId: agentId,
                taskId: updated.Id, status: updated.Status, previousStatus: previousStatus));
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
            WorkItem current;
            WorkItem updated;
            lock (_sync)
            {
                if (!_tasks.TryGetValue(taskId, out current!))
                    throw new KeyNotFoundException($"Task '{taskId}' was not found.");
                updated = TaskStateMachine.Transition(current, next) with
                {
                    BlockReason = next is WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval
                        or WorkItemStatus.Failed ? reason : null,
                    ResultSummary = next == WorkItemStatus.Succeeded
                        ? resultSummary ?? current.ResultSummary
                        : current.ResultSummary
                };
                _tasks[taskId] = updated;
            }
            PublishSafely(UltronEvent.Create(UltronEventType.TaskStatusChanged,
                $"Task '{updated.Title}' changed from {current.Status} to {updated.Status}.",
                agentId: updated.AssignedAgentId, taskId: updated.Id,
                status: updated.Status, previousStatus: current.Status));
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
