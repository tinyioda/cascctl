namespace CascCtl;

// Public (not internal) only so xUnit's [Theory]/[InlineData] can use it as a test parameter type
// across the InternalsVisibleTo boundary - C# forbids a public member exposing a less-visible
// type even to a friend assembly (CS0051). Still a CLI-internal concept; cascctl isn't published
// as a library, so this has no real API-surface implication.
/// <summary>Verbosity level for <see cref="Log"/>, lowest to highest. Controlled by <c>--log-level</c>.</summary>
public enum LogLevel
{
    /// <summary>Only real failures.</summary>
    Error,

    /// <summary>+ things worth knowing that aren't failures.</summary>
    Warning,

    /// <summary>+ normal progress (the default level).</summary>
    Info,

    /// <summary>+ extra diagnostic detail.</summary>
    Debug,

    /// <summary>+ one line per file operation - the most detail.</summary>
    Trace,
}

/// <summary>Tiny leveled logger. All log output goes to stderr, keeping stdout free for a
/// command's actual data (e.g. `list`'s entries, `info`'s fields). A command's own result or
/// error output is intentionally NOT routed through here except via Error() - only supplementary
/// status/progress/diagnostic chatter is level-gated. Error messages are always shown regardless
/// of configured level, since Error is the lowest level in the scale.</summary>
internal sealed class Log
{
    /// <summary>The configured verbosity level.</summary>
    public LogLevel Level { get; }

    public Log(LogLevel level) => Level = level;

    /// <summary>Lets a hot path skip building a message (string interpolation, formatting)
    /// entirely when the level that would show it isn't enabled.</summary>
    public bool IsEnabled(LogLevel level) => level <= Level;

    /// <summary>Writes a message at <see cref="LogLevel.Error"/> - always shown, at any configured level.</summary>
    public void Error(string message) => Write(LogLevel.Error, message);

    /// <summary>Writes a message at <see cref="LogLevel.Warning"/>.</summary>
    public void Warning(string message) => Write(LogLevel.Warning, message);

    /// <summary>Writes a message at <see cref="LogLevel.Info"/>.</summary>
    public void Info(string message) => Write(LogLevel.Info, message);

    /// <summary>Writes a message at <see cref="LogLevel.Debug"/>.</summary>
    public void Debug(string message) => Write(LogLevel.Debug, message);

    /// <summary>Writes a message at <see cref="LogLevel.Trace"/>.</summary>
    public void Trace(string message) => Write(LogLevel.Trace, message);

    private void Write(LogLevel level, string message)
    {
        if (level <= Level)
        {
            Console.Error.WriteLine(message);
        }
    }
}
