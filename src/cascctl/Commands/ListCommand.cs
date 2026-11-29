using System.Text.Json;
using CASCLib;
using CascKit;

namespace CascCtl.Commands;

internal enum ListFormat { Text, Json }

internal static class ListCommand
{
    public static async Task<int> Run(
        string storagePath,
        string mask,
        string? listFile,
        string? product,
        ListFormat format,
        bool includeSize,
        int? limit,
        Log log,
        CancellationToken ct)
    {
        var storage = await CascStorage.OpenAsync(storagePath, product, listFile, new LogLoggerAdapter(log), ct);
        if (!storage.NamesResolved)
        {
            log.Warning("Note: no --listfile given and this storage's root does not self-describe names; nothing to list by path.");
        }

        var maskRegex = Glob.ToRegex(mask);
        bool first = true;
        int count = 0;
        if (format == ListFormat.Json) Console.Write("[");

        await foreach (var (path, file) in storage.WalkAsync(ct))
        {
            if (!maskRegex.IsMatch(path)) continue;
            if (limit is { } n && count >= n) break;
            count++;

            if (format == ListFormat.Json)
            {
                if (!first) Console.Write(",");
                first = false;
                var obj = includeSize
                    ? new { path, hash = file.Hash.ToString("X16"), size = SafeSize(file, storage.Handler) }
                    : (object)new { path, hash = file.Hash.ToString("X16") };
                Console.Write(JsonSerializer.Serialize(obj));
            }
            else
            {
                Console.WriteLine(includeSize ? $"{SafeSize(file, storage.Handler),14}  {path}" : path);
            }
        }

        if (format == ListFormat.Json) Console.WriteLine("]");
        return 0;
    }

    private static long SafeSize(CASCFile file, CASCHandler handler)
    {
        try { return file.GetSize(handler); }
        catch { return -1; }
    }
}
