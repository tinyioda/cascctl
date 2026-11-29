using CascKit;

namespace CascCtl.Commands;

internal static class ExtractCommand
{
    public static async Task<int> Run(
        string storagePath,
        string outputDir,
        string mask,
        string? listFile,
        string? product,
        OnMissingPolicy onMissing,
        ExistingPolicy existing,
        bool dryRun,
        int jobs,
        Log log,
        int progressInterval,
        bool stats,
        CancellationToken ct)
    {
        var logger = new LogLoggerAdapter(log);
        var storage = await CascStorage.OpenAsync(storagePath, product, listFile, logger, ct);
        if (!storage.NamesResolved)
        {
            log.Warning("Note: no --listfile given and this storage's root does not self-describe names; entries will be addressable by numeric ID only and skipped during extraction.");
        }

        log.Info($"{(dryRun ? "Scanning" : "Extracting")} matching entries" + (jobs > 1 && !dryRun ? $" ({jobs} parallel workers)" : "") + "...");

        long processed = 0, extracted = 0, skipped = 0, failed = 0, bytesDone = 0;
        string SizeSuffix() => stats ? $", ~{Interlocked.Read(ref bytesDone) / (1024.0 * 1024.0):N0} MB" : "";

        var progress = new Progress<OperationProgress>(p =>
        {
            Interlocked.Exchange(ref processed, p.Processed);
            Interlocked.Exchange(ref extracted, p.Succeeded);
            Interlocked.Exchange(ref skipped, p.Skipped);
            Interlocked.Exchange(ref failed, p.Failed);
            Interlocked.Exchange(ref bytesDone, p.BytesDone);
            if (progressInterval > 0 && p.Processed % progressInterval == 0)
            {
                log.Info($"... {p.Processed}/{p.Total} processed, {p.Succeeded} extracted, {p.Skipped} skipped, {p.Failed} failed{SizeSuffix()}");
            }
        });

        if (log.IsEnabled(LogLevel.Trace))
        {
            storage.FileProcessed += (_, e) =>
            {
                string verb = e.Outcome switch
                {
                    OperationOutcome.Succeeded when dryRun => "would extract",
                    OperationOutcome.Succeeded => "extracted",
                    OperationOutcome.Skipped => "skipped",
                    _ => "failed",
                };
                log.Trace($"{verb}{(e.Detail is null ? "" : $" ({e.Detail})")}: {e.Path}");
            };
        }

        var options = new ExtractOptions(mask, onMissing, existing, dryRun, jobs);
        var result = await storage.ExtractAsync(outputDir, options, progress, ct);

        Console.WriteLine();
        Console.WriteLine($"{(dryRun ? "DRY RUN " : "")}DONE. total={result.Total} extracted={result.Extracted} skipped={result.Skipped} failed={result.Failed}" +
            (stats ? $", ~{result.BytesDone / (1024.0 * 1024.0):N0} MB" : "") + $" ({result.Duration.TotalSeconds:N1}s)");
        if (result.Failed > 0)
        {
            Console.WriteLine($"See {Path.Combine(outputDir, "_errors.log")} for details.");
        }
        return result.Failed > 0 ? 1 : 0;
    }
}
