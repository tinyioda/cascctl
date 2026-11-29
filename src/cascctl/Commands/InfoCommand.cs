using CascKit;

namespace CascCtl.Commands;

internal static class InfoCommand
{
    public static async Task<int> Run(string storagePath, string? product, string? listFile, Log log, CancellationToken ct)
    {
        var storage = await CascStorage.OpenAsync(storagePath, product, listFile, new LogLoggerAdapter(log), ct);
        var info = await storage.GetInfoAsync(product, ct);

        Console.WriteLine($"Storage path       : {storagePath}");
        Console.WriteLine($"Product             : {(info.Product is null ? "(auto-detected)" : info.Product)}");
        Console.WriteLine($"Root entry count    : {info.RootEntryCount}");
        Console.WriteLine($"Root total count    : {info.RootTotalCount}");
        Console.WriteLine($"Names resolved      : {(info.NamesResolved ? "yes" : "no (pass --listfile to resolve names for an ID-indexed root)")}");
        Console.WriteLine($"Named files in tree : {info.FileCount}");
        Console.WriteLine($"Named folders in tree: {info.FolderCount}");
        return 0;
    }
}
