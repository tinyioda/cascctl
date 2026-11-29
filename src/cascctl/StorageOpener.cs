using System.Reflection;
using CASCLib;

namespace CascCtl;

/// <summary>
/// Shared logic for opening a local CASC storage and building its full named entry tree.
/// Used by every command that needs to read storage contents (extract, list, info, get).
/// </summary>
internal static class StorageOpener
{
    public static (CASCHandler Handler, CASCFolder Root, bool NamesResolved) Open(
        string storagePath, string? product, string? listFile, Log log)
    {
        CASCConfig.ThrowOnFileNotFound = false;
        CASCConfig.ThrowOnMissingDecryptionKey = false;
        CASCConfig.ValidateData = false;

        log.Info($"Opening storage: {storagePath}" + (product is null ? "" : $" (product: {product})"));

        // CascLib writes unconditional timing diagnostics straight to Console.Out (PerfCounter),
        // with no public option to disable it. That's harmless for extract's own progress-to-
        // stderr, but it would corrupt list's --format json output, which also goes to stdout.
        // Swallow it here rather than reroute every command's own stdout.
        CASCHandler handler;
        TextWriter realOut = Console.Out;
        try
        {
            Console.SetOut(TextWriter.Null);
            handler = CASCHandler.OpenLocalStorage(storagePath, product ?? "", null);

            // LoadListFile() must always be called, even with no user-supplied listfile: some root
            // formats are self-describing, and this call is what parses the storage's own embedded
            // name database (its `path` argument is ignored entirely in that case). For ID-indexed
            // roots, a real external listfile path is required to resolve any names at all - without
            // one, entries stay addressable only by their numeric ID, which extract/list/get all
            // still support via --id/--hash.
        }
        finally
        {
            Console.SetOut(realOut);
        }

        bool namesResolved = true;
        try
        {
            Console.SetOut(TextWriter.Null);
            handler.Root.LoadListFile(listFile ?? string.Empty, null);
        }
        catch (Exception) when (listFile is null)
        {
            namesResolved = false;
        }
        finally
        {
            Console.SetOut(realOut);
        }

        // RootHandlerBase.GetAllEntries() / CreateStorageTree() silently filter by the Locale
        // property, but its setter is `protected`, and CreateStorageTree() itself is `protected`
        // rather than public in this package version (1.0.23). The public SetFlags() helper does
        // both, but only populates correctly for an ID-indexed, locale-based root - it was
        // confirmed to return an empty tree against a self-describing root in testing. Reach both
        // protected members via reflection; this is simply exercising functionality the library
        // already implements but doesn't expose publicly, not working around broken behavior.
        var localeSetter = typeof(RootHandlerBase).GetProperty("Locale")!.GetSetMethod(nonPublic: true)
            ?? throw new MissingMethodException("CASCLib.RootHandlerBase.Locale setter not found");
        localeSetter.Invoke(handler.Root, new object[] { LocaleFlags.All });

        var createTreeMethod = typeof(RootHandlerBase).GetMethod(
            "CreateStorageTree", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingMethodException("CASCLib.RootHandlerBase.CreateStorageTree not found");
        var root = (CASCFolder)createTreeMethod.Invoke(handler.Root, null)!;

        log.Debug($"Root entry count: {handler.Root.Count}, names resolved: {namesResolved}");

        return (handler, root, namesResolved);
    }

    /// <summary>Flattens the folder tree into a sequence of (path, file) pairs, depth-first.</summary>
    public static IEnumerable<(string Path, CASCFile File)> Walk(CASCFolder folder)
    {
        foreach (var kvp in folder.Files)
        {
            yield return (kvp.Value.FullName.Replace('/', Path.DirectorySeparatorChar), kvp.Value);
        }

        foreach (var kvp in folder.Folders)
        {
            foreach (var entry in Walk(kvp.Value))
            {
                yield return entry;
            }
        }
    }

    /// <summary>Opens a file by its exact enumerated hash (content/encoding key), not by name,
    /// so the specific variant that was enumerated is the one read back - re-resolving by name
    /// can silently pick a different locale/region copy when multiple entries share a name.
    /// Returns null if the underlying data isn't actually available (common for entries that are
    /// indexed but were never downloaded, e.g. an uninstalled optional component).</summary>
    public static Stream? OpenByHash(CASCHandler handler, CASCFile file)
    {
        try
        {
            return handler.OpenFile(file.Hash);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (Exception) when (handler.FileExists(file.Hash) is false)
        {
            return null;
        }
    }
}
