using Ultron.Core.Agents;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class TaskOrchestratorTests
{
    [Fact]
    public void SubmitCreatesQueuedTask()
    {
        var orchestrator = new TaskOrchestrator();

        var task = orchestrator.Submit("Prepare report", "Summarize local research.");

        Assert.Equal(WorkItemStatus.Queued, task.Status);
        Assert.Contains(task, orchestrator.Tasks);
    }

    [Fact]
    public void TaskChangedPublishesImmutableLifecycleSnapshots()
    {
        var orchestrator = new TaskOrchestrator();
        var changes = new List<WorkItem>();
        orchestrator.TaskChanged += changes.Add;
        var agent = new AgentProfile(
            "researcher", "Researcher", AgentRole.Researcher,
            ["research"], new HashSet<string>());
        orchestrator.RegisterAgent(agent);

        var task = orchestrator.Submit("Prepare report", "Summarize local research.");
        orchestrator.Assign(task.Id, agent.Id);
        orchestrator.Transition(task.Id, WorkItemStatus.Running);

        Assert.Collection(
            changes,
            created => Assert.Equal(WorkItemStatus.Queued, created.Status),
            assigned => Assert.Equal(WorkItemStatus.Assigned, assigned.Status),
            running => Assert.Equal(WorkItemStatus.Running, running.Status));
        Assert.Equal(task.Id, changes[0].Id);
        Assert.Equal(agent.Id, changes[2].AssignedAgentId);
    }

    [Fact]
    public void AssignRequiresRegisteredAgent()
    {
        var orchestrator = new TaskOrchestrator();
        var task = orchestrator.Submit("Prepare report", "Summarize local research.");
        var agent = new AgentProfile(
            "researcher", "Researcher", AgentRole.Researcher,
            ["research"], new HashSet<string>());

        orchestrator.RegisterAgent(agent);
        var assigned = orchestrator.Assign(task.Id, agent.Id);

        Assert.Equal(WorkItemStatus.Assigned, assigned.Status);
        Assert.Equal(agent.Id, assigned.AssignedAgentId);
    }

    [Fact]
    public void DuplicateAgentRegistrationIsRejected()
    {
        var orchestrator = new TaskOrchestrator();
        var agent = new AgentProfile(
            "researcher", "Researcher", AgentRole.Researcher,
            ["research"], new HashSet<string>());

        orchestrator.RegisterAgent(agent);

        Assert.Throws<InvalidOperationException>(() => orchestrator.RegisterAgent(agent));
    }
}
