using Ultron.Core.Agents;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Core.Tasks;

namespace Ultron.Core.Execution;

public sealed record AgentTaskAssignment(string AgentId, string Title, string Description);

public sealed record DelegationExecutionResult(
    WorkItem ParentTask,
    IReadOnlyList<WorkItem> SpecialistTasks,
    WorkItem? InspectorTask,
    string Summary);

/// <summary>
/// Executes a Director-approved specialist plan and then routes the results to Inspector.
/// It only uses registered agents and the existing bounded TaskExecutionEngine.
/// </summary>
public sealed class AgentDelegationCoordinator
{
    private readonly TaskOrchestrator _orchestrator;
    private readonly TaskExecutionEngine _engine;
    private readonly AutonomyPolicy _policy;
    private readonly string _inspectorAgentId;

    public AgentDelegationCoordinator(
        TaskOrchestrator orchestrator,
        TaskExecutionEngine engine,
        AutonomyPolicy policy,
        string inspectorAgentId = "inspector")
    {
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        _inspectorAgentId = string.IsNullOrWhiteSpace(inspectorAgentId)
            ? throw new ArgumentException("Inspector agent ID is required.", nameof(inspectorAgentId))
            : inspectorAgentId;
    }

    public async Task<DelegationExecutionResult> ExecutePlanAsync(
        Guid directorTaskId,
        IReadOnlyList<AgentTaskAssignment> assignments,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        if (!_policy.AllowAutomaticDelegation)
            throw new InvalidOperationException("Automatic delegation is disabled by policy.");
        if (assignments.Count == 0)
            throw new ArgumentException("A delegation plan must contain at least one specialist task.", nameof(assignments));
        if (assignments.Count > _policy.MaxDelegatedTasksPerTask)
            throw new InvalidOperationException("The delegation plan exceeds MaxDelegatedTasksPerTask.");

        var parent = _orchestrator.GetTask(directorTaskId);
        if (parent.Status is not (WorkItemStatus.Assigned or WorkItemStatus.Running)
            || string.IsNullOrWhiteSpace(parent.AssignedAgentId))
            throw new InvalidOperationException("The Director task must be assigned or running before delegation.");
        if (_orchestrator.GetAgent(parent.AssignedAgentId).Role != AgentRole.Director)
            throw new InvalidOperationException("Only a Director-assigned task can create specialist work.");
        if (parent.DelegationDepth >= _policy.MaxDelegationDepth)
            throw new InvalidOperationException("The maximum delegation depth has been reached.");

        var inspector = _orchestrator.GetAgent(_inspectorAgentId);
        if (inspector.Role != AgentRole.Inspector)
            throw new InvalidOperationException("The configured reviewer must have the Inspector role.");

        var validated = assignments.Select(assignment =>
        {
            if (assignment is null)
                throw new ArgumentException("Delegation assignments cannot contain null entries.", nameof(assignments));
            if (string.IsNullOrWhiteSpace(assignment.Title) || string.IsNullOrWhiteSpace(assignment.Description))
                throw new ArgumentException("Every delegated task needs a title and description.", nameof(assignments));
            var agent = _orchestrator.GetAgent(assignment.AgentId);
            if (agent.Role is AgentRole.Director or AgentRole.Inspector)
                throw new InvalidOperationException("Director and Inspector roles are reserved for coordination and review.");
            return (Assignment: assignment, Agent: agent);
        }).ToArray();

        var runningParent = parent.Status == WorkItemStatus.Running
            ? parent
            : _orchestrator.Transition(directorTaskId, WorkItemStatus.Running);
        var childTasks = new List<WorkItem>(validated.Length);
        foreach (var item in validated)
        {
            var child = _orchestrator.Submit(
                item.Assignment.Title.Trim(),
                item.Assignment.Description.Trim(),
                runningParent.AssignedAgentId!,
                runningParent.Id,
                runningParent.DelegationDepth + 1);
            childTasks.Add(_orchestrator.Assign(child.Id, item.Agent.Id));
        }

        WorkItem[] completed;
        try
        {
            using var specialistCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            completed = await Task.WhenAll(childTasks.Select(async task =>
            {
                try
                {
                    var result = await _engine.ExecuteAsync(
                        task.Id, specialistCancellation.Token).ConfigureAwait(false);
                    if (result.Status != WorkItemStatus.Succeeded)
                        specialistCancellation.Cancel();
                    return result;
                }
                catch
                {
                    // An unexpected executor exception must stop sibling work immediately.
                    specialistCancellation.Cancel();
                    throw;
                }
            })).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var current = _orchestrator.GetTask(directorTaskId);
            if (current.Status == WorkItemStatus.Running)
                current = _orchestrator.Transition(directorTaskId, WorkItemStatus.Cancelled);
            return new DelegationExecutionResult(current, _orchestrator.Tasks
                .Where(task => task.ParentTaskId == directorTaskId).ToArray(), null,
                "Delegation was cancelled.");
        }
        catch (Exception exception)
        {
            var current = _orchestrator.GetTask(directorTaskId);
            if (current.Status == WorkItemStatus.Running)
                current = _orchestrator.Transition(
                    directorTaskId, WorkItemStatus.Failed,
                    "Specialist execution failed due to an internal error. See restricted diagnostic logs.");
            return new DelegationExecutionResult(current, _orchestrator.Tasks
                .Where(task => task.ParentTaskId == directorTaskId).ToArray(), null,
                "Specialist execution failed unexpectedly; Inspector review was skipped.");
        }

        var failed = completed.FirstOrDefault(task => task.Status == WorkItemStatus.Failed);
        var blocked = completed.FirstOrDefault(task =>
            task.Status is WorkItemStatus.NeedsApproval or WorkItemStatus.Waiting or WorkItemStatus.Cancelled);
        if (failed is not null)
        {
            var parentFailed = _orchestrator.Transition(
                directorTaskId, WorkItemStatus.Failed,
                $"Specialist '{failed.AssignedAgentId}' failed: {failed.BlockReason}");
            return new DelegationExecutionResult(parentFailed, completed, null,
                "One or more specialist tasks failed; Inspector review was skipped.");
        }
        if (blocked is not null)
        {
            var next = blocked.Status switch
            {
                WorkItemStatus.NeedsApproval => WorkItemStatus.NeedsApproval,
                WorkItemStatus.Waiting => WorkItemStatus.Waiting,
                _ => WorkItemStatus.Cancelled
            };
            var parentBlocked = _orchestrator.Transition(
                directorTaskId, next,
                $"Specialist '{blocked.AssignedAgentId}' is {blocked.Status}: {blocked.BlockReason}");
            return new DelegationExecutionResult(parentBlocked, completed, null,
                "Delegation is blocked; resolve the specialist task before review.");
        }

        var reviewDescription = BuildReviewBrief(runningParent, completed);
        var review = _orchestrator.Submit(
            $"Review: {runningParent.Title}",
            reviewDescription,
            runningParent.AssignedAgentId!,
            runningParent.Id,
            runningParent.DelegationDepth + 1);
        review = _orchestrator.Assign(review.Id, inspector.Id);
        WorkItem reviewed;
        try
        {
            reviewed = await _engine.ExecuteAsync(review.Id, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var currentReview = _orchestrator.GetTask(review.Id);
            if (currentReview.Status is WorkItemStatus.Assigned or WorkItemStatus.Running)
                currentReview = _orchestrator.Transition(review.Id, WorkItemStatus.Cancelled);

            var currentParent = _orchestrator.GetTask(directorTaskId);
            if (currentParent.Status == WorkItemStatus.Running)
                currentParent = _orchestrator.Transition(directorTaskId, WorkItemStatus.Cancelled);
            return new DelegationExecutionResult(
                currentParent, completed, currentReview, "Inspector review was cancelled.");
        }
        catch (Exception exception)
        {
            var currentReview = _orchestrator.GetTask(review.Id);
            if (currentReview.Status is WorkItemStatus.Assigned or WorkItemStatus.Running)
                currentReview = _orchestrator.Transition(
                    review.Id, WorkItemStatus.Failed, "Inspector execution failed due to an internal error. See restricted diagnostic logs.");

            var currentParent = _orchestrator.GetTask(directorTaskId);
            if (currentParent.Status == WorkItemStatus.Running)
                currentParent = _orchestrator.Transition(
                    directorTaskId, WorkItemStatus.Failed, "Inspector execution failed due to an internal error. See restricted diagnostic logs.");
            return new DelegationExecutionResult(
                currentParent, completed, currentReview, "Inspector review failed unexpectedly.");
        }

        if (reviewed.Status != WorkItemStatus.Succeeded)
        {
            var parentReviewBlocked = _orchestrator.Transition(
                directorTaskId,
                reviewed.Status == WorkItemStatus.NeedsApproval ? WorkItemStatus.NeedsApproval :
                reviewed.Status == WorkItemStatus.Waiting ? WorkItemStatus.Waiting :
                reviewed.Status == WorkItemStatus.Cancelled ? WorkItemStatus.Cancelled : WorkItemStatus.Failed,
                $"Inspector review did not complete: {reviewed.BlockReason}");
            return new DelegationExecutionResult(parentReviewBlocked, completed, reviewed,
                "Specialist work completed, but Inspector review did not succeed.");
        }

        var summary = $"Completed {completed.Length} specialist task(s). Inspector review: {reviewed.ResultSummary}";
        var parentSucceeded = _orchestrator.Transition(
            directorTaskId, WorkItemStatus.Succeeded, null, summary);
        return new DelegationExecutionResult(parentSucceeded, completed, reviewed, summary);
    }

    private static string BuildReviewBrief(WorkItem parent, IReadOnlyList<WorkItem> tasks)
    {
        var lines = tasks.Select(task =>
            $"- {task.Title} (agent: {task.AssignedAgentId}, status: {task.Status})\n  Result: {task.ResultSummary}");
        return $"Review the specialist results for the Director task '{parent.Title}'. " +
            "Check consistency, completeness, unsupported claims and obvious conflicts. " +
            "Return a concise review with limitations; do not claim independent tests or source access.\n\n" +
            string.Join("\n", lines);
    }
}