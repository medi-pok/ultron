using Ultron.Core.Agents;
using Ultron.Core.Tasks;

namespace Ultron.Core.Execution;

public enum TaskExecutionOutcome
{
    Succeeded,
    Waiting,
    NeedsApproval,
    Failed
}

public sealed record TaskExecutionResult(
    TaskExecutionOutcome Outcome,
    string? Summary = null,
    string? Reason = null);

public sealed record TaskExecutionContext(
    WorkItem Task,
    AgentProfile Agent,
    DateTimeOffset StartedAtUtc,
    CancellationToken CancellationToken);

/// <summary>
/// A bounded, in-process task capability for one agent role.
/// Implementations should not perform unapproved network, shell, or destructive actions.
/// </summary>
public interface IAgentTaskHandler
{
    AgentRole Role { get; }

    Task<TaskExecutionResult> ExecuteAsync(
        TaskExecutionContext context,
        CancellationToken cancellationToken = default);
}
