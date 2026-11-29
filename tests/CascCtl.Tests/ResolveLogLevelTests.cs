using CascCtl;

namespace CascCtl.Tests;

/// <summary>The --quiet / --log-level precedence rule: --quiet is sugar for --log-level Error,
/// but only when --log-level wasn't explicitly given - it must never override an explicit
/// --log-level.</summary>
public class ResolveLogLevelTests
{
    [Fact]
    public void NeitherFlagGiven_DefaultsToLogLevelDefault()
    {
        var result = Program.ResolveLogLevel(logLevelExplicit: false, logLevelValue: LogLevel.Info, quietValue: false);
        Assert.Equal(LogLevel.Info, result);
    }

    [Fact]
    public void QuietGiven_LogLevelNotExplicit_BecomesError()
    {
        var result = Program.ResolveLogLevel(logLevelExplicit: false, logLevelValue: LogLevel.Info, quietValue: true);
        Assert.Equal(LogLevel.Error, result);
    }

    [Fact]
    public void QuietGiven_LogLevelAlsoExplicit_LogLevelWins()
    {
        var result = Program.ResolveLogLevel(logLevelExplicit: true, logLevelValue: LogLevel.Trace, quietValue: true);
        Assert.Equal(LogLevel.Trace, result);
    }

    [Fact]
    public void QuietNotGiven_LogLevelExplicit_UsesGivenLevel()
    {
        var result = Program.ResolveLogLevel(logLevelExplicit: true, logLevelValue: LogLevel.Debug, quietValue: false);
        Assert.Equal(LogLevel.Debug, result);
    }
}
