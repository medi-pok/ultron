using Ultron.Core.Services;
using Ultron.Core.Tasks;

namespace Ultron.Core.World;

public enum AgentWorldActivity
{
    Idle,
    Walking,
    Working,
    Waiting,
    NeedsApproval,
    Failed
}

/// <summary>
/// Read-only projection of real task lifecycle state for world/UI consumers.
/// It owns no execution authority and cannot submit, assign, or cancel work.
/// </summary>
public sealed record AgentWorldState(
    string AgentId,
    string DisplayName,
    AgentWorldActivity Activity,
    Guid? TaskId,
    string? TaskTitle,
    WorkItemStatus? TaskStatus,
    string? Detail);

/// <summary>
/// Projects TaskOrchestrator events into a thread-safe agent-world snapshot.
/// Consumers should marshal StateChanged onto their UI thread before drawing.
/// </summary>
public sealed class AgentWorldProjection : IDisposable
{
    private readonly TaskOrchestrator _orchestrator;
    private readonly object _sync = new();
    private IReadOnlyDictionary<string, AgentWorldState> _states =
        new Dictionary<string, AgentWorldState>(StringComparer.Ordinal);
    private bool _disposed;

    public AgentWorldProjection(TaskOrchestrator orchestrator)
    {
        ArgumentNullException.ThrowIfNull(orchestrator);
        _orchestrator = orchestrator;
        RebuildSnapshot();
        _orchestrator.TaskChanged += OnTaskChanged;
    }

    public event Action<IReadOnlyCollection<AgentWorldState>>? StateChanged;

    public IReadOnlyCollection<AgentWorldState> Snapshot
    {
        get
        {
            lock (_sync)
                return _states.Values.ToArray();
        }
    }

    private void OnTaskChanged(WorkItem _) => RebuildSnapshot();

    private void RebuildSnapshot()
    {
        var tasks = _orchestrator.Tasks
            .OrderByDescending(task => IsActive(task.Status))
            .ThenByDescending(task => task.CreatedAt)
            .ToArray();
        var next = new Dictionary<string, AgentWorldState>(StringComparer.Ordinal);

        foreach (var agent in _orchestrator.Agents)
        {
            var task = tasks.FirstOrDefault(item =>
                string.Equals(item.AssignedAgentId, agent.Id, StringComparison.Ordinal));
            next[agent.Id] = task is null
                ? new AgentWorldState(agent.Id, agent.DisplayName,
                    AgentWorldActivity.Idle, null, null, null, null)
                : Map(agent.Id, agent.DisplayName, task);
        }

        IReadOnlyCollection<AgentWorldState> snapshot;
        lock (_sync)
        {
            if (_disposed)
                return;
            _states = next;
            snapshot = _states.Values.ToArray();
        }

        StateChanged?.Invoke(snapshot);
    }

    private static bool IsActive(WorkItemStatus status) =>
        status is WorkItemStatus.Assigned or WorkItemStatus.Running
            or WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval;

    private static AgentWorldState Map(string agentId, string name, WorkItem task)
    {
        var activity = task.Status switch
        {
            WorkItemStatus.Assigned => AgentWorldActivity.Walking,
            WorkItemStatus.Running => AgentWorldActivity.Working,
            WorkItemStatus.Waiting => AgentWorldActivity.Waiting,
            WorkItemStatus.NeedsApproval => AgentWorldActivity.NeedsApproval,
            WorkItemStatus.Failed => AgentWorldActivity.Failed,
            _ => AgentWorldActivity.Idle
        };

        var detail = task.BlockReason ?? task.ResultSummary;
        return new AgentWorldState(
            agentId, name, activity, task.Id, task.Title, task.Status, detail);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            _disposed = true;
        }

        _orchestrator.TaskChanged -= OnTaskChanged;
    }
}
