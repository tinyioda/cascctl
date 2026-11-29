using System.CommandLine;
using CascCtl;
using CascCtl.Commands;
using CascKit;

namespace CascCtl.Tests;

/// <summary>Asserts every flag's default binds to the exact value documented/relied on elsewhere
/// (the README, and the explicit "fully optional, zero behavior change by default" requirement
/// from earlier work on --log-level/--stats/etc.) - by parsing real argv through the real command
/// tree cascctl ships, not by re-declaring expected defaults as separate test constants.</summary>
public class ProgramOptionDefaultsTests
{
    // IMPORTANT: a parsed ParseResult's bound values must be looked up via the exact same Option
    // instances that were part of the tree it was parsed from - a fresh BuildRootCommand() call
    // builds entirely new Option objects, which won't bind against a different tree's ParseResult.
    // So each test builds the root command exactly once and reuses it for both lookups.
    private static T GetValue<T>(ParseResult parseResult, Command command, string optionName)
    {
        var option = (Option<T>)command.Options.First(o => o.Name == optionName);
        return parseResult.GetValue(option)!;
    }

    [Fact]
    public void Extract_DefaultsAreUnchangedWhenNoOptionsGiven()
    {
        var root = Program.BuildRootCommand();
        var extract = root.Subcommands.First(c => c.Name == "extract");
        var parseResult = root.Parse(["extract", "storage", "output"]);

        Assert.Equal("*", GetValue<string>(parseResult, extract, "--mask"));
        Assert.Equal(OnMissingPolicy.Skip, GetValue<OnMissingPolicy>(parseResult, extract, "--on-missing"));
        Assert.Equal(ExistingPolicy.Skip, GetValue<ExistingPolicy>(parseResult, extract, "--existing"));
        Assert.False(GetValue<bool>(parseResult, extract, "--dry-run"));
        Assert.Equal(Math.Clamp(Environment.ProcessorCount, 1, 8), GetValue<int>(parseResult, extract, "--jobs"));
        Assert.Equal(2000, GetValue<int>(parseResult, extract, "--progress-interval"));
        Assert.False(GetValue<bool>(parseResult, extract, "--stats"));
        Assert.False(GetValue<bool>(parseResult, extract, "--quiet"));
        Assert.Equal(LogLevel.Info, GetValue<LogLevel>(parseResult, extract, "--log-level"));
    }

    [Fact]
    public void List_DefaultsAreUnchangedWhenNoOptionsGiven()
    {
        var root = Program.BuildRootCommand();
        var list = root.Subcommands.First(c => c.Name == "list");
        var parseResult = root.Parse(["list", "storage"]);

        Assert.Equal("*", GetValue<string>(parseResult, list, "--mask"));
        Assert.Equal(ListFormat.Text, GetValue<ListFormat>(parseResult, list, "--format"));
        Assert.False(GetValue<bool>(parseResult, list, "--long"));
        Assert.Null(GetValue<int?>(parseResult, list, "--limit"));
    }

    [Fact]
    public void Get_IdHashNameAreNullWhenOmitted()
    {
        var root = Program.BuildRootCommand();
        var get = root.Subcommands.First(c => c.Name == "get");
        var parseResult = root.Parse(["get", "storage", "output"]);

        Assert.Null(GetValue<int?>(parseResult, get, "--id"));
        Assert.Null(GetValue<string?>(parseResult, get, "--hash"));
        Assert.Null(GetValue<string?>(parseResult, get, "--name"));
    }

    [Fact]
    public void Pack_DefaultsAreUnchangedWhenNoOptionsGiven()
    {
        var root = Program.BuildRootCommand();
        var pack = root.Subcommands.First(c => c.Name == "pack");
        var parseResult = root.Parse(["pack", "input", "output"]);

        Assert.Equal("*", GetValue<string>(parseResult, pack, "--mask"));
        Assert.Equal(ExistingPolicy.Skip, GetValue<ExistingPolicy>(parseResult, pack, "--existing"));
        Assert.Equal(Math.Clamp(Environment.ProcessorCount, 1, 8), GetValue<int>(parseResult, pack, "--jobs"));
    }

    [Fact]
    public void Unpack_DefaultsAreUnchangedWhenNoOptionsGiven()
    {
        var root = Program.BuildRootCommand();
        var unpack = root.Subcommands.First(c => c.Name == "unpack");
        var parseResult = root.Parse(["unpack", "pack", "output"]);

        Assert.Equal("*", GetValue<string>(parseResult, unpack, "--mask"));
        Assert.Equal(ExistingPolicy.Skip, GetValue<ExistingPolicy>(parseResult, unpack, "--existing"));
        Assert.Equal(Math.Clamp(Environment.ProcessorCount, 1, 8), GetValue<int>(parseResult, unpack, "--jobs"));
    }

    [Fact]
    public void Fetch_OutputOptionIsRequired()
    {
        var parseResult = Program.BuildRootCommand().Parse(["fetch", "https://example.com/x"]);
        Assert.NotEmpty(parseResult.Errors);
    }

    [Fact]
    public void AllSubcommandsAreRegistered()
    {
        var names = Program.BuildRootCommand().Subcommands.Select(c => c.Name).ToHashSet();
        Assert.Equal(new HashSet<string> { "extract", "list", "info", "get", "fetch", "pack", "unpack" }, names);
    }
}
