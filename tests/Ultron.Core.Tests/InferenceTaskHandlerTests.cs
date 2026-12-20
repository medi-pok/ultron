using Ultron.Core.AI;
using Ultron.Core.Agents;
using Ultron.Core.Execution;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class InferenceTaskHandlerTests
{
    [Fact]
    public async Task HandlerRejectsContextForDifferentAgentRole()
    {
        var provider = new StubInferenceProvider();
        var handler = new InferenceTaskHandler(AgentRole.Researcher, provider);
        var agent = new AgentProfile(
            "engineer", "Engineer", AgentRole.Engineer,
            ["engineering"], new HashSet<string>());
        var task = WorkItem.Create("Review", "Review this design.", "director");
        var context = new TaskExecutionContext(
            task, agent, DateTimeOffset.UtcNow, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.ExecuteAsync(context));

        Assert.Null(provider.LastRequest);
    }

    private sealed class StubInferenceProvider : IInferenceProvider
    {
        public string ProviderId => "test";
        public InferenceRequest? LastRequest { get; private set; }

        public Task<InferenceResponse> GenerateAsync(
            InferenceRequest request,
            CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.FromResult(new InferenceResponse(
                "Test response.", "test-model", TimeSpan.Zero));
        }
    }
}
