using System.Globalization;
using CASCLib;

namespace CascCtl.Commands;

internal enum OnMissingPolicy { Skip, Fail }
internal enum ExistingPolicy { Skip, Overwrite, Fail }

internal static class ExtractCommand
{
    public static int Run(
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
        int progressInterval)
    {
        var (handler, root, namesResolved) = StorageOpener.Open(storagePath, product, listFile, log);
        if (!namesResolved)
        {
            log.Warning("Note: no --listfile given and this storage's root does not self-describe names; entries will be addressable by numeric ID only and skipped during extraction.");
        }

        Directory.CreateDirectory(outputDir);
        using var errLog = new StreamWriter(Path.Combine(outputDir, "_errors.log"), append: true) { AutoFlush = false };
        using var skipLog = new StreamWriter(Path.Combine(outputDir, "_skipped.log"), append: true) { AutoFlush = false };
        var logLock = new object();

        var maskRegex = Glob.ToRegex(mask);
        var entries = StorageOpener.Walk(root).Where(e => maskRegex.IsMatch(e.Path)).ToList();

        long total = entries.Count, processed = 0, extracted = 0, skipped = 0, failed = 0;

        log.Info($"{(dryRun ? "Scanning" : "Extracting")} {total} matching entries" + (jobs > 1 && !dryRun ? $" ({jobs} parallel workers)" : "") + "...");

        void Report()
        {
            if (progressInterval > 0)
            {
                long p = Interlocked.Read(ref processed);
                if (p % progressInterval == 0)
                {
                    log.Info($"... {p}/{total} processed, {Interlocked.Read(ref extracted)} extracted, {Interlocked.Read(ref skipped)} skipped, {Interlocked.Read(ref failed)} failed");
                }
            }
        }

        void ProcessOne((string Path, CASCFile File) entry)
        {
            Interlocked.Increment(ref processed);
            Report();

            string outPath = LongPath.Resolve(Path.Combine(outputDir, entry.Path));

            if (!dryRun && existing != ExistingPolicy.Overwrite && File.Exists(outPath))
            {
                if (existing == ExistingPolicy.Skip)
                {
                    Interlocked.Increment(ref skipped);
                    log.Trace($"skipped (already exists): {entry.File.FullName}");
                    return;
                }

                lock (logLock) { errLog.WriteLine($"{entry.File.FullName}\tALREADY_EXISTS"); }
                Interlocked.Increment(ref failed);
                log.Trace($"failed (already exists): {entry.File.FullName}");
                return;
            }

            using Stream? stream = StorageOpener.OpenByHash(handler, entry.File);
            if (stream is null)
            {
                if (onMissing == OnMissingPolicy.Fail)
                {
                    lock (logLock) { errLog.WriteLine($"{entry.File.FullName}\tMISSING_DATA"); }
                    Interlocked.Increment(ref failed);
                    log.Trace($"failed (data unavailable): {entry.File.FullName}");
                }
                else
                {
                    lock (logLock) { skipLog.WriteLine(entry.File.FullName); }
                    Interlocked.Increment(ref skipped);
                    log.Trace($"skipped (data unavailable): {entry.File.FullName}");
                }
                return;
            }

            if (dryRun)
            {
                Interlocked.Increment(ref extracted);
                log.Trace($"would extract: {entry.File.FullName}");
                return;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                using var outFile = File.Create(outPath);
                stream.CopyTo(outFile);
                Interlocked.Increment(ref extracted);
                log.Trace($"extracted: {entry.File.FullName} -> {outPath}");
            }
            catch (Exception ex)
            {
                lock (logLock) { errLog.WriteLine($"{entry.File.FullName}\t{ex.GetType().Name}: {ex.Message}"); }
                Interlocked.Increment(ref failed);
                log.Trace($"failed ({ex.GetType().Name}): {entry.File.FullName}");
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
        skipLog.Flush();

        Console.WriteLine();
        Console.WriteLine($"{(dryRun ? "DRY RUN " : "")}DONE. total={total} extracted={extracted} skipped={skipped} failed={failed}");
        if (failed > 0)
        {
            Console.WriteLine($"See {Path.Combine(outputDir, "_errors.log")} for details.");
        }
        return failed > 0 ? 1 : 0;
    }
}
