using System;

namespace Ultron.Domain.Tasks
{
    public enum WorkItemStatus
    {
        Queued,
        Planned,
        Assigned,
        Running,
        Waiting,
        NeedsApproval,
        Succeeded,
        Failed,
        Cancelled
    }

    /// <summary>
    /// Immutable task state with no Unity, filesystem, network or .NET Core dependency.
    /// </summary>
    public sealed class WorkItem
    {
        public Guid Id { get; }
        public string Title { get; }
        public string Description { get; }
        public string CreatedBy { get; }
        public DateTimeOffset CreatedAt { get; }
        public string? AssignedAgentId { get; }
        public WorkItemStatus Status { get; }
        public int Attempt { get; }
        public string? ResultSummary { get; }
        public string? BlockReason { get; }
        public Guid? ParentTaskId { get; }
        public int DelegationDepth { get; }

        public WorkItem(
            Guid id,
            string title,
            string description,
            string createdBy,
            DateTimeOffset createdAt,
            string? assignedAgentId = null,
            WorkItemStatus status = WorkItemStatus.Queued,
            int attempt = 0,
            string? resultSummary = null,
            string? blockReason = null,
            Guid? parentTaskId = null,
            int delegationDepth = 0)
        {
            if (id == Guid.Empty) throw new ArgumentException("A task ID is required.", nameof(id));
            if (!Enum.IsDefined(typeof(WorkItemStatus), status)) throw new ArgumentOutOfRangeException(nameof(status));
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A task title is required.", nameof(title));
            if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("A task description is required.", nameof(description));
            if (string.IsNullOrWhiteSpace(createdBy)) throw new ArgumentException("A creator ID is required.", nameof(createdBy));
            if (attempt < 0) throw new ArgumentOutOfRangeException(nameof(attempt));
            if (delegationDepth < 0) throw new ArgumentOutOfRangeException(nameof(delegationDepth));

            Id = id;
            Title = title.Trim();
            Description = description.Trim();
            CreatedBy = createdBy.Trim();
            CreatedAt = createdAt;
            AssignedAgentId = assignedAgentId;
            Status = status;
            Attempt = attempt;
            ResultSummary = resultSummary;
            BlockReason = blockReason;
            ParentTaskId = parentTaskId;
            DelegationDepth = delegationDepth;
        }

        public static WorkItem Create(string title, string description, string createdBy)
        {
            return new WorkItem(Guid.NewGuid(), title, description, createdBy, DateTimeOffset.UtcNow);
        }

        public WorkItem WithState(WorkItemStatus status, int? attempt = null, string? blockReason = null)
        {
            return new WorkItem(
                Id, Title, Description, CreatedBy, CreatedAt, AssignedAgentId,
                status, attempt ?? Attempt, ResultSummary, blockReason,
                ParentTaskId, DelegationDepth);
        }
    }
}
