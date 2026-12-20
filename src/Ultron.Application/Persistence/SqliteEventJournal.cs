using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Ultron.Application.Ports;

namespace Ultron.Application.Persistence
{
    /// <summary>Append-only, durable event journal. Event IDs are unique for idempotent retries.</summary>
    public sealed class SqliteEventJournal : IEventJournal
    {
        private readonly string _connectionString;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        public SqliteEventJournal(string databasePath)
        {
            if (string.IsNullOrWhiteSpace(databasePath)) throw new ArgumentException("Database path is required.", nameof(databasePath));
            var fullPath = System.IO.Path.GetFullPath(databasePath);
            var directory = System.IO.Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory)) System.IO.Directory.CreateDirectory(directory);
            _connectionString = new SqliteConnectionStringBuilder { DataSource = fullPath, Mode = SqliteOpenMode.ReadWriteCreate, Cache = SqliteCacheMode.Shared }.ToString();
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
            finally { _gate.Release(); }
        }

        public async Task AppendAsync(ApplicationEvent item, CancellationToken cancellationToken)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using (var connection = new SqliteConnection(_connectionString))
                {
                    await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = @"INSERT INTO application_events(event_id,event_type,occurred_at_utc,payload_json)
VALUES($id,$type,$time,$payload) ON CONFLICT(event_id) DO NOTHING;";
                        command.Parameters.AddWithValue("$id", item.EventId.ToString("D"));
                        command.Parameters.AddWithValue("$type", item.EventType);
                        command.Parameters.AddWithValue("$time", item.OccurredAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
                        command.Parameters.AddWithValue("$payload", item.PayloadJson);
                        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            finally { _gate.Release(); }
        }

        public async Task<IReadOnlyList<ApplicationEvent>> ReadAfterAsync(long sequence, int limit, CancellationToken cancellationToken)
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
FROM application_events WHERE sequence > $sequence ORDER BY sequence LIMIT $limit;";
                        command.Parameters.AddWithValue("$sequence", sequence);
                        command.Parameters.AddWithValue("$limit", limit);
                        using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
                        {
                            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                            {
                                events.Add(new ApplicationEvent(reader.GetInt64(0), Guid.Parse(reader.GetString(1)),
                                    reader.GetString(2), DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                                    reader.GetString(4)));
                            }
                        }
                    }
                }
            }
            finally { _gate.Release(); }
            return events.AsReadOnly();
        }
    }
}