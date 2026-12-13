using Ultron.Core.Agents;
using Ultron.Core.Events;
using Ultron.Core.Services;
using Ultron.Core.Tasks;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class UltronEventPublisherTests
{
    [Fact]
    public void OrchestratorPreservesParameterlessConstructor()
    {
        Assert.NotNull(typeof(TaskOrchestrator).GetConstructor(Type.EmptyTypes));
    }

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
        Assert.Empty(publisher.DrainSubscriberFailures());
        Assert.Empty(orchestrator.DrainPublishFailures());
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
    public void SubscriberFailureIsRecordedAndDoesNotBlockOtherSubscribersOrMutation()
    {
        var publisher = new InMemoryUltronEventPublisher();
        var laterSubscriberCalls = 0;
        publisher.EventPublished += _ => throw new InvalidOperationException("subscriber failed");
        publisher.EventPublished += _ => laterSubscriberCalls++;
        var orchestrator = new TaskOrchestrator(publisher);

        var task = orchestrator.Submit("Prepare report", "Summarize approved research.");

        Assert.Equal(1, laterSubscriberCalls);
        Assert.Equal(task.Id, Assert.Single(orchestrator.Tasks).Id);
        var failure = Assert.Single(publisher.DrainSubscriberFailures());
        Assert.Equal(task.Id, failure.Event.TaskId);
        Assert.IsType<InvalidOperationException>(failure.Exception);
        Assert.Empty(publisher.DrainSubscriberFailures());
        Assert.Empty(orchestrator.DrainPublishFailures());
    }

    [Fact]
    public void ThrowingCustomPublisherDoesNotMakeCommittedSubmissionLookUnsuccessful()
    {
        var orchestrator = new TaskOrchestrator(new ThrowingPublisher());

        var task = orchestrator.Submit("Prepare report", "Summarize approved research.");

        Assert.Equal(task.Id, Assert.Single(orchestrator.Tasks).Id);
        var failure = Assert.Single(orchestrator.DrainPublishFailures());
        Assert.Equal(task.Id, failure.Event.TaskId);
        Assert.IsType<InvalidOperationException>(failure.Exception);
    }

    [Fact]
    public void SubscriberFailureDiagnosticsRemainBounded()
    {
        var publisher = new InMemoryUltronEventPublisher();
        publisher.EventPublished += _ => throw new InvalidOperationException("subscriber failed");

        for (var index = 0; index < 300; index++)
        {
            publisher.Publish(UltronEvent.Create(
                UltronEventType.TaskSubmitted,
                $"Task {index} submitted.",
                taskId: Guid.NewGuid(),
                status: WorkItemStatus.Queued));
        }

        Assert.Equal(256, publisher.DrainSubscriberFailures().Count);
    }

    [Fact]
    public async Task ConcurrentMutationsPublishInMutationOrder()
    {
        var publisher = new InMemoryUltronEventPublisher();
        var receivedSummaries = new List<string>();
        using var firstSubscriberEntered = new ManualResetEventSlim();
        using var releaseFirstSubscriber = new ManualResetEventSlim();
        using var secondSubmitStarted = new ManualResetEventSlim();

        publisher.EventPublished += item =>
        {
            receivedSummaries.Add(item.Summary);
            if (item.Summary.Contains("'first'", StringComparison.Ordinal))
            {
                firstSubscriberEntered.Set();
                releaseFirstSubscriber.Wait(TimeSpan.FromSeconds(10));
            }
        };

        var orchestrator = new TaskOrchestrator(publisher);
        var first = Task.Run(() => orchestrator.Submit("first", "First task"));
        Assert.True(firstSubscriberEntered.Wait(TimeSpan.FromSeconds(5)));

        var second = Task.Run(() =>
        {
            secondSubmitStarted.Set();
            return orchestrator.Submit("second", "Second task");
        });

        try
        {
            Assert.True(secondSubmitStarted.Wait(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            releaseFirstSubscriber.Set();
        }

        await Task.WhenAll(first, second);
        Assert.Equal(2, receivedSummaries.Count);
        Assert.Equal("Task 'first' submitted.", receivedSummaries[0]);
        Assert.Equal("Task 'second' submitted.", receivedSummaries[1]);
        Assert.Empty(publisher.DrainSubscriberFailures());
    }

    [Fact]
    public void EventFactoryRejectsInvalidPayloadForEventType()
    {
        Assert.Throws<ArgumentException>(() =>
            UltronEvent.Create(UltronEventType.AgentRegistered, "Missing agent ID"));

        Assert.Throws<ArgumentException>(() =>
            UltronEvent.Create(UltronEventType.TaskSubmitted, "Missing task fields"));

        Assert.Throws<ArgumentException>(() =>
            UltronEvent.Create(UltronEventType.TaskAssigned, "Missing previous status",
                agentId: "researcher", taskId: Guid.NewGuid(), status: WorkItemStatus.Assigned));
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
        Assert.Equal(TimeSpan.Zero, received.OccurredAtUtc.Offset);
    }

    private sealed class ThrowingPublisher : IUltronEventPublisher
    {
        public event Action<UltronEvent>? EventPublished;

        public void Publish(UltronEvent item)
        {
            EventPublished?.Invoke(item);
            throw new InvalidOperationException("publisher unavailable");
        }
    }
}
