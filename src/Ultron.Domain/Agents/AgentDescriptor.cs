using System;
using System.Collections.Generic;

namespace Ultron.Domain.Agents
{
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

    /// <summary>
    /// Immutable, engine-independent agent identity and capability declaration.
    /// Tool IDs are descriptive only until an application-layer capability gate enforces them.
    /// </summary>
    public sealed class AgentDescriptor
    {
        public string Id { get; }
        public string DisplayName { get; }
        public AgentRole Role { get; }
        public IReadOnlyList<string> Skills { get; }
        public IReadOnlyCollection<string> AllowedToolIds { get; }

        public AgentDescriptor(
            string id,
            string displayName,
            AgentRole role,
            IReadOnlyList<string> skills,
            IReadOnlyCollection<string> allowedToolIds)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("An agent ID is required.", nameof(id));
            if (string.IsNullOrWhiteSpace(displayName))
                throw new ArgumentException("An agent display name is required.", nameof(displayName));
            if (skills == null)
                throw new ArgumentNullException(nameof(skills));
            if (allowedToolIds == null)
                throw new ArgumentNullException(nameof(allowedToolIds));

            Id = id.Trim();
            DisplayName = displayName.Trim();
            Role = role;
            Skills = new List<string>(skills).AsReadOnly();
            AllowedToolIds = new List<string>(allowedToolIds).AsReadOnly();
        }
    }
}
