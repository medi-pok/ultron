using System;
using System.Collections.Generic;

namespace Ultron.Domain.Tasks
{
    public static class TaskStateMachine
    {
        private static readonly IDictionary<WorkItemStatus, WorkItemStatus[]> Allowed =
            new Dictionary<WorkItemStatus, WorkItemStatus[]>
            {
                { WorkItemStatus.Queued, new[] { WorkItemStatus.Planned, WorkItemStatus.Assigned, WorkItemStatus.Waiting, WorkItemStatus.Cancelled } },
                { WorkItemStatus.Planned, new[] { WorkItemStatus.Assigned, WorkItemStatus.Waiting, WorkItemStatus.Cancelled } },
                { WorkItemStatus.Assigned, new[] { WorkItemStatus.Running, WorkItemStatus.Waiting, WorkItemStatus.NeedsApproval, WorkItemStatus.Cancelled } },
                { WorkItemStatus.Running, new[] { WorkItemStatus.Waiting, WorkItemStatus.NeedsApproval, WorkItemStatus.Succeeded, WorkItemStatus.Failed, WorkItemStatus.Cancelled } },
                { WorkItemStatus.Waiting, new[] { WorkItemStatus.Assigned, WorkItemStatus.Running, WorkItemStatus.NeedsApproval, WorkItemStatus.Failed, WorkItemStatus.Cancelled } },
                { WorkItemStatus.NeedsApproval, new[] { WorkItemStatus.Assigned, WorkItemStatus.Waiting, WorkItemStatus.Cancelled } },
                { WorkItemStatus.Failed, new[] { WorkItemStatus.Queued, WorkItemStatus.Cancelled } },
                { WorkItemStatus.Succeeded, new WorkItemStatus[0] },
                { WorkItemStatus.Cancelled, new WorkItemStatus[0] }
            };

        public static bool CanTransition(WorkItemStatus current, WorkItemStatus next)
        {
            WorkItemStatus[] permitted;
            return Allowed.TryGetValue(current, out permitted) && Array.IndexOf(permitted, next) >= 0;
        }

        public static WorkItem Transition(WorkItem item, WorkItemStatus next)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (!CanTransition(item.Status, next))
                throw new InvalidOperationException("Task cannot transition from " + item.Status + " to " + next + ".");

            var attempt = next == WorkItemStatus.Running ? item.Attempt + 1 : item.Attempt;
            var reason = next == WorkItemStatus.Waiting ? item.BlockReason : null;
            return item.WithState(next, attempt, reason);
        }
    }
}
