using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class TaskExecutionEngineTests
{
    [Fact]
    public async Task ExecuteAsyncRunsAssignedTaskAndStoresResult()
    {
        var orchestrator = CreateOrchestrator(out var task);
        var handler = new FakeHandler(
            AgentRole.Researcher,
            new TaskExecutionResult(TaskExecutionOutcome.Succeeded, "Research completed."));
        var engine = new TaskExecutionEngine(
            orchestrator, new AutonomyPolicy(), [handler]);

        var result = await engine.ExecuteAsync(task.Id);

        Assert.Equal(WorkItemStatus.Succeeded, result.Status);
        Assert.Equal("Research completed.", result.ResultSummary);
        Assert.Equal(1, result.Attempt);
        Assert.Equal(WorkItemStatus.Succeeded, orchestrator.GetTask(task.Id).Status);
    }

    [Fact]
    public async Task ExecuteAsyncPreservesApprovalGate()
    {
        var orchestrator = CreateOrchestrator(out var task);
        var handler = new FakeHandler(
            AgentRole.Researcher,
            new TaskExecutionResult(
                TaskExecutionOutcome.NeedsApproval,
                Reason: "This operation needs operator approval."));
        var engine = new TaskExecutionEngine(
            orchestrator, new AutonomyPolicy(), [handler]);

        var result = await engine.ExecuteAsync(task.Id);

        Assert.Equal(WorkItemStatus.NeedsApproval, result.Status);
        Assert.Equal("This operation needs operator approval.", result.BlockReason);
    }

    [Fact]
    public async Task ExecuteAsyncRecordsHandlerFailure()
    {
        var orchestrator = CreateOrchestrator(out var task);
        var handler = new ThrowingHandler(AgentRole.Researcher);
        var engine = new TaskExecutionEngine(
            orchestrator, new AutonomyPolicy(), [handler]);

        var result = await engine.ExecuteAsync(task.Id);

        Assert.Equal(WorkItemStatus.Failed, result.Status);
        Assert.DoesNotContain("test failure", result.BlockReason);
        Assert.Equal("Execution failed due to an internal error.", result.BlockReason);
    }

    [Fact]
    public async Task ExecuteAsyncRejectsUnassignedTask()
    {
        var orchestrator = new TaskOrchestrator();
        var task = orchestrator.Submit("Research", "Summarize the source.");
        var engine = new TaskExecutionEngine(
            orchestrator, new AutonomyPolicy(),
            [new FakeHandler(
                AgentRole.Researcher,
                new TaskExecutionResult(TaskExecutionOutcome.Succeeded, "Done."))]);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => engine.ExecuteAsync(task.Id));
    }

    [Fact]
    public async Task ExecuteAsyncCancelsAssignedTaskWhenTokenIsAlreadyCancelled()
    {
        var orchestrator = CreateOrchestrator(out var task);
        var engine = new TaskExecutionEngine(
            orchestrator,
            new AutonomyPolicy(),
            [new FakeHandler(
                AgentRole.Researcher,
                new TaskExecutionResult(TaskExecutionOutcome.Succeeded, "Should not run."))]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = await engine.ExecuteAsync(task.Id, cancellation.Token);

        Assert.Equal(WorkItemStatus.Cancelled, result.Status);
        Assert.Equal(0, result.Attempt);
        Assert.Equal(WorkItemStatus.Cancelled, orchestrator.GetTask(task.Id).Status);
    }

    [Fact]
    public async Task EmergencyStopReturnsActiveTaskToOperatorReview()
    {
        var orchestrator = CreateOrchestrator(out var task);
        using var control = new ExecutionControl();
        var handler = new BlockingHandler(AgentRole.Researcher);
        var engine = new TaskExecutionEngine(
            orchestrator, new AutonomyPolicy(), [handler], control);

        var execution = engine.ExecuteAsync(task.Id);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        control.EmergencyStop();
        var result = await execution;

        Assert.Equal(WorkItemStatus.Waiting, result.Status);
        Assert.Contains("emergency stop", result.BlockReason);
    }

    [Fact]
    public void ConstructorRejectsZeroExecutionCapacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TaskExecutionEngine(
                new TaskOrchestrator(),
                new AutonomyPolicy { MaxActiveTasks = 0 },
                []));
    }

    private static TaskOrchestrator CreateOrchestrator(out WorkItem task)
    {
        var orchestrator = new TaskOrchestrator();
        var agent = new AgentProfile(
            "researcher", "Researcher", AgentRole.Researcher,
            ["research"], new HashSet<string>());
        orchestrator.RegisterAgent(agent);
        task = orchestrator.Submit("Research", "Summarize the approved source.");
        orchestrator.Assign(task.Id, agent.Id);
        return orchestrator;
    }

    private sealed class FakeHandler(
        AgentRole role,
        TaskExecutionResult result) : IAgentTaskHandler
    {
        public AgentRole Role { get; } = role;

        public Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private sealed class ThrowingHandler(AgentRole role) : IAgentTaskHandler
    {
        public AgentRole Role { get; } = role;

        public Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("test failure");
    }
    private sealed class BlockingHandler(AgentRole role) : IAgentTaskHandler
    {
        public AgentRole Role { get; } = role;
        public TaskCompletionSource<bool> Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            Started.TrySetResult(true);
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new TaskExecutionResult(TaskExecutionOutcome.Succeeded, "Unexpected completion.");
        }
    }
}
