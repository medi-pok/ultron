using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class AgentDelegationCoordinatorTests
{
    [Fact]
    public async Task DirectorDelegatesParallelSpecialistTasksThenInspectorReviews()
    {
        var orchestrator = CreateOrchestrator(out var parent);
        var policy = new AutonomyPolicy { MaxActiveTasks = 2, MaxDelegatedTasksPerTask = 4 };
        var engine = CreateEngine(orchestrator, policy);
        var coordinator = new AgentDelegationCoordinator(orchestrator, engine, policy);

        var result = await coordinator.ExecutePlanAsync(parent.Id,
        [
            new AgentTaskAssignment("researcher", "Research topic", "Summarize the supplied topic."),
            new AgentTaskAssignment("engineer", "Review architecture", "Assess the supplied architecture.")
        ]);

        Assert.Equal(WorkItemStatus.Succeeded, result.ParentTask.Status);
        Assert.Equal(2, result.SpecialistTasks.Count);
        Assert.All(result.SpecialistTasks, task => Assert.Equal(WorkItemStatus.Succeeded, task.Status));
        var inspectorTask = Assert.IsType<WorkItem>(result.InspectorTask);
        Assert.Equal("inspector", inspectorTask.AssignedAgentId);
        Assert.Equal(WorkItemStatus.Succeeded, inspectorTask.Status);
        Assert.All(result.SpecialistTasks, task =>
        {
            Assert.Equal(parent.Id, task.ParentTaskId);
            Assert.Equal(1, task.DelegationDepth);
        });
        Assert.Contains("Inspector review", result.ParentTask.ResultSummary!);
    }

    [Fact]
    public void AssignedChildBatchValidationFailureLeavesParentAndChildrenUnchanged()
    {
        var orchestrator = CreateOrchestrator(out var parent);

        Assert.Throws<KeyNotFoundException>(() => orchestrator.CreateAssignedChildTasks(
            parent.Id,
            new[]
            {
                ("researcher", "Valid first child", "This child must not be committed."),
                ("missing-agent", "Invalid second child", "The missing agent must abort the entire batch.")
            }));

        Assert.Single(orchestrator.Tasks);
        Assert.Equal(WorkItemStatus.Assigned, orchestrator.GetTask(parent.Id).Status);
    }

    [Fact]
    public async Task DelegationRejectsPlansAboveConfiguredLimitBeforeCreatingChildren()
    {
        var orchestrator = CreateOrchestrator(out var parent);
        var policy = new AutonomyPolicy { MaxDelegatedTasksPerTask = 1 };
        var coordinator = new AgentDelegationCoordinator(
            orchestrator, CreateEngine(orchestrator, policy), policy);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.ExecutePlanAsync(parent.Id,
            [
                new AgentTaskAssignment("researcher", "One", "First."),
                new AgentTaskAssignment("engineer", "Two", "Second.")
            ]));

        Assert.Single(orchestrator.Tasks);
        Assert.Equal(WorkItemStatus.Assigned, orchestrator.GetTask(parent.Id).Status);
    }

    [Fact]
    public async Task DelegationRejectsNonDirectorParent()
    {
        var orchestrator = new TaskOrchestrator();
        Register(orchestrator, "researcher", AgentRole.Researcher);
        Register(orchestrator, "inspector", AgentRole.Inspector);
        var parent = orchestrator.Submit("Not a Director task", "Test.");
        orchestrator.Assign(parent.Id, "researcher");
        var policy = new AutonomyPolicy();
        var coordinator = new AgentDelegationCoordinator(
            orchestrator, CreateEngine(orchestrator, policy), policy);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.ExecutePlanAsync(parent.Id,
                [new AgentTaskAssignment("researcher", "Child", "Test.")]));
    }

    [Fact]
    public async Task FailedSpecialistCancelsRunningSiblingBeforeReturning()
    {
        var orchestrator = CreateOrchestrator(out var parent);
        var siblingStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new AutonomyPolicy { MaxActiveTasks = 2 };
        var engine = new TaskExecutionEngine(
            orchestrator,
            policy,
            [
                new FailAfterSiblingStartsHandler(siblingStarted),
                new CancellableSiblingHandler(siblingStarted)
            ]);
        var coordinator = new AgentDelegationCoordinator(orchestrator, engine, policy);

        var result = await coordinator.ExecutePlanAsync(parent.Id,
        [
            new AgentTaskAssignment("researcher", "Failing specialist", "Return a controlled failure."),
            new AgentTaskAssignment("engineer", "Long-running specialist", "Wait for cancellation.")
        ]).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(WorkItemStatus.Failed, result.ParentTask.Status);
        Assert.Contains(result.SpecialistTasks, task => task.Status == WorkItemStatus.Failed);
        Assert.Contains(result.SpecialistTasks, task => task.Status == WorkItemStatus.Cancelled);
        Assert.Null(result.InspectorTask);
    }

    [Fact]
    public async Task UnexpectedSpecialistExceptionCancelsRunningSibling()
    {
        var orchestrator = CreateOrchestrator(out var parent);
        var siblingStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var policy = new AutonomyPolicy { MaxActiveTasks = 2 };
        // Engineer starts first; Researcher deliberately has no registered handler.
        var engine = new TaskExecutionEngine(
            orchestrator,
            policy,
            [new CancellableSiblingHandler(siblingStarted)]);
        var coordinator = new AgentDelegationCoordinator(orchestrator, engine, policy);

        var result = await coordinator.ExecutePlanAsync(parent.Id,
        [
            new AgentTaskAssignment("engineer", "Long-running specialist", "Wait for cancellation."),
            new AgentTaskAssignment("researcher", "Missing handler", "Trigger an executor setup failure.")
        ]).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(siblingStarted.Task.IsCompleted);
        Assert.Equal(WorkItemStatus.Failed, result.ParentTask.Status);
        Assert.Equal("Specialist execution failed due to an internal error.", result.ParentTask.BlockReason);
        Assert.Contains(result.SpecialistTasks, task => task.Status == WorkItemStatus.Cancelled);
        Assert.Null(result.InspectorTask);
    }

    [Fact]
    public void ChildTaskMustIncrementItsParentsDelegationDepth()
    {
        var orchestrator = CreateOrchestrator(out var parent);
        var child = orchestrator.Submit(
            "Child", "Valid depth.", "director", parent.Id, 1);

        Assert.Equal(1, child.DelegationDepth);
        Assert.Throws<ArgumentException>(() => orchestrator.Submit(
            "Grandchild with invalid depth", "Depth must be two.", "director", child.Id, 1));
    }

    [Fact]
    public void LegacyTaskMutationAndTenFieldDeconstructionSignaturesRemainAvailable()
    {
        Assert.NotNull(typeof(TaskOrchestrator).GetMethod(
            nameof(TaskOrchestrator.Submit),
            new[] { typeof(string), typeof(string), typeof(string) }));
        Assert.NotNull(typeof(TaskOrchestrator).GetMethod(
            nameof(TaskOrchestrator.Transition),
            new[] { typeof(Guid), typeof(WorkItemStatus), typeof(string) }));

        var orchestrator = new TaskOrchestrator();
        var task = orchestrator.Submit("Legacy call", "Compatibility check.", "legacy");
        var (id, title, description, createdBy, createdAt, assignedAgentId,
            status, attempt, resultSummary, blockReason) = task;

        Assert.Equal(task.Id, id);
        Assert.Equal(task.Title, title);
        Assert.Equal(task.Description, description);
        Assert.Equal("legacy", createdBy);
        Assert.Equal(task.CreatedAt, createdAt);
        Assert.Null(assignedAgentId);
        Assert.Equal(WorkItemStatus.Queued, status);
        Assert.Equal(0, attempt);
        Assert.Null(resultSummary);
        Assert.Null(blockReason);
    }


    private static TaskOrchestrator CreateOrchestrator(out WorkItem parent)
    {
        var orchestrator = new TaskOrchestrator();
        Register(orchestrator, "director", AgentRole.Director);
        Register(orchestrator, "researcher", AgentRole.Researcher);
        Register(orchestrator, "engineer", AgentRole.Engineer);
        Register(orchestrator, "inspector", AgentRole.Inspector);
        parent = orchestrator.Submit("Coordinate project", "Delegate specialist work.");
        orchestrator.Assign(parent.Id, "director");
        return orchestrator;
    }

    private static void Register(TaskOrchestrator orchestrator, string id, AgentRole role) =>
        orchestrator.RegisterAgent(new AgentProfile(
            id, role.ToString(), role, [role.ToString()], new HashSet<string>()));

    private static TaskExecutionEngine CreateEngine(TaskOrchestrator orchestrator, AutonomyPolicy policy) =>
        new(orchestrator, policy,
        [
            new SuccessHandler(AgentRole.Researcher),
            new SuccessHandler(AgentRole.Engineer),
            new SuccessHandler(AgentRole.Inspector)
        ]);

    private sealed class FailAfterSiblingStartsHandler(
        TaskCompletionSource<bool> siblingStarted) : IAgentTaskHandler
    {
        public AgentRole Role => AgentRole.Researcher;

        public async Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            await siblingStarted.Task.WaitAsync(cancellationToken);
            return new TaskExecutionResult(
                TaskExecutionOutcome.Failed,
                Reason: "Controlled specialist failure.");
        }
    }

    private sealed class CancellableSiblingHandler(
        TaskCompletionSource<bool> siblingStarted) : IAgentTaskHandler
    {
        public AgentRole Role => AgentRole.Engineer;

        public async Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            siblingStarted.TrySetResult(true);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new TaskExecutionResult(
                TaskExecutionOutcome.Succeeded, "Unexpected completion.");
        }
    }

    private sealed class SuccessHandler(AgentRole role) : IAgentTaskHandler
    {
        public AgentRole Role { get; } = role;
        public Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new TaskExecutionResult(
                TaskExecutionOutcome.Succeeded, $"{Role} completed: {context.Task.Title}"));
        }
    }
}
