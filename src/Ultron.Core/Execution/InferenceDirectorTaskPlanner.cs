using System.Text.Json;
using Ultron.Core.AI;
using Ultron.Core.Agents;
using Ultron.Core.Policies;
using Ultron.Core.Tasks;

namespace Ultron.Core.Execution;

public interface IDirectorTaskPlanner
{
    Task<IReadOnlyList<AgentTaskAssignment>> CreatePlanAsync(
        WorkItem directorTask,
        IReadOnlyCollection<AgentProfile> agents,
        AutonomyPolicy policy,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Uses the configured local inference provider to produce a constrained JSON plan.
/// It cannot execute tools or grant capabilities to the specialists.
/// </summary>
public sealed class InferenceDirectorTaskPlanner(IInferenceProvider provider) : IDirectorTaskPlanner
{
    private readonly IInferenceProvider _provider =
        provider ?? throw new ArgumentNullException(nameof(provider));

    public async Task<IReadOnlyList<AgentTaskAssignment>> CreatePlanAsync(
        WorkItem directorTask,
        IReadOnlyCollection<AgentProfile> agents,
        AutonomyPolicy policy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(directorTask);
        ArgumentNullException.ThrowIfNull(agents);
        ArgumentNullException.ThrowIfNull(policy);
        if (!policy.AllowAutomaticPlanning || !policy.AllowAutomaticDelegation)
            throw new InvalidOperationException("Automatic planning and delegation must both be enabled.");

        var eligible = agents
            .Where(agent => agent.Role is not (AgentRole.Director or AgentRole.Inspector))
            .ToArray();
        if (eligible.Length == 0)
            throw new InvalidOperationException("No specialist agents are registered.");

        var agentList = string.Join("\n", eligible.Select(agent =>
            $"- id: {agent.Id}; role: {agent.Role}; skills: {string.Join(", ", agent.Skills)}"));
        var systemPrompt =
            "You are ULTRON's Director. Decompose the goal into independent, bounded specialist tasks. " +
            "Return only valid JSON matching { \"tasks\": [{ \"agentId\": \"...\", \"title\": \"...\", \"description\": \"...\" }] }. " +
            "Use only the exact agent IDs supplied. Do not assign the Director or Inspector; Inspector reviews after all work. " +
            "Do not request external network, shell, software installation, destructive actions or unapproved file access. " +
            "Each task must be independently executable using reasoning over supplied context only. Do not invent access or evidence.";
        var userPrompt =
            $"GOAL\n{directorTask.Title}\n{directorTask.Description}\n\n" +
            $"AVAILABLE SPECIALISTS\n{agentList}\n\n" +
            $"Maximum specialist tasks: {policy.MaxDelegatedTasksPerTask}. " +
            "Prefer the smallest useful plan and avoid duplicate assignments.";

        var response = await _provider.GenerateAsync(
            new InferenceRequest("director", systemPrompt, userPrompt, 1200),
            cancellationToken).ConfigureAwait(false);
        var json = ExtractJson(response.Text);
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("tasks", out var tasksElement)
            || tasksElement.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("Director response did not contain a tasks array.");

        var byId = eligible.ToDictionary(agent => agent.Id, StringComparer.Ordinal);
        var assignments = new List<AgentTaskAssignment>();
        foreach (var item in tasksElement.EnumerateArray())
        {
            if (assignments.Count >= policy.MaxDelegatedTasksPerTask)
                throw new InvalidOperationException("Director plan exceeds MaxDelegatedTasksPerTask.");
            var agentId = RequiredString(item, "agentId");
            var title = RequiredString(item, "title");
            var description = RequiredString(item, "description");
            if (!byId.ContainsKey(agentId))
                throw new InvalidOperationException($"Director selected an unavailable specialist: '{agentId}'.");
            assignments.Add(new AgentTaskAssignment(agentId, title, description));
        }

        if (assignments.Count == 0)
            throw new InvalidOperationException("Director returned an empty delegation plan.");
        return assignments;
    }

    private static string RequiredString(JsonElement item, string name)
    {
        if (!item.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidOperationException($"Director plan item is missing '{name}'.");
        return value.GetString()!.Trim();
    }

    private static string ExtractJson(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("Director returned an empty plan.");
        var trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLine = trimmed.IndexOf('\n');
            var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (firstLine >= 0 && lastFence > firstLine)
                trimmed = trimmed[(firstLine + 1)..lastFence].Trim();
        }

        // Search balanced object candidates so braces in surrounding prose do not
        // swallow the actual JSON payload. Ignore non-JSON brace examples.
        for (var start = trimmed.IndexOf('{'); start >= 0; start = trimmed.IndexOf('{', start + 1))
        {
            var depth = 0;
            var inString = false;
            var escaped = false;
            for (var index = start; index < trimmed.Length; index++)
            {
                var character = trimmed[index];
                if (inString)
                {
                    if (escaped)
                        escaped = false;
                    else if (character == '\\\\')
                        escaped = true;
                    else if (character == '"')
                        inString = false;
                    continue;
                }

                if (character == '"')
                {
                    inString = true;
                    continue;
                }

                if (character == '{')
                    depth++;
                else if (character == '}' && --depth == 0)
                {
                    var candidate = trimmed[start..(index + 1)];
                    try
                    {
                        using var document = JsonDocument.Parse(candidate);
                        if (document.RootElement.ValueKind == JsonValueKind.Object)
                            return candidate;
                    }
                    catch (JsonException)
                    {
                        // A prose brace group is not the requested JSON object; try the next one.
                    }
                    break;
                }
            }
        }

        throw new InvalidOperationException("Director response did not contain a valid JSON object.");
    }
}

/// <summary>Runs Director planning, bounded specialist execution and Inspector review.</summary>
public sealed class DirectorDelegationService(
    IDirectorTaskPlanner planner,
    AgentDelegationCoordinator coordinator,
    Ultron.Core.Services.TaskOrchestrator orchestrator,
    AutonomyPolicy policy)
{
    public async Task<DelegationExecutionResult> ExecuteAsync(
        Guid directorTaskId,
        CancellationToken cancellationToken = default)
    {
        var parent = orchestrator.GetTask(directorTaskId);
        if (parent.Status != WorkItemStatus.Assigned
            || string.IsNullOrWhiteSpace(parent.AssignedAgentId)
            || orchestrator.GetAgent(parent.AssignedAgentId).Role != AgentRole.Director)
            throw new InvalidOperationException("The task must be assigned to the Director.");

        orchestrator.Transition(directorTaskId, WorkItemStatus.Running);
        try
        {
            var plan = await planner.CreatePlanAsync(
                parent, orchestrator.Agents, policy, cancellationToken).ConfigureAwait(false);
            return await coordinator.ExecutePlanAsync(
                directorTaskId, plan, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var current = orchestrator.GetTask(directorTaskId);
            if (current.Status == WorkItemStatus.Running)
                current = orchestrator.Transition(directorTaskId, WorkItemStatus.Cancelled);
            return new DelegationExecutionResult(current, [], null, "Director planning was cancelled.");
        }
        catch (Exception exception)
        {
            var current = orchestrator.GetTask(directorTaskId);
            if (current.Status == WorkItemStatus.Running)
                current = orchestrator.Transition(
                    directorTaskId, WorkItemStatus.Failed, $"Director planning failed: {exception.Message}");
            return new DelegationExecutionResult(current, [], null,
                $"Director could not create a valid delegation plan: {exception.Message}");
        }
    }
}
