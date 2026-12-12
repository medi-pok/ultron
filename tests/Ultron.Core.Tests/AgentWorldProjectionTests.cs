using Ultron.Core.Agents;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Ultron.Core.World;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class AgentWorldProjectionTests
{
    [Fact]
    public void AssignmentAndExecutionAreProjectedAsWalkingAndWorking()
    {
        var orchestrator = CreateOrchestrator(out var task);
        using var world = new AgentWorldProjection(orchestrator);

        orchestrator.Assign(task.Id, "researcher");
        Assert.Equal(AgentWorldActivity.Walking, GetState(world).Activity);

        orchestrator.Transition(task.Id, WorkItemStatus.Running);
        Assert.Equal(AgentWorldActivity.Working, GetState(world).Activity);
    }

    [Theory]
    [InlineData(WorkItemStatus.Waiting, AgentWorldActivity.Waiting)]
    [InlineData(WorkItemStatus.NeedsApproval, AgentWorldActivity.NeedsApproval)]
    [InlineData(WorkItemStatus.Failed, AgentWorldActivity.Failed)]
    [InlineData(WorkItemStatus.Succeeded, AgentWorldActivity.Idle)]
    [InlineData(WorkItemStatus.Cancelled, AgentWorldActivity.Idle)]
    public void LifecycleOutcomesAreProjected(WorkItemStatus status, AgentWorldActivity expected)
    {
        var orchestrator = CreateOrchestrator(out var task);
        using var world = new AgentWorldProjection(orchestrator);
        orchestrator.Assign(task.Id, "researcher");
        orchestrator.Transition(task.Id, WorkItemStatus.Running);
        orchestrator.Transition(task.Id, status, reason: "test detail");

        var state = GetState(world);
        Assert.Equal(expected, state.Activity);
        Assert.Equal(task.Id, state.TaskId);
        if (status is WorkItemStatus.Waiting or WorkItemStatus.NeedsApproval or WorkItemStatus.Failed)
            Assert.Equal("test detail", state.Detail);
    }

    [Fact]
    public void ProjectionIsReadOnlyAndStopsReceivingEventsAfterDispose()
    {
        var orchestrator = CreateOrchestrator(out var task);
        var world = new AgentWorldProjection(orchestrator);
        var notifications = 0;
        world.StateChanged += _ => notifications++;

        world.Dispose();
        orchestrator.Assign(task.Id, "researcher");

        Assert.Equal(0, notifications);
        Assert.Equal(AgentWorldActivity.Idle, GetState(world).Activity);
    }

    private static AgentWorldState GetState(AgentWorldProjection world) =>
        Assert.Single(world.Snapshot);

    private static TaskOrchestrator CreateOrchestrator(out WorkItem task)
    {
        var orchestrator = new TaskOrchestrator();
        orchestrator.RegisterAgent(new AgentProfile(
            "researcher", "Researcher", AgentRole.Researcher,
            ["research"], new HashSet<string>()));
        task = orchestrator.Submit("Research", "Prepare a test summary.");
        return orchestrator;
    }
}
