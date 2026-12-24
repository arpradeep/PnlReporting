using Microsoft.Extensions.Logging;

namespace Pnl.Worker;

/// <summary>Writes one UTF-8 text log per local calendar day.</summary>
public sealed class DailyFileLoggerProvider(string folder) : ILoggerProvider
{
    private readonly object gate = new();
    private bool disposed;

    public ILogger CreateLogger(string categoryName) => new DailyFileLogger(this, categoryName);

    internal void Write(string category, LogLevel level, EventId eventId, string message, Exception? exception)
    {
        var now = DateTimeOffset.Now;
        var line = $"{now:yyyy-MM-dd HH:mm:ss.fff zzz} [{level}] {category} {eventId.Id}: {message}";
        if (exception is not null)
            line += Environment.NewLine + exception;

        lock (gate)
        {
            if (disposed) return;
            File.AppendAllText(Path.Combine(folder, $"worker-{now:yyyyMMdd}.txt"), line + Environment.NewLine, System.Text.Encoding.UTF8);
        }
    }

    public void Dispose()
    {
        lock (gate) disposed = true;
    }

    private sealed class DailyFileLogger(DailyFileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) provider.Write(category, logLevel, eventId, formatter(state, exception), exception);
        }
    }
}
