using System.Collections.Concurrent;

namespace CascCtl.Commands;

/// <summary>Reads back a cascctl pack (see <see cref="PackCommand"/>) - cascctl's own archive
/// format, not a real CASC storage.</summary>
internal static class UnpackCommand
{
    private const string ManifestFileName = "manifest.csv";

    private sealed record Entry(string Path, string Hash, long Size);

    public static int Run(string packDir, string outputDir, string mask, ExistingPolicy existing, int jobs, Log log)
    {
        string manifestPath = Path.Combine(packDir, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            log.Error($"Not a cascctl pack (missing {ManifestFileName}): {packDir}");
            return 2;
        }

        var maskRegex = Glob.ToRegex(mask);
        var entries = new List<Entry>();
        foreach (var line in File.ReadLines(manifestPath).Skip(1))
        {
            if (line.Length == 0) continue;
            var parts = line.Split(';');
            if (parts.Length != 3) continue;
            string relPath = parts[0].Replace('/', Path.DirectorySeparatorChar);
            if (!maskRegex.IsMatch(relPath)) continue;
            entries.Add(new Entry(relPath, parts[1], long.Parse(parts[2])));
        }

        Directory.CreateDirectory(outputDir);
        using var errLog = new StreamWriter(Path.Combine(outputDir, "_errors.log"), append: true) { AutoFlush = false };
        var errLock = new object();
        var knownDirs = new ConcurrentDictionary<string, bool>();

        log.Info($"Unpacking {entries.Count} files" + (jobs > 1 ? $" ({jobs} parallel workers)" : "") + "...");

        long extracted = 0, skipped = 0, failed = 0;

        void ProcessOne(Entry entry)
        {
            string outPath = LongPath.Resolve(Path.Combine(outputDir, entry.Path));

            if (existing != ExistingPolicy.Overwrite && File.Exists(outPath))
            {
                if (existing == ExistingPolicy.Skip)
                {
                    Interlocked.Increment(ref skipped);
                    return;
                }

                lock (errLock) { errLog.WriteLine($"{entry.Path}\tALREADY_EXISTS"); }
                Interlocked.Increment(ref failed);
                return;
            }

            try
            {
                string blobPath = Path.Combine(packDir, "data", entry.Hash[..2], entry.Hash + ".blte");
                using var blteFile = File.OpenRead(blobPath);
                byte[] content = Blte.Decode(blteFile);

                // GetOrAdd (not TryAdd-then-create): guarantees CreateDirectory has completed by
                // the time any caller proceeds - see ExtractCommand.EnsureDirectory for why.
                string? dir = Path.GetDirectoryName(outPath);
                if (dir is { Length: > 0 })
                {
                    knownDirs.GetOrAdd(dir, d => { Directory.CreateDirectory(d); return true; });
                }

                File.WriteAllBytes(outPath, content);
                Interlocked.Increment(ref extracted);
                if (log.IsEnabled(LogLevel.Trace)) log.Trace($"unpacked: {entry.Path}");
            }
            catch (Exception ex)
            {
                lock (errLock) { errLog.WriteLine($"{entry.Path}\t{ex.GetType().Name}: {ex.Message}"); }
                Interlocked.Increment(ref failed);
                if (log.IsEnabled(LogLevel.Trace)) log.Trace($"failed ({ex.GetType().Name}): {entry.Path}");
            }
        }

        if (jobs <= 1)
        {
            foreach (var entry in entries) ProcessOne(entry);
        }
        else
        {
            Parallel.ForEach(entries, new ParallelOptions { MaxDegreeOfParallelism = jobs }, ProcessOne);
        }

        errLog.Flush();

        Console.WriteLine();
        Console.WriteLine($"DONE. total={entries.Count} extracted={extracted} skipped={skipped} failed={failed}");
        if (failed > 0)
        {
            Console.WriteLine($"See {Path.Combine(outputDir, "_errors.log")} for details.");
        }
        return failed > 0 ? 1 : 0;
    }
}
