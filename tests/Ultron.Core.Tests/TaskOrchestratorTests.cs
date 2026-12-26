using Ultron.Core.Agents;
using Ultron.Core.Events;
using Ultron.Core.Persistence;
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
    public void RestartMovesQueuedAndPlannedTasksToOperatorReview()
    {
        var queued = WorkItem.Create("Queued", "Not yet assigned.", "user");
        var planned = WorkItem.Create("Planned", "Awaiting assignment.", "director") with
        {
            Status = WorkItemStatus.Planned
        };
        var persistence = new SeedPersistence([queued, planned]);

        var orchestrator = new TaskOrchestrator(events: null, persistence: persistence);

        Assert.All(orchestrator.Tasks, task =>
            Assert.Equal(WorkItemStatus.Waiting, task.Status));
        Assert.Contains("not assigned", orchestrator.GetTask(queued.Id).BlockReason);
        Assert.Contains("Review", orchestrator.GetTask(planned.Id).BlockReason);
        Assert.Equal(1, persistence.CommitCount);
        Assert.Equal(2, persistence.LastCommittedTasks.Count);
        Assert.Equal(2, persistence.LastCommittedEvents.Count);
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
    private sealed class SeedPersistence(IReadOnlyList<WorkItem> seed) : ITaskMutationPersistence
    {
        private readonly List<WorkItem> _tasks = seed.ToList();
        public int CommitCount { get; private set; }
        public IReadOnlyList<WorkItem> LastCommittedTasks { get; private set; } = [];
        public IReadOnlyList<UltronEvent> LastCommittedEvents { get; private set; } = [];

        public IReadOnlyList<WorkItem> LoadAll() => _tasks.ToArray();

        public void Commit(IReadOnlyList<WorkItem> tasks, IReadOnlyList<UltronEvent> events)
        {
            CommitCount++;
            LastCommittedTasks = tasks.ToArray();
            LastCommittedEvents = events.ToArray();
            foreach (var task in tasks)
            {
                var index = _tasks.FindIndex(existing => existing.Id == task.Id);
                if (index >= 0) _tasks[index] = task;
                else _tasks.Add(task);
            }
        }
    }
}
