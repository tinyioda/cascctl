using System.Collections.Concurrent;
using System.Globalization;
using CASCLib;

namespace CascCtl.Commands;

internal enum OnMissingPolicy { Skip, Fail }
internal enum ExistingPolicy { Skip, Overwrite, Fail }

internal static class ExtractCommand
{
    // Matches a CASC storage's typical compressed block size, and comfortably amortizes
    // per-call overhead for large files without over-buffering small ones (CopyTo still only
    // reads/writes what's actually available per call).
    private const int CopyBufferSize = 256 * 1024;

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
        int progressInterval,
        bool stats)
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

        // CASC trees are typically dominated by a modest number of distinct directories shared
        // across many files; Directory.CreateDirectory() already no-ops quickly when a directory
        // exists, but that's still a filesystem round trip on every single file. Track which
        // output directories are already known to exist so each one only hits the filesystem once.
        // Must be GetOrAdd, not TryAdd-then-create: GetOrAdd only returns once some thread's call
        // to the factory (the actual CreateDirectory) has completed, so every caller is guaranteed
        // the directory exists before it proceeds. TryAdd-then-create raced under concurrency - a
        // second thread could see the key added and skip creation before the first thread's
        // CreateDirectory call had actually finished, hitting DirectoryNotFoundException on write.
        var knownDirs = new ConcurrentDictionary<string, bool>();
        void EnsureDirectory(string dir)
        {
            knownDirs.GetOrAdd(dir, d => { Directory.CreateDirectory(d); return true; });
        }

        var maskRegex = Glob.ToRegex(mask);
        var entries = StorageOpener.Walk(root).Where(e => maskRegex.IsMatch(e.Path)).ToList();

        long total = entries.Count, processed = 0, extracted = 0, skipped = 0, failed = 0, bytesDone = 0;

        log.Info($"{(dryRun ? "Scanning" : "Extracting")} {total} matching entries" + (jobs > 1 && !dryRun ? $" ({jobs} parallel workers)" : "") + "...");

        string SizeSuffix() => stats ? $", ~{Interlocked.Read(ref bytesDone) / (1024.0 * 1024.0):N0} MB" : "";

        void Report()
        {
            if (progressInterval > 0)
            {
                long p = Interlocked.Read(ref processed);
                if (p % progressInterval == 0)
                {
                    log.Info($"... {p}/{total} processed, {Interlocked.Read(ref extracted)} extracted, {Interlocked.Read(ref skipped)} skipped, {Interlocked.Read(ref failed)} failed{SizeSuffix()}");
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
                    if (log.IsEnabled(LogLevel.Trace)) log.Trace($"skipped (already exists): {entry.File.FullName}");
                    return;
                }

                lock (logLock) { errLog.WriteLine($"{entry.File.FullName}\tALREADY_EXISTS"); }
                Interlocked.Increment(ref failed);
                if (log.IsEnabled(LogLevel.Trace)) log.Trace($"failed (already exists): {entry.File.FullName}");
                return;
            }

            using Stream? stream = StorageOpener.OpenByHash(handler, entry.File);
            if (stream is null)
            {
                if (onMissing == OnMissingPolicy.Fail)
                {
                    lock (logLock) { errLog.WriteLine($"{entry.File.FullName}\tMISSING_DATA"); }
                    Interlocked.Increment(ref failed);
                    if (log.IsEnabled(LogLevel.Trace)) log.Trace($"failed (data unavailable): {entry.File.FullName}");
                }
                else
                {
                    lock (logLock) { skipLog.WriteLine(entry.File.FullName); }
                    Interlocked.Increment(ref skipped);
                    if (log.IsEnabled(LogLevel.Trace)) log.Trace($"skipped (data unavailable): {entry.File.FullName}");
                }
                return;
            }

            if (dryRun)
            {
                Interlocked.Increment(ref extracted);
                if (stats)
                {
                    try { Interlocked.Add(ref bytesDone, entry.File.GetSize(handler)); } catch { /* best-effort */ }
                }
                if (log.IsEnabled(LogLevel.Trace)) log.Trace($"would extract: {entry.File.FullName}");
                return;
            }

            try
            {
                EnsureDirectory(Path.GetDirectoryName(outPath)!);
                using var outFile = File.Create(outPath, CopyBufferSize);
                stream.CopyTo(outFile, CopyBufferSize);
                if (stats)
                {
                    Interlocked.Add(ref bytesDone, outFile.Length);
                }
                Interlocked.Increment(ref extracted);
                if (log.IsEnabled(LogLevel.Trace)) log.Trace($"extracted: {entry.File.FullName} -> {outPath}");
            }
            catch (Exception ex)
            {
                lock (logLock) { errLog.WriteLine($"{entry.File.FullName}\t{ex.GetType().Name}: {ex.Message}"); }
                Interlocked.Increment(ref failed);
                if (log.IsEnabled(LogLevel.Trace)) log.Trace($"failed ({ex.GetType().Name}): {entry.File.FullName}");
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
        Console.WriteLine($"{(dryRun ? "DRY RUN " : "")}DONE. total={total} extracted={extracted} skipped={skipped} failed={failed}{SizeSuffix()}");
        if (failed > 0)
        {
            Console.WriteLine($"See {Path.Combine(outputDir, "_errors.log")} for details.");
        }
        return failed > 0 ? 1 : 0;
    }
}
