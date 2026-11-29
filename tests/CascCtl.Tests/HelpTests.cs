using CascCtl;

namespace CascCtl.Tests;

/// <summary>System.CommandLine auto-generates -?/-h/--help; these tests pin down that nothing in
/// cascctl's own setup (custom options, SetAction wiring, etc.) suppresses or breaks it, for the
/// root command and at least one subcommand.</summary>
[Collection("ConsoleCapture")]
public class HelpTests
{
    private static async Task<(int ExitCode, string Output)> RunAsync(params string[] args)
    {
        var original = Console.Out;
        using var writer = new StringWriter();
        Console.SetOut(writer);
        int exitCode;
        try
        {
            exitCode = await Program.BuildRootCommand().Parse(args).InvokeAsync();
        }
        finally
        {
            Console.SetOut(original);
        }
        return (exitCode, writer.ToString());
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("-?")]
    public async Task RootHelp_ExitsZeroAndListsAllSubcommands(string helpFlag)
    {
        var (exitCode, output) = await RunAsync(helpFlag);

        Assert.Equal(0, exitCode);
        foreach (string command in new[] { "extract", "list", "info", "get", "fetch", "pack", "unpack" })
        {
            Assert.Contains(command, output);
        }
    }

    [Fact]
    public async Task ExtractHelp_ExitsZeroAndListsItsOptions()
    {
        var (exitCode, output) = await RunAsync("extract", "--help");

        Assert.Equal(0, exitCode);
        Assert.Contains("--mask", output);
        Assert.Contains("--jobs", output);
        Assert.Contains("--log-level", output);
    }

    [Fact]
    public async Task PackHelp_ExitsZeroAndDescribesTheArchiveFormat()
    {
        var (exitCode, output) = await RunAsync("pack", "--help");

        Assert.Equal(0, exitCode);
        Assert.Contains("not a real CASC storage", output);
    }
}
