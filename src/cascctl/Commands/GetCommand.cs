using System.Globalization;

namespace CascCtl.Commands;

internal static class GetCommand
{
    public static int Run(
        string storagePath,
        string outputFile,
        int? id,
        string? hash,
        string? name,
        string? listFile,
        string? product,
        bool quiet)
    {
        int specified = (id is not null ? 1 : 0) + (hash is not null ? 1 : 0) + (name is not null ? 1 : 0);
        if (specified != 1)
        {
            Console.Error.WriteLine("Specify exactly one of --id, --hash, or --name.");
            return 1;
        }

        var (handler, _, _) = StorageOpener.Open(storagePath, product, listFile, quiet);

        Stream stream;
        try
        {
            stream = id is not null ? handler.OpenFile(id.Value)
                : hash is not null ? handler.OpenFile(ulong.Parse(hash, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
                : handler.OpenFile(name!);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Could not open the requested file: {ex.Message}");
            return 2;
        }

        using (stream)
        {
            string resolvedOut = LongPath.Resolve(outputFile);
            Directory.CreateDirectory(Path.GetDirectoryName(resolvedOut) is { Length: > 0 } dir ? dir : ".");
            using var outFile = File.Create(resolvedOut);
            stream.CopyTo(outFile);
        }

        if (!quiet)
        {
            Console.Error.WriteLine($"Wrote {outputFile}");
        }
        return 0;
    }
}
