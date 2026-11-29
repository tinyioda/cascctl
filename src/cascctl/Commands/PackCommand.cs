using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace CascCtl.Commands;

/// <summary>
/// cascctl's own lightweight archive format - NOT a real CASC storage. See the `pack`/`unpack`
/// command descriptions and the README for why: the root/encoding/index layer that makes a CASC
/// storage readable by its original game client is per-title and not publicly documented well
/// enough to reproduce generically. This format reuses BLTE block encoding (the one CASC layer
/// that *is* well documented) for content, plus a trivial manifest - readable only by cascctl's
/// own `unpack`, never by a real game client or other CASC tooling.
/// </summary>
internal static class PackCommand
{
    private const string MarkerFileName = "cascctl-pack.txt";
    private const string ManifestFileName = "manifest.csv";

    public static int Run(string inputDir, string outputDir, string mask, ExistingPolicy existing, int jobs, Log log)
    {
        if (!Directory.Exists(inputDir))
        {
            log.Error($"Input directory not found: {inputDir}");
            return 2;
        }

        Directory.CreateDirectory(outputDir);
        Directory.CreateDirectory(Path.Combine(outputDir, "data"));
        File.WriteAllText(Path.Combine(outputDir, MarkerFileName),
            "This is a cascctl pack - cascctl's own archive format, not a real CASC game storage.\n" +
            "Read it back with: cascctl unpack <this directory> <output directory>\n");

        var maskRegex = Glob.ToRegex(mask);
        var files = Directory.EnumerateFiles(inputDir, "*", SearchOption.AllDirectories)
            .Select(f => (Full: f, Rel: Path.GetRelativePath(inputDir, f)))
            .Where(f => maskRegex.IsMatch(f.Rel))
            .ToList();

        log.Info($"Packing {files.Count} files" + (jobs > 1 ? $" ({jobs} parallel workers)" : "") + "...");

        var knownDirs = new ConcurrentDictionary<string, bool>();
        var manifestLines = new ConcurrentQueue<string>();
        long packed = 0, failed = 0;
        var errLock = new object();
        using var errLog = new StreamWriter(Path.Combine(outputDir, "_errors.log"), append: true) { AutoFlush = false };

        void ProcessOne((string Full, string Rel) file)
        {
            try
            {
                byte[] content = File.ReadAllBytes(file.Full);
                string hash = Convert.ToHexStringLower(SHA256.HashData(content));
                string blobDir = Path.Combine(outputDir, "data", hash[..2]);
                string blobPath = Path.Combine(blobDir, hash + ".blte");

                // GetOrAdd (not TryAdd-then-create): guarantees CreateDirectory has completed by
                // the time any caller proceeds - see ExtractCommand.EnsureDirectory for why.
                knownDirs.GetOrAdd(blobDir, d => { Directory.CreateDirectory(d); return true; });

                if (existing == ExistingPolicy.Overwrite || !File.Exists(blobPath))
                {
                    using var outFile = File.Create(blobPath);
                    Blte.Encode(content, outFile);
                }

                manifestLines.Enqueue($"{file.Rel.Replace('\\', '/')};{hash};{content.Length}");
                Interlocked.Increment(ref packed);
                if (log.IsEnabled(LogLevel.Trace)) log.Trace($"packed: {file.Rel} -> data/{hash[..2]}/{hash}.blte");
            }
            catch (Exception ex)
            {
                lock (errLock) { errLog.WriteLine($"{file.Rel}\t{ex.GetType().Name}: {ex.Message}"); }
                Interlocked.Increment(ref failed);
                if (log.IsEnabled(LogLevel.Trace)) log.Trace($"failed ({ex.GetType().Name}): {file.Rel}");
            }
        }

        if (jobs <= 1)
        {
            foreach (var file in files) ProcessOne(file);
        }
        else
        {
            Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = jobs }, ProcessOne);
        }

        string manifestPath = Path.Combine(outputDir, ManifestFileName);
        bool manifestExisted = File.Exists(manifestPath);
        using (var manifest = new StreamWriter(manifestPath, append: manifestExisted))
        {
            if (!manifestExisted)
            {
                manifest.WriteLine("path;hash;size");
            }
            foreach (var line in manifestLines)
            {
                manifest.WriteLine(line);
            }
        }

        errLog.Flush();

        Console.WriteLine();
        Console.WriteLine($"DONE. total={files.Count} packed={packed} failed={failed}");
        if (failed > 0)
        {
            Console.WriteLine($"See {Path.Combine(outputDir, "_errors.log")} for details.");
        }
        return failed > 0 ? 1 : 0;
    }
}
