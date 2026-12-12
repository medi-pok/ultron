using Ultron.Core.Agents;
using Ultron.Core.Tasks;

namespace Ultron.Core.Services;

/// <summary>
/// In-memory coordinator for agents and task lifecycle state.
/// Persistence and model-backed planning are separate adapters.
/// </summary>
public sealed class TaskOrchestrator
{
    private readonly Dictionary<string, AgentProfile> _agents = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, WorkItem> _tasks = [];
    private readonly object _sync = new();

    /// <summary>
    /// Raised after a task is created or its lifecycle state changes.
    /// Subscribers receive an immutable snapshot outside the coordinator lock.
    /// </summary>
    public event Action<WorkItem>? TaskChanged;

    public IReadOnlyCollection<AgentProfile> Agents
    {
        get { lock (_sync) return _agents.Values.ToArray(); }
    }

    public IReadOnlyCollection<WorkItem> Tasks
    {
        get { lock (_sync) return _tasks.Values.ToArray(); }
    }

    public void RegisterAgent(AgentProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.Id))
            throw new ArgumentException("Agent ID is required.", nameof(profile));

        lock (_sync)
        {
            if (!_agents.TryAdd(profile.Id, profile))
                throw new InvalidOperationException($"Agent '{profile.Id}' is already registered.");
        }
    }

    public AgentProfile GetAgent(string agentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        lock (_sync)
            return _agents.TryGetValue(agentId, out var agent)
                ? agent
                : throw new KeyNotFoundException($"Agent '{agentId}' was not found.");
    }

    public WorkItem GetTask(Guid taskId)
    {
        lock (_sync)
            return _tasks.TryGetValue(taskId, out var task)
                ? task
                : throw new KeyNotFoundException($"Task '{taskId}' was not found.");
    }

    public WorkItem Submit(
        string title,
        string description,
        string createdBy = "user",
        Guid? parentTaskId = null,
        int delegationDepth = 0)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Task title is required.", nameof(title));
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Task description is required.", nameof(description));

        if (delegationDepth < 0)
            throw new ArgumentOutOfRangeException(nameof(delegationDepth));
        if (parentTaskId is null && delegationDepth != 0)
            throw new ArgumentException("Root tasks must have delegation depth zero.", nameof(delegationDepth));
        if (parentTaskId is not null)
        {
            lock (_sync)
            {
                if (!_tasks.ContainsKey(parentTaskId.Value))
                    throw new KeyNotFoundException($"Parent task '{parentTaskId}' was not found.");
            }
        }

        var item = WorkItem.Create(title, description, createdBy) with
        {
            ParentTaskId = parentTaskId,
            DelegationDepth = delegationDepth
        };
        lock (_sync) _tasks.Add(item.Id, item);
        TaskChanged?.Invoke(item);
        return item;
    }

    public WorkItem Assign(Guid taskId, string agentId)
    {
        WorkItem updated;
        lock (_sync)
        {
            if (!_agents.ContainsKey(agentId))
                throw new KeyNotFoundException($"Agent '{agentId}' is not registered.");
            if (!_tasks.TryGetValue(taskId, out var current))
                throw new KeyNotFoundException($"Task '{taskId}' was not found.");

            updated = TaskStateMachine.Transition(current, WorkItemStatus.Assigned)
                with { AssignedAgentId = agentId };
            _tasks[taskId] = updated;
        }

        TaskChanged?.Invoke(updated);
        return updated;
    }

    public WorkItem Transition(
        Guid taskId,
        WorkItemStatus next,
        string? reason = null,
        string? resultSummary = null)
    {
        WorkItem updated;
        lock (_sync)
        {
            if (!_tasks.TryGetValue(taskId, out var current))
                throw new KeyNotFoundException($"Task '{taskId}' was not found.");

            updated = TaskStateMachine.Transition(current, next) with
            {
                BlockReason = next is WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval
                    or WorkItemStatus.Failed ? reason : null,
                ResultSummary = next == WorkItemStatus.Succeeded
                    ? resultSummary
                    : current.ResultSummary
            };
            _tasks[taskId] = updated;
        }

        TaskChanged?.Invoke(updated);
        return updated;
    }
}
