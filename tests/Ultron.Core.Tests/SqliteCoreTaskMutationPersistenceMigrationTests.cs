using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Ultron.Infrastructure.Persistence;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class SqliteCoreTaskMutationPersistenceMigrationTests
{
    [Fact]
    public void LegacyDatabaseIsMigratedAndVersionIsRecorded()
    {
        var path = Path.Combine(Path.GetTempPath(), "ultron-migration-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = @"CREATE TABLE work_items (
 task_id TEXT NOT NULL PRIMARY KEY, title TEXT NOT NULL, description TEXT NOT NULL,
 created_by TEXT NOT NULL, created_at_utc TEXT NOT NULL, assigned_agent_id TEXT NULL,
 status INTEGER NOT NULL, attempt INTEGER NOT NULL, result_summary TEXT NULL,
 block_reason TEXT NULL, parent_task_id TEXT NULL, delegation_depth INTEGER NOT NULL);
INSERT INTO work_items(task_id,title,description,created_by,created_at_utc,status,attempt,delegation_depth)
VALUES('11111111-1111-1111-1111-111111111111','legacy','legacy','test','2026-01-01T00:00:00Z',0,0,0);";
                command.ExecuteNonQuery();
            }

            _ = new SqliteCoreTaskMutationPersistence(path);
            _ = new SqliteCoreTaskMutationPersistence(path);

            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()))
            {
                connection.Open();
                using var version = connection.CreateCommand();
                version.CommandText = "PRAGMA user_version;";
                Assert.Equal(1L, Convert.ToInt64(version.ExecuteScalar()));

                using var columns = connection.CreateCommand();
                columns.CommandText = "PRAGMA table_info(work_items);";
                using var reader = columns.ExecuteReader();
                var hasVersion = false;
                while (reader.Read())
                    hasVersion |= string.Equals(reader.GetString(1), "version", StringComparison.Ordinal);
                Assert.True(hasVersion);
            }
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + "-wal")) File.Delete(path + "-wal");
            if (File.Exists(path + "-shm")) File.Delete(path + "-shm");
        }
    }

    [Fact]
    public void NewerDatabaseSchemaIsRejectedWithoutDowngrade()
    {
        var path = Path.Combine(Path.GetTempPath(), "ultron-future-schema-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version=99;";
                command.ExecuteNonQuery();
            }

            var exception = Assert.Throws<InvalidOperationException>(
                () => new SqliteCoreTaskMutationPersistence(path));
            Assert.Contains("newer than supported", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + "-wal")) File.Delete(path + "-wal");
            if (File.Exists(path + "-shm")) File.Delete(path + "-shm");
        }
    }
}
