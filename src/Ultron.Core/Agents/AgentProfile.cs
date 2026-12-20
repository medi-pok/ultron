namespace Ultron.Core.Agents;

public enum AgentRole
{
    Director,
    Researcher,
    Engineer,
    Analyst,
    Inspector,
    Archivist
}

public enum AgentAvailability
{
    Offline,
    Idle,
    Working,
    Waiting,
    NeedsApproval,
    Error
}

public sealed record AgentProfile(
    string Id,
    string DisplayName,
    AgentRole Role,
    IReadOnlyList<string> Skills,
    IReadOnlySet<string> AllowedToolIds);
