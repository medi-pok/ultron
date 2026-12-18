using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Ultron.Desktop.Bootstrap;

/// <summary>Append-only JSON Lines logger stored in the user's local application data.</summary>
public sealed class JsonLinesFileLoggerProvider : ILoggerProvider
{
    private readonly object _sync = new();
    private readonly StreamWriter? _writer;
    private bool _disposed;

    public JsonLinesFileLoggerProvider(string logDirectory)
    {
        try
        {
            Directory.CreateDirectory(logDirectory);
            var path = Path.Combine(logDirectory, $"ultron-{DateTimeOffset.Now:yyyyMMdd}.jsonl");
            var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            _writer = new StreamWriter(stream) { AutoFlush = true };
        }
        catch (IOException)
        {
            // Logging must never prevent the desktop application from starting.
            _writer = null;
        }
        catch (UnauthorizedAccessException)
        {
            _writer = null;
        }
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    private void Write(string category, LogLevel level, EventId eventId, string message, Exception? exception)
    {
        if (_writer is null || _disposed)
            return;

        var entry = JsonSerializer.Serialize(new
        {
            timestamp = DateTimeOffset.UtcNow,
            level = level.ToString(),
            category,
            eventId = eventId.Id,
            message,
            exception = exception?.ToString()
        });

        lock (_sync)
        {
            if (_disposed)
                return;
            try { _writer.WriteLine(entry); }
            catch (IOException) { /* Logging failures must not crash ULTRON. */ }
            catch (ObjectDisposedException) { }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            _disposed = true;
            _writer?.Dispose();
        }
    }

    private sealed class FileLogger(JsonLinesFileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;
            owner.Write(category, logLevel, eventId, formatter(state, exception), exception);
        }
    }
}
