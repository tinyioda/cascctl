using CascCtl;

namespace CascCtl.Tests;

[Collection("ConsoleCapture")]
public class LogTests
{
    private static string CaptureStderr(Action action)
    {
        var original = Console.Error;
        using var writer = new StringWriter();
        Console.SetError(writer);
        try { action(); }
        finally { Console.SetError(original); }
        return writer.ToString();
    }

    [Theory]
    [InlineData(LogLevel.Error, true, false, false, false, false)]
    [InlineData(LogLevel.Warning, true, true, false, false, false)]
    [InlineData(LogLevel.Info, true, true, true, false, false)]
    [InlineData(LogLevel.Debug, true, true, true, true, false)]
    [InlineData(LogLevel.Trace, true, true, true, true, true)]
    public void Write_RespectsConfiguredLevel(
        LogLevel configured, bool error, bool warning, bool info, bool debug, bool trace)
    {
        var log = new Log(configured);

        Assert.Equal(error, CaptureStderr(() => log.Error("e")).Contains('e'));
        Assert.Equal(warning, CaptureStderr(() => log.Warning("w")).Contains('w'));
        Assert.Equal(info, CaptureStderr(() => log.Info("i")).Contains('i'));
        Assert.Equal(debug, CaptureStderr(() => log.Debug("d")).Contains('d'));
        Assert.Equal(trace, CaptureStderr(() => log.Trace("t")).Contains('t'));
    }

    [Theory]
    [InlineData(LogLevel.Error, LogLevel.Error, true)]
    [InlineData(LogLevel.Error, LogLevel.Warning, false)]
    [InlineData(LogLevel.Info, LogLevel.Debug, false)]
    [InlineData(LogLevel.Trace, LogLevel.Trace, true)]
    [InlineData(LogLevel.Debug, LogLevel.Info, true)]
    public void IsEnabled_MatchesConfiguredLevel(LogLevel configured, LogLevel queried, bool expected)
    {
        var log = new Log(configured);
        Assert.Equal(expected, log.IsEnabled(queried));
    }

    [Fact]
    public void Error_AlwaysShowsEvenAtMostRestrictiveLevel()
    {
        var log = new Log(LogLevel.Error);
        string output = CaptureStderr(() => log.Error("failure happened"));
        Assert.Contains("failure happened", output);
    }

    [Fact]
    public void Trace_SuppressedAtDefaultInfoLevel()
    {
        var log = new Log(LogLevel.Info);
        string output = CaptureStderr(() => log.Trace("per-file detail"));
        Assert.Empty(output);
    }
}
