using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Ultron.Application.Ports;
using Ultron.Domain.Tasks;

namespace Ultron.Infrastructure.Persistence
{
    /// <summary>
    /// Stores each task snapshot and its corresponding audit event in one SQLite transaction.
    /// A failed write to either table rolls back the complete operation.
    /// </summary>
    public sealed class SqliteTaskEventStore : ITaskEventStore
    {
        private readonly string _connectionString;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        public SqliteTaskEventStore(string databasePath)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
                throw new ArgumentException("Database path is required.", nameof(databasePath));

            var fullPath = System.IO.Path.GetFullPath(databasePath);
            var directory = System.IO.Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
                System.IO.Directory.CreateDirectory(directory);

            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = fullPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Cache = SqliteCacheMode.Shared,
                DefaultTimeout = 10
            }.ToString();
        }

        public async Task InitializeAsync(CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using (var connection = new SqliteConnection(_connectionString))
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = @"PRAGMA journal_mode=WAL;
PRAGMA foreign_keys=ON;
CREATE TABLE IF NOT EXISTS work_items (
    task_id TEXT NOT NULL PRIMARY KEY,
    title TEXT NOT NULL,
    description TEXT NOT NULL,
    created_by TEXT NOT NULL,
    created_at_utc TEXT NOT NULL,
    assigned_agent_id TEXT NULL,
    status INTEGER NOT NULL,
    attempt INTEGER NOT NULL,
    result_summary TEXT NULL,
    block_reason TEXT NULL,
    parent_task_id TEXT NULL,
    delegation_depth INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS ix_work_items_status_created ON work_items(status, created_at_utc);
CREATE TABLE IF NOT EXISTS application_events (
    sequence INTEGER PRIMARY KEY AUTOINCREMENT,
    event_id TEXT NOT NULL UNIQUE,
    event_type TEXT NOT NULL,
    occurred_at_utc TEXT NOT NULL,
    payload_json TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ix_application_events_type_sequence ON application_events(event_type, sequence);";
                        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<WorkItem?> GetAsync(Guid taskId, CancellationToken cancellationToken)
        {
            if (taskId == Guid.Empty)
                throw new ArgumentException("A task ID is required.", nameof(taskId));

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using (var connection = new SqliteConnection(_connectionString))
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = @"SELECT task_id,title,description,created_by,created_at_utc,
assigned_agent_id,status,attempt,result_summary,block_reason,parent_task_id,delegation_depth
FROM work_items WHERE task_id=$id;";
                        command.Parameters.AddWithValue("$id", taskId.ToString("D"));
                        using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
                        {
                            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                                return null;

                            return ReadWorkItem(reader);
                        }
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Lists non-terminal tasks that require inspection or recovery after restart.</summary>
        public async Task<IReadOnlyList<WorkItem>> ListRecoverableAsync(
            int limit,
            CancellationToken cancellationToken)
        {
            if (limit < 1 || limit > 10000) throw new ArgumentOutOfRangeException(nameof(limit));

            var tasks = new List<WorkItem>();
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using (var connection = new SqliteConnection(_connectionString))
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = @"SELECT task_id,title,description,created_by,created_at_utc,
assigned_agent_id,status,attempt,result_summary,block_reason,parent_task_id,delegation_depth
FROM work_items
WHERE status IN ($queued,$planned,$assigned,$running,$waiting,$approval)
ORDER BY created_at_utc, task_id
LIMIT $limit;";
                        command.Parameters.AddWithValue("$queued", (int)WorkItemStatus.Queued);
                        command.Parameters.AddWithValue("$planned", (int)WorkItemStatus.Planned);
                        command.Parameters.AddWithValue("$assigned", (int)WorkItemStatus.Assigned);
                        command.Parameters.AddWithValue("$running", (int)WorkItemStatus.Running);
                        command.Parameters.AddWithValue("$waiting", (int)WorkItemStatus.Waiting);
                        command.Parameters.AddWithValue("$approval", (int)WorkItemStatus.NeedsApproval);
                        command.Parameters.AddWithValue("$limit", limit);
                        using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
                        {
                            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                                tasks.Add(ReadWorkItem(reader));
                        }
                    }
                }
            }
            finally
            {
                _gate.Release();
            }

            return tasks.AsReadOnly();
        }

        public async Task SaveAndAppendAsync(
            WorkItem task,
            ApplicationEvent item,
            CancellationToken cancellationToken)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));
            if (item == null) throw new ArgumentNullException(nameof(item));

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using (var connection = new SqliteConnection(_connectionString))
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                    using (var transaction = connection.BeginTransaction())
                    {
                        using (var taskCommand = connection.CreateCommand())
                        {
                            taskCommand.Transaction = transaction;
                            taskCommand.CommandText = @"INSERT INTO work_items(
task_id,title,description,created_by,created_at_utc,assigned_agent_id,status,attempt,
result_summary,block_reason,parent_task_id,delegation_depth)
VALUES($id,$title,$description,$createdBy,$createdAt,$agent,$status,$attempt,
$result,$reason,$parent,$depth)
ON CONFLICT(task_id) DO UPDATE SET
title=excluded.title, description=excluded.description, created_by=excluded.created_by,
created_at_utc=excluded.created_at_utc, assigned_agent_id=excluded.assigned_agent_id,
status=excluded.status, attempt=excluded.attempt, result_summary=excluded.result_summary,
block_reason=excluded.block_reason, parent_task_id=excluded.parent_task_id,
delegation_depth=excluded.delegation_depth;";
                            AddTaskParameters(taskCommand, task);
                            await taskCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                        }

                        using (var eventCommand = connection.CreateCommand())
                        {
                            eventCommand.Transaction = transaction;
                            eventCommand.CommandText = @"INSERT INTO application_events(
event_id,event_type,occurred_at_utc,payload_json)
VALUES($id,$type,$time,$payload);";
                            eventCommand.Parameters.AddWithValue("$id", item.EventId.ToString("D"));
                            eventCommand.Parameters.AddWithValue("$type", item.EventType);
                            eventCommand.Parameters.AddWithValue("$time", item.OccurredAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
                            eventCommand.Parameters.AddWithValue("$payload", item.PayloadJson);
                            await eventCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                        }

                        transaction.Commit();
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<IReadOnlyList<ApplicationEvent>> ReadAfterAsync(
            long sequence,
            int limit,
            CancellationToken cancellationToken)
        {
            if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
            if (limit < 1 || limit > 10000) throw new ArgumentOutOfRangeException(nameof(limit));

            var events = new List<ApplicationEvent>();
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using (var connection = new SqliteConnection(_connectionString))
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = @"SELECT sequence,event_id,event_type,occurred_at_utc,payload_json
FROM application_events WHERE sequence>$sequence ORDER BY sequence LIMIT $limit;";
                        command.Parameters.AddWithValue("$sequence", sequence);
                        command.Parameters.AddWithValue("$limit", limit);
                        using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
                        {
                            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                            {
                                events.Add(new ApplicationEvent(
                                    reader.GetInt64(0),
                                    Guid.Parse(reader.GetString(1)),
                                    reader.GetString(2),
                                    DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                                    reader.GetString(4)));
                            }
                        }
                    }
                }
            }
            finally
            {
                _gate.Release();
            }

            return events.AsReadOnly();
        }

        private static void AddTaskParameters(SqliteCommand command, WorkItem task)
        {
            command.Parameters.AddWithValue("$id", task.Id.ToString("D"));
            command.Parameters.AddWithValue("$title", task.Title);
            command.Parameters.AddWithValue("$description", task.Description);
            command.Parameters.AddWithValue("$createdBy", task.CreatedBy);
            command.Parameters.AddWithValue("$createdAt", task.CreatedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$agent", (object?)task.AssignedAgentId ?? DBNull.Value);
            command.Parameters.AddWithValue("$status", (int)task.Status);
            command.Parameters.AddWithValue("$attempt", task.Attempt);
            command.Parameters.AddWithValue("$result", (object?)task.ResultSummary ?? DBNull.Value);
            command.Parameters.AddWithValue("$reason", (object?)task.BlockReason ?? DBNull.Value);
            command.Parameters.AddWithValue("$parent", task.ParentTaskId.HasValue ? task.ParentTaskId.Value.ToString("D") : (object)DBNull.Value);
            command.Parameters.AddWithValue("$depth", task.DelegationDepth);
        }

        private static WorkItem ReadWorkItem(SqliteDataReader reader)
        {
            var parentText = reader.IsDBNull(10) ? null : reader.GetString(10);
            return new WorkItem(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                (WorkItemStatus)reader.GetInt32(6),
                reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                parentText == null ? (Guid?)null : Guid.Parse(parentText),
                reader.GetInt32(11));
        }
    }
}