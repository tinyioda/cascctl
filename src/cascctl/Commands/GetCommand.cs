using System.Globalization;
using CascKit;

namespace CascCtl.Commands;

internal static class GetCommand
{
    public static async Task<int> Run(
        string storagePath,
        string outputFile,
        int? id,
        string? hash,
        string? name,
        string? listFile,
        string? product,
        Log log,
        CancellationToken ct)
    {
        int specified = (id is not null ? 1 : 0) + (hash is not null ? 1 : 0) + (name is not null ? 1 : 0);
        if (specified != 1)
        {
            log.Error("Specify exactly one of --id, --hash, or --name.");
            return 1;
        }

        var storage = await CascStorage.OpenAsync(storagePath, product, listFile, new LogLoggerAdapter(log), ct);

        Stream stream;
        try
        {
            stream = id is not null ? storage.Handler.OpenFile(id.Value)
                : hash is not null ? storage.Handler.OpenFile(ulong.Parse(hash, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
                : storage.Handler.OpenFile(name!);
        }
        catch (Exception ex)
        {
            log.Error($"Could not open the requested file: {ex.Message}");
            return 2;
        }

        using (stream)
        {
            string resolvedOut = LongPath.Resolve(outputFile);
            Directory.CreateDirectory(Path.GetDirectoryName(resolvedOut) is { Length: > 0 } dir ? dir : ".");
            using var outFile = File.Create(resolvedOut);
            await stream.CopyToAsync(outFile, ct);
        }

        log.Info($"Wrote {outputFile}");
        return 0;
    }
}
