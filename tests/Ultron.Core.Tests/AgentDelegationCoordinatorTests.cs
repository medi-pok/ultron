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
