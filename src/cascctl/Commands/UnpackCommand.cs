using CascKit;

namespace CascCtl.Commands;

/// <summary>Reads back a cascctl pack (see <see cref="PackCommand"/>) - cascctl's own archive
/// format, not a real CASC storage.</summary>
internal static class UnpackCommand
{
    public static async Task<int> Run(string packDir, string outputDir, string mask, ExistingPolicy existing, int jobs, Log log, CancellationToken ct)
    {
        if (!File.Exists(Path.Combine(packDir, "manifest.csv")))
        {
            log.Error($"Not a cascctl pack (missing manifest.csv): {packDir}");
            return 2;
        }

        log.Info($"Unpacking matching entries" + (jobs > 1 ? $" ({jobs} parallel workers)" : "") + "...");

        var archive = new PackArchive(new LogLoggerAdapter(log));
        if (log.IsEnabled(LogLevel.Trace))
        {
            archive.FileProcessed += (_, e) =>
            {
                string verb = e.Outcome switch
                {
                    OperationOutcome.Succeeded => "unpacked",
                    OperationOutcome.Skipped => "skipped",
                    _ => "failed",
                };
                log.Trace($"{verb}{(e.Detail is null ? "" : $" ({e.Detail})")}: {e.Path}");
            };
        }

        var options = new UnpackOptions(mask, existing, jobs);
        var result = await archive.UnpackAsync(packDir, outputDir, options, ct: ct);

        Console.WriteLine();
        Console.WriteLine($"DONE. total={result.Total} extracted={result.Unpacked} skipped={result.Skipped} failed={result.Failed} ({result.Duration.TotalSeconds:N1}s)");
        if (result.Failed > 0)
        {
            Console.WriteLine($"See {Path.Combine(outputDir, "_errors.log")} for details.");
        }
        return result.Failed > 0 ? 1 : 0;
    }
}
