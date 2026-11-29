using System.Text.RegularExpressions;

namespace CascCtl;

internal static class Glob
{
    /// <summary>Compiles a simple wildcard pattern (* and ?) into a case-insensitive regex
    /// matched against a full relative path.</summary>
    public static Regex ToRegex(string pattern)
    {
        string escaped = Regex.Escape(pattern)
            .Replace(@"\*", ".*")
            .Replace(@"\?", ".");
        return new Regex("^" + escaped + "$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }
}
