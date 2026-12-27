using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Ultron.Core.Events;
using Ultron.Core.Persistence;
using Ultron.Core.Tasks;

namespace Ultron.Infrastructure.Persistence
{
public sealed record PersistedTaskEvent(long Sequence, Guid EventId, string EventType, DateTimeOffset OccurredAtUtc, string Summary);

/// <summary>
/// Synchronous desktop adapter. Optimistic versions are captured on load and advanced
/// only after a transaction commits, preventing stale desktop instances from overwriting
/// newer task state. Task snapshots and their audit events share one SQLite transaction.
/// </summary>
public sealed class SqliteCoreTaskMutationPersistence : ITaskMutationPersistence
{
    private readonly string _connectionString;
    private readonly object _sync = new();
    private readonly Dictionary<Guid, long> _versions = new();

    public SqliteCoreTaskMutationPersistence(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new ArgumentException("Database path is required.", nameof(databasePath));
        var fullPath = System.IO.Path.GetFullPath(databasePath);
        var directory = System.IO.Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory)) System.IO.Directory.CreateDirectory(directory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath, Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared, DefaultTimeout = 10
        }.ToString();
        Initialize();
    }

    private const int CurrentSchemaVersion = 1;

    private void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        // WAL is a database-level setting and must be applied outside the migration transaction.
        using (var journal = connection.CreateCommand())
        {
            journal.CommandText = "PRAGMA journal_mode=WAL;";
            journal.ExecuteNonQuery();
        }

        using var transaction = connection.BeginTransaction();
        try
        {
            int schemaVersion;
            using (var version = connection.CreateCommand())
            {
                version.Transaction = transaction;
                version.CommandText = "PRAGMA user_version;";
                schemaVersion = Convert.ToInt32(version.ExecuteScalar(), CultureInfo.InvariantCulture);
            }

            if (schemaVersion > CurrentSchemaVersion)
                throw new InvalidOperationException(
                    $"Database schema version {schemaVersion} is newer than supported version {CurrentSchemaVersion}.");

            if (schemaVersion < 1)
            {
                using (var create = connection.CreateCommand())
                {
                    create.Transaction = transaction;
                    create.CommandText = @"PRAGMA foreign_keys=ON;
CREATE TABLE IF NOT EXISTS work_items (
 task_id TEXT NOT NULL PRIMARY KEY, title TEXT NOT NULL, description TEXT NOT NULL,
 created_by TEXT NOT NULL, created_at_utc TEXT NOT NULL, assigned_agent_id TEXT NULL,
 status INTEGER NOT NULL, attempt INTEGER NOT NULL, result_summary TEXT NULL,
 block_reason TEXT NULL, parent_task_id TEXT NULL, delegation_depth INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS application_events (
 sequence INTEGER PRIMARY KEY AUTOINCREMENT, event_id TEXT NOT NULL UNIQUE,
 event_type TEXT NOT NULL, occurred_at_utc TEXT NOT NULL, payload_json TEXT NOT NULL);
CREATE INDEX IF NOT EXISTS ix_work_items_status_created ON work_items(status, created_at_utc);
CREATE INDEX IF NOT EXISTS ix_application_events_type_sequence ON application_events(event_type, sequence);";
                    create.ExecuteNonQuery();
                }

                var hasVersion = false;
                using (var columns = connection.CreateCommand())
                {
                    columns.Transaction = transaction;
                    columns.CommandText = "PRAGMA table_info(work_items);";
                    using var reader = columns.ExecuteReader();
                    while (reader.Read())
                    {
                        if (string.Equals(reader.GetString(1), "version", StringComparison.Ordinal))
                            hasVersion = true;
                    }
                }

                if (!hasVersion)
                {
                    using var alter = connection.CreateCommand();
                    alter.Transaction = transaction;
                    alter.CommandText = "ALTER TABLE work_items ADD COLUMN version INTEGER NOT NULL DEFAULT 0;";
                    alter.ExecuteNonQuery();
                }

                using (var mark = connection.CreateCommand())
                {
                    mark.Transaction = transaction;
                    mark.CommandText = "PRAGMA user_version=1;";
                    mark.ExecuteNonQuery();
                }
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public IReadOnlyList<WorkItem> LoadAll()
    {
        lock (_sync)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = @"SELECT task_id,title,description,created_by,created_at_utc,
assigned_agent_id,status,attempt,result_summary,block_reason,parent_task_id,delegation_depth,version
FROM work_items ORDER BY created_at_utc,task_id;";
            using var reader = command.ExecuteReader();
            var tasks = new List<WorkItem>();
            _versions.Clear();
            while (reader.Read())
            {
                var id = Guid.Parse(reader.GetString(0));
                var rawStatus = reader.GetInt32(6);
                if (!Enum.IsDefined(typeof(WorkItemStatus), rawStatus))
                    throw new InvalidOperationException("Database contains an unknown task status.");
                var parent = reader.IsDBNull(10) ? (Guid?)null : Guid.Parse(reader.GetString(10));
                var task = new WorkItem(id, reader.GetString(1), reader.GetString(2), reader.GetString(3),
                    DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
                    reader.IsDBNull(5) ? null : reader.GetString(5), (WorkItemStatus)rawStatus,
                    reader.GetInt32(7), reader.IsDBNull(8) ? null : reader.GetString(8),
                    reader.IsDBNull(9) ? null : reader.GetString(9), parent, reader.GetInt32(11));
                tasks.Add(task);
                _versions.Add(id, reader.GetInt64(12));
            }
            return tasks.AsReadOnly();
        }
    }

    /// <summary>Returns the newest committed audit events in chronological display order.</summary>
    public IReadOnlyList<PersistedTaskEvent> ReadRecentEvents(int limit)
    {
        if (limit < 1 || limit > 1000)
            throw new ArgumentOutOfRangeException(nameof(limit));

        lock (_sync)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = @"SELECT sequence,event_id,event_type,occurred_at_utc,payload_json
FROM application_events ORDER BY sequence DESC LIMIT $limit;";
            command.Parameters.AddWithValue("$limit", limit);
            using var reader = command.ExecuteReader();
            var events = new List<PersistedTaskEvent>();
            while (reader.Read())
            {
                var summary = "Persisted event";
                try
                {
                    using var payload = JsonDocument.Parse(reader.GetString(4));
                    if (payload.RootElement.TryGetProperty("summary", out var value)
                        && value.ValueKind == JsonValueKind.String)
                        summary = value.GetString() ?? summary;
                }
                catch (JsonException)
                {
                    summary = "Persisted event payload could not be decoded.";
                }

                events.Add(new PersistedTaskEvent(
                    reader.GetInt64(0),
                    Guid.Parse(reader.GetString(1)),
                    reader.GetString(2),
                    DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                    summary));
            }

            events.Reverse();
            return events.AsReadOnly();
        }
    }

    public void Commit(IReadOnlyList<WorkItem> tasks, IReadOnlyList<UltronEvent> events)
    {
        if (tasks == null) throw new ArgumentNullException(nameof(tasks));
        if (events == null) throw new ArgumentNullException(nameof(events));
        if (tasks.Count == 0 && events.Count == 0) return;
        lock (_sync)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var nextVersions = new Dictionary<Guid, long>();
            foreach (var task in tasks)
            {
                var exists = _versions.TryGetValue(task.Id, out var version);
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = exists
                    ? @"UPDATE work_items SET title=$title,description=$description,created_by=$createdBy,
created_at_utc=$createdAt,assigned_agent_id=$agent,status=$status,attempt=$attempt,
result_summary=$result,block_reason=$reason,parent_task_id=$parent,delegation_depth=$depth,
version=version+1 WHERE task_id=$id AND version=$expected;"
                    : @"INSERT INTO work_items(task_id,title,description,created_by,created_at_utc,
assigned_agent_id,status,attempt,result_summary,block_reason,parent_task_id,delegation_depth,version)
VALUES($id,$title,$description,$createdBy,$createdAt,$agent,$status,$attempt,$result,$reason,$parent,$depth,0);";
                AddTaskParameters(command, task);
                if (exists) command.Parameters.AddWithValue("$expected", version);
                if (command.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException($"Task persistence version conflict for '{task.Id}'. Reload before retrying.");
                nextVersions[task.Id] = exists ? version + 1 : 0;
            }
            foreach (var item in events)
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = @"INSERT INTO application_events(event_id,event_type,occurred_at_utc,payload_json)
VALUES($id,$type,$time,$payload);";
                command.Parameters.AddWithValue("$id", item.EventId.ToString("D"));
                command.Parameters.AddWithValue("$type", item.EventType.ToString());
                command.Parameters.AddWithValue("$time", item.OccurredAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$payload", ToJson(item));
                command.ExecuteNonQuery();
            }
            transaction.Commit();
            foreach (var pair in nextVersions) _versions[pair.Key] = pair.Value;
        }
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

    private static string ToJson(UltronEvent item) =>
        "{\"eventId\":\"" + item.EventId.ToString("D") + "\",\"schemaVersion\":" + item.SchemaVersion.ToString(CultureInfo.InvariantCulture) +
        ",\"occurredAtUtc\":\"" + Escape(item.OccurredAtUtc.ToString("O", CultureInfo.InvariantCulture)) +
        "\",\"eventType\":\"" + item.EventType + "\",\"source\":\"" + Escape(item.Source) +
        "\",\"summary\":\"" + Escape(item.Summary) + "\",\"agentId\":" + NullableString(item.AgentId) +
        ",\"taskId\":" + (item.TaskId.HasValue ? "\"" + item.TaskId.Value.ToString("D") + "\"" : "null") +
        ",\"status\":" + (item.Status.HasValue ? "\"" + item.Status.Value + "\"" : "null") +
        ",\"previousStatus\":" + (item.PreviousStatus.HasValue ? "\"" + item.PreviousStatus.Value + "\"" : "null") + "}";

    private static string NullableString(string? value) => value is null ? "null" : "\"" + Escape(value) + "\"";
    private static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            switch (character)
            {
                case '\\': builder.Append("\\\\"); break;
                case '"': builder.Append("\\\""); break;
                case '\b': builder.Append("\\b"); break;
                case '\f': builder.Append("\\f"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                default:
                    if (character < ' ')
                        builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        builder.Append(character);
                    break;
            }
        }
        return builder.ToString();
    }
}
}
