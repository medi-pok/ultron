using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class TaskStateMachineTests
{
    [Fact]
    public void QueuedTaskCanBeAssigned() =>
        Assert.True(TaskStateMachine.CanTransition(WorkItemStatus.Queued, WorkItemStatus.Assigned));

    [Fact]
    public void SucceededTaskIsTerminal() =>
        Assert.False(TaskStateMachine.CanTransition(WorkItemStatus.Succeeded, WorkItemStatus.Queued));

    [Fact]
    public void InvalidTransitionThrows()
    {
        var task = WorkItem.Create("Test", "Test task", "test");
        Assert.Throws<InvalidOperationException>(() =>
            TaskStateMachine.Transition(task, WorkItemStatus.Succeeded));
    }

    [Fact]
    public void StartingTaskIncrementsAttemptCount()
    {
        var task = WorkItem.Create("Test", "Test task", "test");
        var assigned = TaskStateMachine.Transition(task, WorkItemStatus.Assigned);
        var running = TaskStateMachine.Transition(assigned, WorkItemStatus.Running);
        Assert.Equal(1, running.Attempt);
    }
    [Fact]
    public void CoreStatusMappingMatchesDomainTransitionsWithoutOrdinalCasts()
    {
        var cases = new[]
        {
            (WorkItemStatus.Queued, WorkItemStatus.Assigned),
            (WorkItemStatus.Queued, WorkItemStatus.Waiting),
            (WorkItemStatus.Planned, WorkItemStatus.Waiting),
            (WorkItemStatus.Planned, WorkItemStatus.Assigned),
            (WorkItemStatus.Assigned, WorkItemStatus.Running),
            (WorkItemStatus.Running, WorkItemStatus.Succeeded),
            (WorkItemStatus.Waiting, WorkItemStatus.Assigned),
            (WorkItemStatus.NeedsApproval, WorkItemStatus.Assigned),
            (WorkItemStatus.NeedsApproval, WorkItemStatus.Waiting),
            (WorkItemStatus.Failed, WorkItemStatus.Queued),
            (WorkItemStatus.Assigned, WorkItemStatus.Waiting),
            (WorkItemStatus.Running, WorkItemStatus.Failed),
            (WorkItemStatus.Running, WorkItemStatus.Cancelled)
        };

        foreach (var (current, next) in cases)
        {
            Assert.True(TaskStateMachine.CanTransition(current, next));
            var item = new WorkItem(
                Guid.NewGuid(), "Mapping", "Mapping test", "tests",
                DateTimeOffset.UtcNow, Status: current);
            var transitioned = TaskStateMachine.Transition(item, next);
            Assert.Equal(next, transitioned.Status);
        }
    }

    [Fact]
    public void UnknownCoreStatusIsRejectedRatherThanSilentlyCast()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TaskStateMachine.CanTransition((WorkItemStatus)999, WorkItemStatus.Assigned));
    }

}
