using CascCtl;
using CascCtl.Commands;
using CascKit;

namespace CascCtl.Tests;

public class PackUnpackCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("cascctl-tests-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort cleanup */ }
    }

    private string Dir(string name) => Path.Combine(_root, name);

    private string CreateSyntheticInput()
    {
        string input = Dir("input");
        Directory.CreateDirectory(Path.Combine(input, "nested"));
        File.WriteAllText(Path.Combine(input, "a.txt"), "alpha");
        File.WriteAllText(Path.Combine(input, "nested", "b.txt"), "beta, a bit longer than alpha");
        File.WriteAllBytes(Path.Combine(input, "empty.bin"), Array.Empty<byte>());
        return input;
    }

    [Fact]
    public async Task Pack_ThenUnpack_ExitCodesAreZeroAndContentRoundTrips()
    {
        string input = CreateSyntheticInput();
        string packDir = Dir("pack");
        string outputDir = Dir("output");
        var log = new Log(LogLevel.Error);

        int packExit = await PackCommand.Run(input, packDir, "*", ExistingPolicy.Skip, jobs: 1, log, CancellationToken.None);
        Assert.Equal(0, packExit);
        Assert.True(File.Exists(Path.Combine(packDir, "manifest.csv")));

        int unpackExit = await UnpackCommand.Run(packDir, outputDir, "*", ExistingPolicy.Skip, jobs: 1, log, CancellationToken.None);
        Assert.Equal(0, unpackExit);

        foreach (string srcFile in Directory.EnumerateFiles(input, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(input, srcFile);
            string dstFile = Path.Combine(outputDir, rel);
            Assert.True(File.Exists(dstFile), $"expected {rel} in unpacked output");
            Assert.Equal(File.ReadAllBytes(srcFile), File.ReadAllBytes(dstFile));
        }
    }

    [Fact]
    public async Task Pack_NonexistentInputDirectory_ReturnsNonZeroExitCode()
    {
        var log = new Log(LogLevel.Error);
        int exit = await PackCommand.Run(Dir("does-not-exist"), Dir("pack"), "*", ExistingPolicy.Skip, jobs: 1, log, CancellationToken.None);
        Assert.NotEqual(0, exit);
    }

    [Fact]
    public async Task Unpack_NotAPackDirectory_ReturnsNonZeroExitCode()
    {
        string notAPack = Dir("not-a-pack");
        Directory.CreateDirectory(notAPack);
        var log = new Log(LogLevel.Error);

        int exit = await UnpackCommand.Run(notAPack, Dir("output"), "*", ExistingPolicy.Skip, jobs: 1, log, CancellationToken.None);
        Assert.NotEqual(0, exit);
    }

    [Fact]
    public async Task Unpack_MaskFiltersWhichFilesComeBack()
    {
        string input = CreateSyntheticInput();
        string packDir = Dir("pack");
        string outputDir = Dir("output");
        var log = new Log(LogLevel.Error);

        await PackCommand.Run(input, packDir, "*", ExistingPolicy.Skip, jobs: 1, log, CancellationToken.None);
        int exit = await UnpackCommand.Run(packDir, outputDir, "a.txt", ExistingPolicy.Skip, jobs: 1, log, CancellationToken.None);

        Assert.Equal(0, exit);
        Assert.True(File.Exists(Path.Combine(outputDir, "a.txt")));
        Assert.False(File.Exists(Path.Combine(outputDir, "nested", "b.txt")));
    }

    [Fact]
    public async Task Unpack_ExistingFailPolicy_ReturnsNonZeroWhenDestinationAlreadyExists()
    {
        string input = CreateSyntheticInput();
        string packDir = Dir("pack");
        string outputDir = Dir("output");
        var log = new Log(LogLevel.Error);

        await PackCommand.Run(input, packDir, "*", ExistingPolicy.Skip, jobs: 1, log, CancellationToken.None);
        Directory.CreateDirectory(outputDir);
        File.WriteAllText(Path.Combine(outputDir, "a.txt"), "pre-existing");

        int exit = await UnpackCommand.Run(packDir, outputDir, "*", ExistingPolicy.Fail, jobs: 1, log, CancellationToken.None);

        Assert.Equal(1, exit);
        Assert.Equal("pre-existing", File.ReadAllText(Path.Combine(outputDir, "a.txt")));
    }
}
