using Ultron.Core.Agents;
using Ultron.Core.Events;
using Ultron.Core.Tasks;

namespace Ultron.Core.Services;

/// <summary>
/// In-memory orchestration foundation. Mutations and their event publication are
/// serialized so observers receive state-change events in mutation order.
/// Persistence and model-backed planning remain separate adapters.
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

    /// <summary>Preserves the original parameterless constructor for binary compatibility.</summary>
    public TaskOrchestrator() : this(null) { }

    public TaskOrchestrator(IUltronEventPublisher? events) =>
        _events = events ?? new InMemoryUltronEventPublisher();

    public IReadOnlyCollection<AgentProfile> Agents
    {
        get { lock (_sync) return _agents.Values.ToArray(); }
    }

    public IReadOnlyCollection<WorkItem> Tasks
    {
        get { lock (_sync) return _tasks.Values.ToArray(); }
    }

    /// <summary>
    /// Returns and clears publisher failures. The oldest records are discarded when
    /// the bounded diagnostic queue reaches its capacity.
    /// </summary>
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

            PublishSafely(UltronEvent.Create(
                UltronEventType.AgentRegistered,
                $"Agent '{profile.Id}' registered.",
                agentId: profile.Id));
        }
    }

    public WorkItem Submit(string title, string description, string createdBy = "user")
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Task title is required.", nameof(title));
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Task description is required.", nameof(description));

        lock (_mutationSync)
        {
            var item = WorkItem.Create(title, description, createdBy);
            lock (_sync) _tasks.Add(item.Id, item);

            PublishSafely(UltronEvent.Create(
                UltronEventType.TaskSubmitted,
                $"Task '{item.Title}' submitted.",
                taskId: item.Id,
                status: item.Status));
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

            PublishSafely(UltronEvent.Create(
                UltronEventType.TaskAssigned,
                $"Task '{updated.Title}' assigned to '{agentId}'.",
                agentId: agentId,
                taskId: updated.Id,
                status: updated.Status,
                previousStatus: previousStatus));
            return updated;
        }
    }

    public WorkItem Transition(Guid taskId, WorkItemStatus next, string? reason = null)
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
                    BlockReason = next == WorkItemStatus.Waiting ? reason : null
                };
                _tasks[taskId] = updated;
            }

            PublishSafely(UltronEvent.Create(
                UltronEventType.TaskStatusChanged,
                $"Task '{updated.Title}' changed from {current.Status} to {updated.Status}.",
                agentId: updated.AssignedAgentId,
                taskId: updated.Id,
                status: updated.Status,
                previousStatus: current.Status));
            return updated;
        }
    }

    private void PublishSafely(UltronEvent item)
    {
        try
        {
            _events.Publish(item);
        }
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

/// <summary>A custom publisher failure associated with the committed event.</summary>
public sealed record UltronEventPublishFailure(UltronEvent Event, Exception Exception);
