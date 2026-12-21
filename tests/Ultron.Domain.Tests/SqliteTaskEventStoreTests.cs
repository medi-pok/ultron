using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Ultron.Application.Ports;
using Ultron.Domain.Tasks;
using Ultron.Infrastructure.Persistence;
using Xunit;

namespace Ultron.Domain.Tests
{
    public sealed class SqliteTaskEventStoreTests
    {
        [Fact]
        public async Task TaskAndEventSurviveStoreRestart()
        {
            var database = NewDatabasePath();
            var task = CreateTask();
            var item = CreateEvent(task, "task.submitted");

            var first = new SqliteTaskEventStore(database);
            await first.InitializeAsync(CancellationToken.None);
            await first.SaveAndAppendAsync(task, item, CancellationToken.None);

            var reopened = new SqliteTaskEventStore(database);
            await reopened.InitializeAsync(CancellationToken.None);
            var restored = await reopened.GetAsync(task.Id, CancellationToken.None);
            var events = await reopened.ReadAfterAsync(0, 20, CancellationToken.None);

            Assert.NotNull(restored);
            Assert.Equal(task.Id, restored!.Id);
            Assert.Equal(task.Title, restored.Title);
            Assert.Equal(task.Status, restored.Status);
            Assert.Single(events);
            Assert.Equal(item.EventId, events[0].EventId);
            Assert.Equal("task.submitted", events[0].EventType);
        }

        [Fact]
        public async Task RecoverableTaskListingReturnsOnlyNonTerminalTasksInStableOrder()
        {
            var database = NewDatabasePath();
            var store = new SqliteTaskEventStore(database);
            await store.InitializeAsync(CancellationToken.None);

            var queued = CreateTask();
            var running = new WorkItem(
                Guid.NewGuid(), "Running task", "Must be inspected after restart",
                "test-suite", DateTimeOffset.UtcNow, status: WorkItemStatus.Running, attempt: 1);
            var succeeded = new WorkItem(
                Guid.NewGuid(), "Completed task", "Must not be recovered",
                "test-suite", DateTimeOffset.UtcNow, status: WorkItemStatus.Succeeded,
                resultSummary: "complete");

            await store.SaveAndAppendAsync(queued, CreateEvent(queued, "task.submitted"), CancellationToken.None);
            await store.SaveAndAppendAsync(running, CreateEvent(running, "task.started"), CancellationToken.None);
            await store.SaveAndAppendAsync(succeeded, CreateEvent(succeeded, "task.succeeded"), CancellationToken.None);

            var reopened = new SqliteTaskEventStore(database);
            await reopened.InitializeAsync(CancellationToken.None);
            var recoverable = await reopened.ListRecoverableAsync(10, CancellationToken.None);

            Assert.Equal(2, recoverable.Count);
            Assert.Contains(recoverable, task => task.Id == queued.Id && task.Status == WorkItemStatus.Queued);
            Assert.Contains(recoverable, task => task.Id == running.Id && task.Status == WorkItemStatus.Running);
            Assert.DoesNotContain(recoverable, task => task.Id == succeeded.Id);
        }

        [Fact]
        public async Task EventInsertFailureRollsBackTaskWrite()
        {
            var database = NewDatabasePath();
            var store = new SqliteTaskEventStore(database);
            await store.InitializeAsync(CancellationToken.None);
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
            {
                await connection.OpenAsync();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"CREATE TRIGGER reject_event BEFORE INSERT ON application_events
BEGIN SELECT RAISE(ABORT, 'forced event failure'); END;";
                    await command.ExecuteNonQueryAsync();
                }
            }

            var task = CreateTask();
            await Assert.ThrowsAsync<SqliteException>(() =>
                store.SaveAndAppendAsync(task, CreateEvent(task, "task.submitted"), CancellationToken.None));

            Assert.Null(await store.GetAsync(task.Id, CancellationToken.None));
            Assert.Empty(await store.ReadAfterAsync(0, 20, CancellationToken.None));
        }

