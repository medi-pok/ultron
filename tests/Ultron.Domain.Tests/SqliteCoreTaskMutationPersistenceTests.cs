using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Ultron.Core.Services;
using Ultron.Core.Events;
using Ultron.Core.Tasks;
using Ultron.Infrastructure.Persistence;
using Xunit;

namespace Ultron.Domain.Tests;

public sealed class SqliteCoreTaskMutationPersistenceTests
{
    [Fact]
    public void TaskAndEventSurviveRestart()
    {
        var path = NewDatabasePath();
        var task = WorkItem.Create("Persisted", "Desktop task", "test");
        var item = UltronEvent.Create(UltronEventType.TaskSubmitted,
            "Task submitted.", taskId: task.Id, status: task.Status);

        new SqliteCoreTaskMutationPersistence(path).Commit([task], [item]);
        var reopened = new SqliteCoreTaskMutationPersistence(path);
        var restored = Assert.Single(reopened.LoadAll());

        Assert.Equal(task.Id, restored.Id);
        Assert.Equal(task.Title, restored.Title);
        Assert.Equal(task.Status, restored.Status);
    }

    [Fact]
    public void StaleIndependentInstanceCannotOverwriteNewerTaskVersion()
    {
        var path = NewDatabasePath();
        var first = new SqliteCoreTaskMutationPersistence(path);
        var second = new SqliteCoreTaskMutationPersistence(path);
        var task = WorkItem.Create("Original", "Concurrency test", "test");
        first.Commit([task], [UltronEvent.Create(UltronEventType.TaskSubmitted,
            "Task submitted.", taskId: task.Id, status: task.Status)]);
        second.LoadAll();

        var firstUpdate = task with { Title = "First writer" };
        first.Commit([firstUpdate], [UltronEvent.Create(UltronEventType.TaskStatusChanged,
            "First writer update.", taskId: task.Id, status: task.Status,
            previousStatus: task.Status)]);
        var staleUpdate = task with { Title = "Stale writer" };

        Assert.Throws<InvalidOperationException>(() => second.Commit([staleUpdate],
            [UltronEvent.Create(UltronEventType.TaskStatusChanged,
                "Stale writer update.", taskId: task.Id, status: task.Status,
                previousStatus: task.Status)]));

        Assert.Equal("First writer", Assert.Single(new SqliteCoreTaskMutationPersistence(path).LoadAll()).Title);
    }

    [Fact]
    public void DuplicateEventRollsBackTaskSnapshotUpdate()
    {
        var path = NewDatabasePath();
        var store = new SqliteCoreTaskMutationPersistence(path);
        var task = WorkItem.Create("Original", "Atomicity test", "test");
        var originalEvent = UltronEvent.Create(UltronEventType.TaskSubmitted,
            "Task submitted.", taskId: task.Id, status: task.Status);
        store.Commit([task], [originalEvent]);

        var changed = task with { Title = "Must roll back" };
        Assert.Throws<SqliteException>(() => store.Commit([changed], [originalEvent]));

        var restored = Assert.Single(new SqliteCoreTaskMutationPersistence(path).LoadAll());
        Assert.Equal("Original", restored.Title);
    }

    [Fact]
    public void OrchestratorDoesNotExposeTaskWhenDurableCommitFails()
    {
        var path = NewDatabasePath();
        var store = new SqliteCoreTaskMutationPersistence(path);
        using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = @"CREATE TRIGGER reject_core_event BEFORE INSERT ON application_events
BEGIN SELECT RAISE(ABORT, 'forced event failure'); END;";
            command.ExecuteNonQuery();
        }

        var orchestrator = new TaskOrchestrator(events: null, persistence: store);
        Assert.Throws<SqliteException>(() => orchestrator.Submit("Atomic", "No in-memory mutation on failure."));
        Assert.Empty(orchestrator.Tasks);
    }

    [Fact]
    public void RestartMovesInterruptedAssignedTaskToWaitingForReview()
    {
        var path = NewDatabasePath();
        var store = new SqliteCoreTaskMutationPersistence(path);
        var assigned = WorkItem.Create("Interrupted", "Must not resume automatically", "test") with
        {
            AssignedAgentId = "director",
            Status = WorkItemStatus.Assigned
        };
        store.Commit([assigned], [UltronEvent.Create(UltronEventType.TaskAssigned,
            "Task assigned.", agentId: "director", taskId: assigned.Id,
            status: WorkItemStatus.Assigned, previousStatus: WorkItemStatus.Queued)]);

        var recovered = Assert.Single(new TaskOrchestrator(events: null,
            persistence: new SqliteCoreTaskMutationPersistence(path)).Tasks);

        Assert.Equal(WorkItemStatus.Waiting, recovered.Status);
        Assert.Contains("Review", recovered.BlockReason);
        Assert.Equal(WorkItemStatus.Waiting,
            Assert.Single(new SqliteCoreTaskMutationPersistence(path).LoadAll()).Status);
    }

    private static string NewDatabasePath() =>
        Path.Combine(Path.GetTempPath(), "ultron-core-persistence-" + Guid.NewGuid().ToString("N") + ".db");
}
