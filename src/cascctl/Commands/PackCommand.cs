using CascKit;

namespace CascCtl.Commands;

/// <summary>
/// cascctl's own lightweight archive format - NOT a real CASC storage. See the `pack`/`unpack`
/// command descriptions and the README for why: the root/encoding/index layer that makes a CASC
/// storage readable by its original client is per-title and not publicly documented well enough
/// to reproduce generically. This format reuses BLTE block encoding (the one CASC layer that *is*
/// well documented) for content, plus a trivial manifest - readable only by cascctl's own
/// `unpack`, never by a real game client or other CASC tooling. The actual pack/unpack mechanics
/// live in CascKit's <see cref="PackArchive"/>; this is just the console-formatting wrapper.
/// </summary>
internal static class PackCommand
{
    public static async Task<int> Run(string inputDir, string outputDir, string mask, ExistingPolicy existing, int jobs, Log log, CancellationToken ct)
    {
        if (!Directory.Exists(inputDir))
        {
            log.Error($"Input directory not found: {inputDir}");
            return 2;
        }

        log.Info($"Packing matching entries" + (jobs > 1 ? $" ({jobs} parallel workers)" : "") + "...");

        var archive = new PackArchive(new LogLoggerAdapter(log));
        if (log.IsEnabled(LogLevel.Trace))
        {
            archive.FileProcessed += (_, e) =>
                log.Trace($"{(e.Outcome == OperationOutcome.Succeeded ? "packed" : "failed")}{(e.Detail is null ? "" : $" ({e.Detail})")}: {e.Path}");
        }

        var options = new PackOptions(mask, existing, jobs);
        var result = await archive.PackAsync(inputDir, outputDir, options, ct: ct);

        Console.WriteLine();
        Console.WriteLine($"DONE. total={result.Total} packed={result.Packed} failed={result.Failed} ({result.Duration.TotalSeconds:N1}s)");
        if (result.Failed > 0)
        {
            Console.WriteLine($"See {Path.Combine(outputDir, "_errors.log")} for details.");
        }
        return result.Failed > 0 ? 1 : 0;
    }
}
