namespace CascCtl.Commands;

internal static class InfoCommand
{
    public static int Run(string storagePath, string? product, string? listFile, bool quiet)
    {
        var (handler, root, namesResolved) = StorageOpener.Open(storagePath, product, listFile, quiet);

        int fileCount = 0, folderCount = 0;
        void CountTree(CASCLib.CASCFolder f)
        {
            fileCount += f.Files.Count;
            foreach (var sub in f.Folders.Values)
            {
                folderCount++;
                CountTree(sub);
            }
        }
        CountTree(root);

        Console.WriteLine($"Storage path       : {storagePath}");
        Console.WriteLine($"Product             : {(product is null ? "(auto-detected)" : product)}");
        Console.WriteLine($"Root entry count    : {handler.Root.Count}");
        Console.WriteLine($"Root total count    : {handler.Root.CountTotal}");
        Console.WriteLine($"Names resolved      : {(namesResolved ? "yes" : "no (pass --listfile to resolve names for an ID-indexed root)")}");
        Console.WriteLine($"Named files in tree : {fileCount}");
        Console.WriteLine($"Named folders in tree: {folderCount}");
        return 0;
    }
}
