using CascCtl;
using Microsoft.Extensions.Logging;

namespace CascCtl.Tests;

[Collection("ConsoleCapture")]
public class LogLoggerAdapterTests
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
    [InlineData(Microsoft.Extensions.Logging.LogLevel.Trace, CascCtl.LogLevel.Trace)]
    [InlineData(Microsoft.Extensions.Logging.LogLevel.Debug, CascCtl.LogLevel.Debug)]
    [InlineData(Microsoft.Extensions.Logging.LogLevel.Information, CascCtl.LogLevel.Info)]
    [InlineData(Microsoft.Extensions.Logging.LogLevel.Warning, CascCtl.LogLevel.Warning)]
    [InlineData(Microsoft.Extensions.Logging.LogLevel.Error, CascCtl.LogLevel.Error)]
    [InlineData(Microsoft.Extensions.Logging.LogLevel.Critical, CascCtl.LogLevel.Error)]
    public void IsEnabled_MapsMelLevelOntoCascCtlLevel(Microsoft.Extensions.Logging.LogLevel melLevel, CascCtl.LogLevel equivalentCascCtlLevel)
    {
        // At exactly the mapped level, the adapter should agree with asking the underlying Log
        // the same question directly in CascCtl's own level terms.
        var log = new Log(equivalentCascCtlLevel);
        var adapter = new LogLoggerAdapter(log);

        Assert.Equal(log.IsEnabled(equivalentCascCtlLevel), adapter.IsEnabled(melLevel));
    }

    [Fact]
    public void Log_SuppressedBelowConfiguredLevel_WritesNothing()
    {
        var log = new Log(CascCtl.LogLevel.Warning);
        var adapter = new LogLoggerAdapter(log);

        string output = CaptureStderr(() =>
            adapter.Log(Microsoft.Extensions.Logging.LogLevel.Information, new EventId(0), "state", null, (s, e) => "info message"));

        Assert.Empty(output);
    }

    [Fact]
    public void Log_AtConfiguredLevel_WritesThroughToLogSink()
    {
        var log = new Log(CascCtl.LogLevel.Debug);
        var adapter = new LogLoggerAdapter(log);

        string output = CaptureStderr(() =>
            adapter.Log(Microsoft.Extensions.Logging.LogLevel.Debug, new EventId(0), "state", null, (s, e) => "debug message"));

        Assert.Contains("debug message", output);
    }

    [Fact]
    public void Log_CriticalMapsToErrorAndAlwaysShows()
    {
        var log = new Log(CascCtl.LogLevel.Error);
        var adapter = new LogLoggerAdapter(log);

        string output = CaptureStderr(() =>
            adapter.Log(Microsoft.Extensions.Logging.LogLevel.Critical, new EventId(0), "state", null, (s, e) => "critical message"));

        Assert.Contains("critical message", output);
    }

    [Fact]
    public void Log_FormatterReceivesExceptionWhenGiven()
    {
        var log = new Log(CascCtl.LogLevel.Trace);
        var adapter = new LogLoggerAdapter(log);
        var exception = new InvalidOperationException("boom");

        string? capturedMessage = null;
        adapter.Log(Microsoft.Extensions.Logging.LogLevel.Error, new EventId(0), "state", exception,
            (s, e) =>
            {
                capturedMessage = $"{s}:{e?.Message}";
                return capturedMessage;
            });

        Assert.Equal("state:boom", capturedMessage);
    }

    [Fact]
    public void BeginScope_ReturnsNullAndDoesNotThrow()
    {
        var adapter = new LogLoggerAdapter(new Log(CascCtl.LogLevel.Info));
        Assert.Null(adapter.BeginScope("scope"));
    }
}
