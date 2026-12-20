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
}
