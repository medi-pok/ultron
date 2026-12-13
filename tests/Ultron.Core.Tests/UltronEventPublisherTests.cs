using Ultron.Core.Agents;
using Ultron.Core.Events;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class UltronEventPublisherTests
{
    [Fact]
    public void OrchestratorPublishesOnlySuccessfulLifecycleChanges()
    {
        var publisher = new InMemoryUltronEventPublisher();
        var received = new List<UltronEvent>();
        publisher.EventPublished += received.Add;
        var orchestrator = new TaskOrchestrator(publisher);
        var agent = new AgentProfile(
            "researcher", "Researcher", AgentRole.Researcher,
            ["research"], new HashSet<string>());

        orchestrator.RegisterAgent(agent);
        var task = orchestrator.Submit("Prepare report", "Summarize approved research.");
        orchestrator.Assign(task.Id, agent.Id);
        orchestrator.Transition(task.Id, WorkItemStatus.Running);

        Assert.Collection(received,
            item => Assert.Equal(UltronEventType.AgentRegistered, item.EventType),
            item =>
            {
                Assert.Equal(UltronEventType.TaskSubmitted, item.EventType);
                Assert.Equal(WorkItemStatus.Queued, item.Status);
                Assert.Equal(task.Id, item.TaskId);
            },
            item =>
            {
                Assert.Equal(UltronEventType.TaskAssigned, item.EventType);
                Assert.Equal(agent.Id, item.AgentId);
                Assert.Equal(WorkItemStatus.Queued, item.PreviousStatus);
                Assert.Equal(WorkItemStatus.Assigned, item.Status);
            },
            item =>
            {
                Assert.Equal(UltronEventType.TaskStatusChanged, item.EventType);
                Assert.Equal(WorkItemStatus.Assigned, item.PreviousStatus);
                Assert.Equal(WorkItemStatus.Running, item.Status);
            });
    }

    [Fact]
    public void InvalidTransitionDoesNotPublishEvent()
    {
        var publisher = new InMemoryUltronEventPublisher();
        var received = new List<UltronEvent>();
        publisher.EventPublished += received.Add;
        var orchestrator = new TaskOrchestrator(publisher);
        var task = orchestrator.Submit("Prepare report", "Summarize approved research.");
        received.Clear();

        Assert.Throws<InvalidOperationException>(() =>
            orchestrator.Transition(task.Id, WorkItemStatus.Succeeded));

        Assert.Empty(received);
        Assert.Equal(WorkItemStatus.Queued, Assert.Single(orchestrator.Tasks).Status);
    }

    [Fact]
    public void EventsHaveStableEnvelopeMetadata()
    {
        var publisher = new InMemoryUltronEventPublisher();
        UltronEvent? received = null;
        publisher.EventPublished += item => received = item;
        var orchestrator = new TaskOrchestrator(publisher);

        orchestrator.Submit("Prepare report", "Summarize approved research.");

        Assert.NotNull(received);
        Assert.NotEqual(Guid.Empty, received.EventId);
        Assert.Equal(1, received.SchemaVersion);
        Assert.Equal("core.task-orchestrator", received.Source);
        Assert.True(received.OccurredAtUtc.Offset == TimeSpan.Zero);
    }
}
