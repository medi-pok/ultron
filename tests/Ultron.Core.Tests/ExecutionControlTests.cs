using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class ExecutionControlTests
{
    [Fact]
    public async Task PauseHoldsAssignedTaskUntilOperatorResumesDispatch()
    {
        using var control = new ExecutionControl();
        control.Pause();
        var orchestrator = CreateAssignedTask(out var task);
        var handler = new CompletingHandler();
        var engine = new TaskExecutionEngine(
            orchestrator, new AutonomyPolicy(), [handler], control);

        var execution = engine.ExecuteAsync(task.Id);

        Assert.False(handler.Started.Task.IsCompleted);
        Assert.True(control.IsPaused);

        control.Resume();
        var result = await execution.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.True(handler.Started.Task.IsCompleted);
        Assert.Equal(WorkItemStatus.Succeeded, result.Status);
        Assert.False(control.IsPaused);
    }

    [Fact]
    public async Task EmergencyStopReturnsRunningHandlerToReviewAndLatchesControl()
    {
        using var control = new ExecutionControl();
        var orchestrator = CreateAssignedTask(out var task);
        var handler = new CancellableHandler();
        var engine = new TaskExecutionEngine(
            orchestrator, new AutonomyPolicy(), [handler], control);

        var execution = engine.ExecuteAsync(task.Id);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(3));

        control.EmergencyStop();
        var result = await execution.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(WorkItemStatus.Waiting, result.Status);
        Assert.Contains("emergency stop", result.BlockReason);
        Assert.True(control.IsEmergencyStopped);
        Assert.False(control.IsPaused);

        control.Resume();
        Assert.True(control.IsEmergencyStopped);
    }

    [Fact]
    public async Task EmergencyStopReturnsDispatchWaiterToReview()
    {
        using var control = new ExecutionControl();
        control.Pause();
        var orchestrator = CreateAssignedTask(out var task);
        var handler = new CompletingHandler();
        var engine = new TaskExecutionEngine(
            orchestrator, new AutonomyPolicy(), [handler], control);

        var execution = engine.ExecuteAsync(task.Id);
        control.EmergencyStop();
        var result = await execution.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(WorkItemStatus.Cancelled, result.Status);
        Assert.False(handler.Started.Task.IsCompleted);
    }

    [Fact]
    public async Task EmergencyStopAndDisposeCanRaceWithoutThrowing()
    {
        for (var iteration = 0; iteration < 100; iteration++)
        {
            var control = new ExecutionControl();
            using var start = new ManualResetEventSlim();
            var stop = Task.Run(() =>
            {
                start.Wait();
                control.EmergencyStop();
            });
            var dispose = Task.Run(() =>
            {
                start.Wait();
                control.Dispose();
            });

            start.Set();
            await Task.WhenAll(stop, dispose);

            Assert.True(control.IsEmergencyStopped);
        }
    }

    [Fact]
    public async Task DisposeWhilePausedReleasesWaitersWithCancellation()
    {
        var control = new ExecutionControl();
        control.Pause();
        var waiting = control.WaitUntilResumedAsync();

        control.Dispose();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            waiting.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.False(control.IsPaused);
        Assert.True(control.IsEmergencyStopped);
    }


    private static TaskOrchestrator CreateAssignedTask(out WorkItem task)
    {
        var orchestrator = new TaskOrchestrator();
        var agent = new AgentProfile(
            "researcher", "Researcher", AgentRole.Researcher,
            ["research"], new HashSet<string>());
        orchestrator.RegisterAgent(agent);
        task = orchestrator.Submit("Research", "Complete a test task.");
        orchestrator.Assign(task.Id, agent.Id);
        return orchestrator;
    }

    private sealed class CompletingHandler : IAgentTaskHandler
    {
        public AgentRole Role => AgentRole.Researcher;
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            return Task.FromResult(new TaskExecutionResult(
                TaskExecutionOutcome.Succeeded, "Completed."));
        }
    }

    private sealed class CancellableHandler : IAgentTaskHandler
    {
        public AgentRole Role => AgentRole.Researcher;
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<TaskExecutionResult> ExecuteAsync(
            TaskExecutionContext context,
            CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new TaskExecutionResult(TaskExecutionOutcome.Succeeded, "Unexpected.");
        }
    }
}
