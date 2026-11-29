using System.CommandLine;
using CascCtl.Commands;

namespace CascCtl;

internal static class Program
{
    private static int Main(string[] args)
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

        // --quiet is sugar for --log-level Error, used only when --log-level wasn't explicitly
        // given; this keeps the two options from being independent, conflicting verbosity knobs.
        Log ResolveLog(ParseResult pr)
        {
            bool logLevelExplicit = pr.GetResult(logLevelOption) is { Implicit: false };
            if (!logLevelExplicit && pr.GetValue(quietOption))
            {
                return new Log(LogLevel.Error);
            }
            return new Log(pr.GetValue(logLevelOption));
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

            var extract = new Command("extract", "Bulk-extract files from storage to a destination directory, preserving original paths.")
            {
                storageArg, outputArg, productOption, listFileOption, maskOption,
                onMissingOption, existingOption, dryRunOption, jobsOption, progressOption, quietOption, logLevelOption
            };
            extract.SetAction(parseResult => ExtractCommand.Run(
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
                parseResult.GetValue(progressOption)));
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
            list.SetAction(parseResult => ListCommand.Run(
                parseResult.GetValue(storageArg)!,
                parseResult.GetValue(maskOption)!,
                parseResult.GetValue(listFileOption),
                parseResult.GetValue(productOption),
                parseResult.GetValue(formatOption),
                parseResult.GetValue(longOption),
                parseResult.GetValue(limitOption),
                ResolveLog(parseResult)));
            rootCommand.Add(list);
        }

        // info
        {
            var info = new Command("info", "Show storage metadata: product, entry counts, and whether names are resolvable.")
            {
                storageArg, productOption, listFileOption, quietOption, logLevelOption
            };
            info.SetAction(parseResult => InfoCommand.Run(
                parseResult.GetValue(storageArg)!,
                parseResult.GetValue(productOption),
                parseResult.GetValue(listFileOption),
                ResolveLog(parseResult)));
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
            get.SetAction(parseResult => GetCommand.Run(
                parseResult.GetValue(storageArg)!,
                parseResult.GetValue(outputArg)!,
                parseResult.GetValue(idOption),
                parseResult.GetValue(hashOption),
                parseResult.GetValue(nameOption),
                parseResult.GetValue(listFileOption),
                parseResult.GetValue(productOption),
                ResolveLog(parseResult)));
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
            fetch.SetAction(parseResult => FetchCommand.Run(
                parseResult.GetValue(urlArg)!,
                parseResult.GetValue(outputOption)!,
                ResolveLog(parseResult)));
            rootCommand.Add(fetch);
        }

        return rootCommand.Parse(args).Invoke();
    }
}
