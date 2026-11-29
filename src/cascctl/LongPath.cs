using System.Runtime.InteropServices;

namespace CascCtl;

internal static class LongPath
{
    /// <summary>Bypasses the 260-character MAX_PATH limit on Windows by prefixing with
    /// \\?\ (or \\?\UNC\ for network paths). No-op on macOS/Linux, which have no such limit.
    /// CASC trees routinely nest deep enough to exceed it.</summary>
    public static string Resolve(string path)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return path;
        }

        string full = Path.GetFullPath(path);
        if (full.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return full;
        }

        return full.StartsWith(@"\\", StringComparison.Ordinal)
            ? @"\\?\UNC\" + full[2..]
            : @"\\?\" + full;
    }
}