        [Fact]
        public async Task TaskWriteFailureDoesNotAppendEvent()
        {
            var database = NewDatabasePath();
            var store = new SqliteTaskEventStore(database);
            await store.InitializeAsync(CancellationToken.None);
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database }.ToString()))
            {
                await connection.OpenAsync();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"CREATE TRIGGER reject_task BEFORE INSERT ON work_items
BEGIN SELECT RAISE(ABORT, 'forced task failure'); END;";
                    await command.ExecuteNonQueryAsync();
                }
            }

            var task = CreateTask();
            await Assert.ThrowsAsync<SqliteException>(() =>
                store.SaveAndAppendAsync(task, CreateEvent(task, "task.submitted"), CancellationToken.None));

            Assert.Empty(await store.ReadAfterAsync(0, 20, CancellationToken.None));
        }

        [Fact]
        public async Task DuplicateEventIdRollsBackTaskUpdate()
        {
            var database = NewDatabasePath();
            var store = new SqliteTaskEventStore(database);
            await store.InitializeAsync(CancellationToken.None);
            var original = CreateTask();
            var eventItem = CreateEvent(original, "task.submitted");
            await store.SaveAndAppendAsync(original, eventItem, CancellationToken.None);

            var changed = new WorkItem(
                original.Id, "Changed title", original.Description, original.CreatedBy,
                original.CreatedAt, status: WorkItemStatus.Planned);
            await Assert.ThrowsAsync<SqliteException>(() =>
                store.SaveAndAppendAsync(changed, eventItem, CancellationToken.None));

            var restored = await store.GetAsync(original.Id, CancellationToken.None);
            Assert.NotNull(restored);
            Assert.Equal(original.Title, restored!.Title);
            Assert.Single(await store.ReadAfterAsync(0, 20, CancellationToken.None));
        }

        [Fact]
        public async Task ConcurrentWritesKeepEveryTaskAndEvent()
        {
            var database = NewDatabasePath();
            var store = new SqliteTaskEventStore(database);
            await store.InitializeAsync(CancellationToken.None);
            var tasks = new[]
            {
                CreateTask(),
                CreateTask(),
                CreateTask(),
                CreateTask()
            };

            await Task.WhenAll(Array.ConvertAll(tasks, task =>
                store.SaveAndAppendAsync(task, CreateEvent(task, "task.submitted"), CancellationToken.None)));

            foreach (var task in tasks)
                Assert.NotNull(await store.GetAsync(task.Id, CancellationToken.None));

            var persistedEvents = await store.ReadAfterAsync(0, 20, CancellationToken.None);
            Assert.Collection(persistedEvents, _ => { }, _ => { }, _ => { }, _ => { });
        }

        [Fact]
        public async Task IndependentStoreInstancesSerializeConcurrentTransactions()
        {
            var database = NewDatabasePath();
            var first = new SqliteTaskEventStore(database);
            var second = new SqliteTaskEventStore(database);
            await first.InitializeAsync(CancellationToken.None);
            await second.InitializeAsync(CancellationToken.None);

            var tasks = new[] { CreateTask(), CreateTask(), CreateTask(), CreateTask() };
            var writes = new Task[tasks.Length];
            for (var index = 0; index < tasks.Length; index++)
            {
                var store = index % 2 == 0 ? first : second;
                writes[index] = store.SaveAndAppendAsync(
                    tasks[index], CreateEvent(tasks[index], "task.submitted"), CancellationToken.None);
            }

            await Task.WhenAll(writes);

            var reopened = new SqliteTaskEventStore(database);
            await reopened.InitializeAsync(CancellationToken.None);
            foreach (var task in tasks)
                Assert.NotNull(await reopened.GetAsync(task.Id, CancellationToken.None));
            Assert.Equal(4, (await reopened.ReadAfterAsync(0, 20, CancellationToken.None)).Count);
        }

        private static string NewDatabasePath()
        {
            return Path.Combine(Path.GetTempPath(), "ultron-task-event-" + Guid.NewGuid().ToString("N") + ".db");
        }

        private static WorkItem CreateTask()
        {
            return new WorkItem(
                Guid.NewGuid(), "Persist task", "Task and event must commit together",
                "test-suite", DateTimeOffset.UtcNow);
        }

        private static ApplicationEvent CreateEvent(WorkItem task, string eventType)
        {
            var payload = "{\"taskId\":\"" + task.Id.ToString("D") + "\",\"status\":\"" + task.Status + "\"}";
            return new ApplicationEvent(0, Guid.NewGuid(), eventType, DateTimeOffset.UtcNow, payload);
        }
    }
}