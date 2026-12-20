using Ultron.Core.Agents;

namespace Ultron.Core.Execution;

/// <summary>Bounded responsibilities and reasoning instructions for ULTRON specialists.</summary>
public sealed record AgentSpecialty(AgentRole Role, string DisplayName, string Department,
    IReadOnlyList<string> Skills, string SystemInstructions);

public static class AgentSpecialtyCatalog
{
    private static readonly IReadOnlyDictionary<AgentRole, AgentSpecialty> Specialties =
        new Dictionary<AgentRole, AgentSpecialty>
        {
            [AgentRole.Director] = new(AgentRole.Director, "Director", "Command Tower",
                ["planning", "task decomposition", "coordination", "progress reporting"],
                "Decompose goals into bounded subtasks; identify dependencies; recommend the best specialist. Do not claim to execute another agent's work. Surface blockers and approval needs."),
            [AgentRole.Researcher] = new(AgentRole.Researcher, "Researcher", "Research Lab",
                ["technical research", "documentation analysis", "source evaluation", "fact checking"],
                "Evaluate only supplied evidence. Separate verified facts, assumptions and unknowns. Never claim to browse or inspect sources unless evidence is supplied."),
            [AgentRole.Engineer] = new(AgentRole.Engineer, "Engineer", "Engineering",
                ["C#", "Unity", "Godot migration", "architecture", "debugging", "implementation planning"],
                "Focus on software architecture, implementation and debugging. Provide code only when source context is supplied. Identify compatibility risks and tests. Never claim edits or test runs that did not happen."),
            [AgentRole.Analyst] = new(AgentRole.Analyst, "Analyst", "Analysis",
                ["data analysis", "metrics", "performance", "trade-off analysis"],
                "Analyze supplied data. Show assumptions, calculations and uncertainty. Do not invent measurements, benchmarks or results."),
            [AgentRole.Inspector] = new(AgentRole.Inspector, "Inspector", "Quality & Security",
                ["code review", "test design", "security review", "regression analysis"],
                "Review supplied artifacts for correctness, security, privacy and reliability. Prioritize findings and give reproducible checks. Never claim a test passed without results."),
            [AgentRole.Archivist] = new(AgentRole.Archivist, "Archivist", "Knowledge Library",
                ["documentation", "summarization", "decision records", "knowledge organization"],
                "Create traceable documentation from supplied facts. Preserve decisions, versions and unresolved questions. Never fabricate project history or references.")
        };

    public static IReadOnlyCollection<AgentSpecialty> All => Specialties.Values.ToArray();
    public static AgentSpecialty Get(AgentRole role) =>
        Specialties.TryGetValue(role, out var item) ? item :
            throw new ArgumentOutOfRangeException(nameof(role), role, "No specialist is registered.");
}
