using System.CommandLine;
using CascCtl.Commands;
using CascKit;

namespace CascCtl;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var rootCommand = BuildRootCommand();
        return await rootCommand.Parse(args).InvokeAsync();
    }

    /// <summary>Builds the full command tree. Exposed (via <c>InternalsVisibleTo</c>) so tests can
    /// parse arguments and inspect bound option values - e.g. confirming a flag's default - without
    /// actually invoking a command.</summary>
    internal static RootCommand BuildRootCommand()
    {
        var storageArg = new Argument<string>("storage")
        {
            Description = "Path to the CASC storage root (the folder containing .build.info)."
        };

        var productOption = new Option<string?>("--product")
        {
            Description = "Product code, for storage that hosts multiple products under one shared Data folder. Check .build.info in the storage root, or each product's .flavor.info."
        };
        var listFileOption = new Option<string?>("--listfile")
        {
            Description = "Path to a FileDataID listfile CSV (\"id;path/to/file.ext\" per line). Required to resolve names on an ID-indexed root; not needed for a self-describing root."
        };
        var maskOption = new Option<string>("--mask")
        {
            Description = "Wildcard filter on the entry path (supports * and ?).",
            DefaultValueFactory = _ => "*"
        };
        var quietOption = new Option<bool>("--quiet")
        {
            Description = "Suppress progress and informational output on stderr. Shorthand for --log-level Error; ignored if --log-level is also given."
        };
        var logLevelOption = new Option<LogLevel>("--log-level")
        {
            Description = "Verbosity of status/progress output on stderr: Error, Warning, Info (default), Debug, or Trace (most detail, e.g. per-file operations). A command's own result/data output (e.g. list's entries, the final extract summary) is unaffected by this.",
            DefaultValueFactory = _ => LogLevel.Info
        };

        Log ResolveLog(ParseResult pr)
        {
            bool logLevelExplicit = pr.GetResult(logLevelOption) is { Implicit: false };
            return new Log(ResolveLogLevel(logLevelExplicit, pr.GetValue(logLevelOption), pr.GetValue(quietOption)));
        }

        var rootCommand = new RootCommand("cascctl - a cross-platform command-line tool for CASC-format game/application storage.");

        // extract
        {
            var outputArg = new Argument<string>("output") { Description = "Destination directory." };
            var onMissingOption = new Option<OnMissingPolicy>("--on-missing")
            {
                Description = "What to do when an entry is indexed but its data isn't actually available locally (e.g. an uninstalled optional component). 'skip' logs it and continues (default); 'fail' counts it as an error.",
                DefaultValueFactory = _ => OnMissingPolicy.Skip
            };
            var existingOption = new Option<ExistingPolicy>("--existing")
            {
                Description = "What to do when the destination file already exists. 'skip' leaves it alone, useful for resuming (default); 'overwrite' replaces it; 'fail' counts it as an error.",
                DefaultValueFactory = _ => ExistingPolicy.Skip
            };
            var dryRunOption = new Option<bool>("--dry-run")
            {
                Description = "Scan and report what would be extracted without writing any files."
            };
            var jobsOption = new Option<int>("--jobs")
            {
                Description = "Number of files to extract concurrently.",
                DefaultValueFactory = _ => Math.Clamp(Environment.ProcessorCount, 1, 8)
            };
            var progressOption = new Option<int>("--progress-interval")
            {
                Description = "Print a progress line every N entries (0 disables progress output).",
                DefaultValueFactory = _ => 2000
            };
            var statsOption = new Option<bool>("--stats")
            {
                Description = "Include a rough running/final total size (MB) alongside the file counts in progress lines and the final summary. Off by default; size is read for free from each written file, except under --dry-run where it costs one extra lookup per entry."
            };

            var extract = new Command("extract", "Bulk-extract files from storage to a destination directory, preserving original paths.")
            {
                storageArg, outputArg, productOption, listFileOption, maskOption,
                onMissingOption, existingOption, dryRunOption, jobsOption, progressOption, statsOption, quietOption, logLevelOption
            };
            extract.SetAction((parseResult, ct) => ExtractCommand.Run(
                parseResult.GetValue(storageArg)!,
                parseResult.GetValue(outputArg)!,
                parseResult.GetValue(maskOption)!,
                parseResult.GetValue(listFileOption),
                parseResult.GetValue(productOption),
                parseResult.GetValue(onMissingOption),
                parseResult.GetValue(existingOption),
                parseResult.GetValue(dryRunOption),
                parseResult.GetValue(jobsOption),
                ResolveLog(parseResult),
                parseResult.GetValue(progressOption),
                parseResult.GetValue(statsOption),
                ct));
            rootCommand.Add(extract);
        }

        // list
        {
            var formatOption = new Option<ListFormat>("--format")
            {
                Description = "Output format.",
                DefaultValueFactory = _ => ListFormat.Text
            };
            var longOption = new Option<bool>("--long")
            {
                Description = "Include file size (slower: requires an encoding lookup per entry)."
            };
            var limitOption = new Option<int?>("--limit")
            {
                Description = "Stop after N matching entries."
            };

            var list = new Command("list", "Enumerate entries in storage, optionally filtered by --mask.")
            {
                storageArg, productOption, listFileOption, maskOption, formatOption, longOption, limitOption, quietOption, logLevelOption
            };
            list.SetAction((parseResult, ct) => ListCommand.Run(
                parseResult.GetValue(storageArg)!,
                parseResult.GetValue(maskOption)!,
                parseResult.GetValue(listFileOption),
                parseResult.GetValue(productOption),
                parseResult.GetValue(formatOption),
                parseResult.GetValue(longOption),
                parseResult.GetValue(limitOption),
                ResolveLog(parseResult),
                ct));
            rootCommand.Add(list);
        }

        // info
        {
            var info = new Command("info", "Show storage metadata: product, entry counts, and whether names are resolvable.")
            {
                storageArg, productOption, listFileOption, quietOption, logLevelOption
            };
            info.SetAction((parseResult, ct) => InfoCommand.Run(
                parseResult.GetValue(storageArg)!,
                parseResult.GetValue(productOption),
                parseResult.GetValue(listFileOption),
                ResolveLog(parseResult),
                ct));
            rootCommand.Add(info);
        }

        // get
        {
            var outputArg = new Argument<string>("output") { Description = "Destination file path." };
            var idOption = new Option<int?>("--id") { Description = "Numeric file ID." };
            var hashOption = new Option<string?>("--hash") { Description = "Content/encoding key, as hex." };
            var nameOption = new Option<string?>("--name") { Description = "Full path/name of the file." };

            var get = new Command("get", "Extract a single file by --id, --hash, or --name.")
            {
                storageArg, outputArg, idOption, hashOption, nameOption, productOption, listFileOption, quietOption, logLevelOption
            };
            get.SetAction((parseResult, ct) => GetCommand.Run(
                parseResult.GetValue(storageArg)!,
                parseResult.GetValue(outputArg)!,
                parseResult.GetValue(idOption),
                parseResult.GetValue(hashOption),
                parseResult.GetValue(nameOption),
                parseResult.GetValue(listFileOption),
                parseResult.GetValue(productOption),
                ResolveLog(parseResult),
                ct));
            rootCommand.Add(get);
        }

        // fetch
        {
            var urlArg = new Argument<string>("url") { Description = "URL to download." };
            var outputOption = new Option<string>("--output", "-o")
            {
                Description = "Destination file path.",
                Required = true
            };

            var fetch = new Command("fetch", "Download a file (e.g. a listfile) from a URL to local disk.")
            {
                urlArg, outputOption, quietOption, logLevelOption
            };
            fetch.SetAction((parseResult, ct) => FetchCommand.Run(
                parseResult.GetValue(urlArg)!,
                parseResult.GetValue(outputOption)!,
                ResolveLog(parseResult),
                ct));
            rootCommand.Add(fetch);
        }

        // pack
        {
            var inputArg = new Argument<string>("input") { Description = "Directory of files to pack." };
            var outputArg = new Argument<string>("output") { Description = "Destination pack directory." };
            var existingOption = new Option<ExistingPolicy>("--existing")
            {
                Description = "What to do when a content blob already exists in the destination pack (matched by content hash). 'skip' leaves it alone (default, and always safe - it's the same content); 'overwrite' re-writes it.",
                DefaultValueFactory = _ => ExistingPolicy.Skip
            };
            var jobsOption = new Option<int>("--jobs")
            {
                Description = "Number of files to pack concurrently.",
                DefaultValueFactory = _ => Math.Clamp(Environment.ProcessorCount, 1, 8)
            };

            var pack = new Command("pack",
                "Pack a directory of files into a cascctl pack - cascctl's OWN archive format, " +
                "not a real CASC storage. Only cascctl's own `unpack` can read it back; it will " +
                "not be recognized by a real game client or other CASC tooling. See the README.")
            {
                inputArg, outputArg, maskOption, existingOption, jobsOption, quietOption, logLevelOption
            };
            pack.SetAction((parseResult, ct) => PackCommand.Run(
                parseResult.GetValue(inputArg)!,
                parseResult.GetValue(outputArg)!,
                parseResult.GetValue(maskOption)!,
                parseResult.GetValue(existingOption),
                parseResult.GetValue(jobsOption),
                ResolveLog(parseResult),
                ct));
            rootCommand.Add(pack);
        }

        // unpack
        {
            var packArg = new Argument<string>("pack") { Description = "A pack directory created by `pack`." };
            var outputArg = new Argument<string>("output") { Description = "Destination directory." };
            var existingOption = new Option<ExistingPolicy>("--existing")
            {
                Description = "What to do when the destination file already exists. 'skip' leaves it alone (default); 'overwrite' replaces it; 'fail' counts it as an error.",
                DefaultValueFactory = _ => ExistingPolicy.Skip
            };
            var jobsOption = new Option<int>("--jobs")
            {
                Description = "Number of files to unpack concurrently.",
                DefaultValueFactory = _ => Math.Clamp(Environment.ProcessorCount, 1, 8)
            };

            var unpack = new Command("unpack", "Extract files back out of a cascctl pack created by `pack`.")
            {
                packArg, outputArg, maskOption, existingOption, jobsOption, quietOption, logLevelOption
            };
            unpack.SetAction((parseResult, ct) => UnpackCommand.Run(
                parseResult.GetValue(packArg)!,
                parseResult.GetValue(outputArg)!,
                parseResult.GetValue(maskOption)!,
                parseResult.GetValue(existingOption),
                parseResult.GetValue(jobsOption),
                ResolveLog(parseResult),
                ct));
            rootCommand.Add(unpack);
        }

        return rootCommand;
    }

    /// <summary>--quiet is sugar for --log-level Error, used only when --log-level wasn't
    /// explicitly given; this keeps the two options from being independent, conflicting verbosity
    /// knobs. Extracted as a pure function so this precedence rule is directly unit-testable.</summary>
    internal static LogLevel ResolveLogLevel(bool logLevelExplicit, LogLevel logLevelValue, bool quietValue)
    {
        if (!logLevelExplicit && quietValue)
        {
            return LogLevel.Error;
        }
        return logLevelValue;
    }
}
