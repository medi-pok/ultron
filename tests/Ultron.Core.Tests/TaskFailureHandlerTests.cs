using Ultron.Core.Agents;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class TaskFailureHandlerTests
{
    [Fact]
    public void UnexpectedExecutionFailureMovesRunningTaskToFailed()
    {
        var orchestrator = new TaskOrchestrator();
        orchestrator.RegisterAgent(new AgentProfile(
            "director", "Director", AgentRole.Director,
            ["planning"], new HashSet<string>()));

        var task = orchestrator.Submit("Investigate", "Investigate a test failure.");
        orchestrator.Assign(task.Id, "director");
        orchestrator.Transition(task.Id, WorkItemStatus.Running);

        var changed = TaskFailureHandler.TryMarkFailed(
            orchestrator, task.Id, "Execution failed. See application logs for details.");

        var failed = orchestrator.GetTask(task.Id);
        Assert.True(changed);
        Assert.Equal(WorkItemStatus.Failed, failed.Status);
        Assert.Equal("Execution failed. See application logs for details.", failed.BlockReason);
    }

    [Fact]
    public void FailureHandlerDoesNotOverwriteSucceededTask()
    {
        var orchestrator = new TaskOrchestrator();
        orchestrator.RegisterAgent(new AgentProfile(
            "director", "Director", AgentRole.Director,
            ["planning"], new HashSet<string>()));

        var task = orchestrator.Submit("Investigate", "Investigate a test failure.");
        orchestrator.Assign(task.Id, "director");
        orchestrator.Transition(task.Id, WorkItemStatus.Running);
        orchestrator.Transition(task.Id, WorkItemStatus.Succeeded, resultSummary: "Completed.");

        var changed = TaskFailureHandler.TryMarkFailed(orchestrator, task.Id);

        Assert.False(changed);
        Assert.Equal(WorkItemStatus.Succeeded, orchestrator.GetTask(task.Id).Status);
    }
}
