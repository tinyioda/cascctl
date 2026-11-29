using Microsoft.Extensions.Logging;

namespace CascCtl;

/// <summary>Routes CascKit's <see cref="Microsoft.Extensions.Logging.ILogger"/> diagnostic calls
/// into cascctl's own leveled console <see cref="Log"/> sink, so the CLI has exactly one logging
/// system - this adapter, not a second parallel one - with the library's log level mapped onto
/// ours (MEL's Trace/Debug/Information map 1:1; Warning/Error/Critical collapse onto our Warning/Error).</summary>
internal sealed class LogLoggerAdapter(Log log) : ILogger
{
    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => log.IsEnabled(Map(logLevel));

    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var mapped = Map(logLevel);
        if (!log.IsEnabled(mapped)) return;

        string message = formatter(state, exception);
        switch (mapped)
        {
            case LogLevel.Error: log.Error(message); break;
            case LogLevel.Warning: log.Warning(message); break;
            case LogLevel.Info: log.Info(message); break;
            case LogLevel.Debug: log.Debug(message); break;
            default: log.Trace(message); break;
        }
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    private static LogLevel Map(Microsoft.Extensions.Logging.LogLevel level) => level switch
    {
        Microsoft.Extensions.Logging.LogLevel.Trace => LogLevel.Trace,
        Microsoft.Extensions.Logging.LogLevel.Debug => LogLevel.Debug,
        Microsoft.Extensions.Logging.LogLevel.Information => LogLevel.Info,
        Microsoft.Extensions.Logging.LogLevel.Warning => LogLevel.Warning,
        _ => LogLevel.Error,
    };
}
