using Ultron.Core.AI;
using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Ultron.Core.Policies;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class DirectorDelegationServiceTests
{
    [Fact]
    public async Task DirectorCreatesPlanRunsSpecialistsAndRequestsInspectorReview()
    {
        var orchestrator = CreateAgents();
        var parent = orchestrator.Submit("Improve ULTRON", "Prepare a bounded improvement plan.");
        orchestrator.Assign(parent.Id, "director");
        var policy = new AutonomyPolicy { MaxActiveTasks = 2 };
        var provider = new FakeInferenceProvider("""
            {"tasks":[
              {"agentId":"researcher","title":"Research options","description":"Compare supplied options."},
              {"agentId":"engineer","title":"Assess implementation","description":"Assess the proposed implementation."}
            ]}
            """);
        var engine = new TaskExecutionEngine(orchestrator, policy,
        [
            new SuccessHandler(AgentRole.Researcher),
            new SuccessHandler(AgentRole.Engineer),
            new SuccessHandler(AgentRole.Inspector)
        ]);
        var coordinator = new AgentDelegationCoordinator(orchestrator, engine, policy);
        var service = new DirectorDelegationService(
            new InferenceDirectorTaskPlanner(provider), coordinator, orchestrator, policy);

        var result = await service.ExecuteAsync(parent.Id);

        Assert.Equal(WorkItemStatus.Succeeded, result.ParentTask.Status);
        Assert.Equal(2, result.SpecialistTasks.Count);
        Assert.Equal(WorkItemStatus.Succeeded, result.InspectorTask?.Status);
        Assert.Equal("director", provider.LastRequest?.AgentId);
        Assert.Contains("Inspector review", result.ParentTask.ResultSummary!);
    }

    [Fact]
    public async Task PlannerRejectsUnknownAgentIds()
    {
        var planner = new InferenceDirectorTaskPlanner(new FakeInferenceProvider(
            """{"tasks":[{"agentId":"unregistered","title":"Bad task","description":"Invalid agent."}]}"""));
        var orchestrator = CreateAgents();
        var task = orchestrator.Submit("Goal", "Description.");
        var policy = new AutonomyPolicy();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            planner.CreatePlanAsync(task, orchestrator.Agents, policy));
    }

    [Fact]
    public async Task PlannerRejectsPlansThatExceedPolicyLimit()
    {
        var planner = new InferenceDirectorTaskPlanner(new FakeInferenceProvider(
            """{"tasks":[{"agentId":"researcher","title":"A","description":"A"},{"agentId":"engineer","title":"B","description":"B"}]}"""));
        var orchestrator = CreateAgents();
        var task = orchestrator.Submit("Goal", "Description.");
        var policy = new AutonomyPolicy { MaxDelegatedTasksPerTask = 1 };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            planner.CreatePlanAsync(task, orchestrator.Agents, policy));
    }

    [Fact]
    public async Task PlannerExtractsJsonWhenProseContainsOtherBraces()
    {
        var planner = new InferenceDirectorTaskPlanner(new FakeInferenceProvider(
            """
            The plan is {ready}; the structured result follows:
            {"tasks":[{"agentId":"researcher","title":"Research","description":"Review supplied facts."}]}
            """));
        var orchestrator = CreateAgents();
        var task = orchestrator.Submit("Goal", "Description.");
        var policy = new AutonomyPolicy();

        var plan = await planner.CreatePlanAsync(task, orchestrator.Agents, policy);

        var assignment = Assert.Single(plan);
        Assert.Equal("researcher", assignment.AgentId);
    }


    private static TaskOrchestrator CreateAgents()
    {
        var orchestrator = new TaskOrchestrator();
        Register(orchestrator, "director", AgentRole.Director);
        Register(orchestrator, "researcher", AgentRole.Researcher);
        Register(orchestrator, "engineer", AgentRole.Engineer);
        Register(orchestrator, "inspector", AgentRole.Inspector);
        return orchestrator;
    }

    private static void Register(TaskOrchestrator orchestrator, string id, AgentRole role) =>
        orchestrator.RegisterAgent(new AgentProfile(
            id, role.ToString(), role, [role.ToString()], new HashSet<string>()));

    private sealed class FakeInferenceProvider(string text) : IInferenceProvider
    {
        public string ProviderId => "test";
        public InferenceRequest? LastRequest { get; private set; }
        public Task<InferenceResponse> GenerateAsync(
            InferenceRequest request, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastRequest = request;
            return Task.FromResult(new InferenceResponse(text, "test-model", TimeSpan.Zero));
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
                TaskExecutionOutcome.Succeeded, $"{Role} completed {context.Task.Title}."));
        }
    }
}
