namespace CascCtl;

// Public (not internal) only so xUnit's [Theory]/[InlineData] can use it as a test parameter type
// across the InternalsVisibleTo boundary - C# forbids a public member exposing a less-visible
// type even to a friend assembly (CS0051). Still a CLI-internal concept; cascctl isn't published
// as a library, so this has no real API-surface implication.
public enum LogLevel { Error, Warning, Info, Debug, Trace }

/// <summary>Tiny leveled logger. All log output goes to stderr, keeping stdout free for a
/// command's actual data (e.g. `list`'s entries, `info`'s fields). A command's own result or
/// error output is intentionally NOT routed through here except via Error() - only supplementary
/// status/progress/diagnostic chatter is level-gated. Error messages are always shown regardless
/// of configured level, since Error is the lowest level in the scale.</summary>
internal sealed class Log
{
    public LogLevel Level { get; }

    public Log(LogLevel level) => Level = level;

    /// <summary>Lets a hot path skip building a message (string interpolation, formatting)
    /// entirely when the level that would show it isn't enabled.</summary>
    public bool IsEnabled(LogLevel level) => level <= Level;

    public void Error(string message) => Write(LogLevel.Error, message);
    public void Warning(string message) => Write(LogLevel.Warning, message);
    public void Info(string message) => Write(LogLevel.Info, message);
    public void Debug(string message) => Write(LogLevel.Debug, message);
    public void Trace(string message) => Write(LogLevel.Trace, message);

    private void Write(LogLevel level, string message)
    {
        if (level <= Level)
        {
            Console.Error.WriteLine(message);
        }
    }
}
