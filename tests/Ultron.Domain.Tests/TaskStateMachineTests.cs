using System;
using Ultron.Domain.Tasks;
using Xunit;

namespace Ultron.Domain.Tests
{
    public sealed class TaskStateMachineTests
    {
        [Fact]
        public void RunningTransitionIncrementsAttemptWithoutMutatingOriginal()
        {
            var queued = WorkItem.Create("  Build  ", "  Verify portable core  ", "operator");
            var assigned = TaskStateMachine.Transition(queued, WorkItemStatus.Assigned);
            var running = TaskStateMachine.Transition(assigned, WorkItemStatus.Running);

            Assert.Equal("Build", queued.Title);
            Assert.Equal(WorkItemStatus.Queued, queued.Status);
            Assert.Equal(WorkItemStatus.Assigned, assigned.Status);
            Assert.Equal(WorkItemStatus.Running, running.Status);
            Assert.Equal(1, running.Attempt);
        }

        [Fact]
        public void TerminalTaskCannotBeReopened()
        {
            var item = WorkItem.Create("Task", "Description", "operator");
            var assigned = TaskStateMachine.Transition(item, WorkItemStatus.Assigned);
            var running = TaskStateMachine.Transition(assigned, WorkItemStatus.Running);
            var completed = TaskStateMachine.Transition(running, WorkItemStatus.Succeeded);

            Assert.False(TaskStateMachine.CanTransition(completed.Status, WorkItemStatus.Queued));
            Assert.Throws<InvalidOperationException>(() =>
                TaskStateMachine.Transition(completed, WorkItemStatus.Queued));
        }

        [Fact]
        public void UndefinedTaskStatusIsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new WorkItem(Guid.NewGuid(), "Task", "Description", "operator", DateTimeOffset.UtcNow,
                    status: (WorkItemStatus)999));
        }

        [Fact]
        public void InvalidTaskIdentityIsRejected()
        {
            Assert.Throws<ArgumentException>(() =>
                new WorkItem(Guid.Empty, "Task", "Description", "operator", DateTimeOffset.UtcNow));
        }
    }
}
