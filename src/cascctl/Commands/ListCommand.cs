using System.Text.Json;
using CASCLib;

namespace CascCtl.Commands;

internal enum ListFormat { Text, Json }

internal static class ListCommand
{
    public static int Run(
        string storagePath,
        string mask,
        string? listFile,
        string? product,
        ListFormat format,
        bool includeSize,
        int? limit,
        bool quiet)
    {
        var (handler, root, namesResolved) = StorageOpener.Open(storagePath, product, listFile, quiet);
        if (!namesResolved && !quiet)
        {
            Console.Error.WriteLine("Note: no --listfile given and this storage's root does not self-describe names; nothing to list by path.");
        }

        var maskRegex = Glob.ToRegex(mask);
        IEnumerable<(string Path, CASCFile File)> entries = StorageOpener.Walk(root).Where(e => maskRegex.IsMatch(e.Path));
        if (limit is { } n)
        {
            entries = entries.Take(n);
        }

        if (format == ListFormat.Json)
        {
            Console.Write("[");
            bool first = true;
            foreach (var (path, file) in entries)
            {
                if (!first) Console.Write(",");
                first = false;
                var obj = includeSize
                    ? new { path, hash = file.Hash.ToString("X16"), size = SafeSize(file, handler) }
                    : (object)new { path, hash = file.Hash.ToString("X16") };
                Console.Write(JsonSerializer.Serialize(obj));
            }
            Console.WriteLine("]");
        }
        else
        {
            foreach (var (path, file) in entries)
            {
                Console.WriteLine(includeSize ? $"{SafeSize(file, handler),14}  {path}" : path);
            }
        }

        return 0;
    }

    private static long SafeSize(CASCFile file, CASCHandler handler)
    {
        try { return file.GetSize(handler); }
        catch { return -1; }
    }
}
