namespace CascCtl.Commands;

/// <summary>Generic convenience downloader, mainly intended for grabbing a listfile CSV from
/// wherever a given storage format's community hosts one, so it can be passed to --listfile.</summary>
internal static class FetchCommand
{
    public static int Run(string url, string output, bool quiet)
    {
        string resolvedOut = LongPath.Resolve(output);
        string? dir = Path.GetDirectoryName(resolvedOut);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        try
        {
            using var http = new HttpClient();
            using var response = http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();
            using var src = response.Content.ReadAsStream();
            using var dst = File.Create(resolvedOut);
            src.CopyTo(dst);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Fetch failed: {ex.Message}");
            return 1;
        }

        if (!quiet)
        {
            Console.Error.WriteLine($"Saved {url} -> {output}");
        }
        return 0;
    }
}
