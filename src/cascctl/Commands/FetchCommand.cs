using CascKit;

namespace CascCtl.Commands;

/// <summary>Generic convenience downloader, mainly intended for grabbing a listfile CSV from
/// wherever a given storage format's community hosts one, so it can be passed to --listfile.</summary>
internal static class FetchCommand
{
    public static async Task<int> Run(string url, string output, Log log, CancellationToken ct)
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
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();
            using var src = await response.Content.ReadAsStreamAsync(ct);
            using var dst = File.Create(resolvedOut);
            await src.CopyToAsync(dst, ct);
        }
        catch (Exception ex)
        {
            log.Error($"Fetch failed: {ex.Message}");
            return 1;
        }

        log.Info($"Saved {url} -> {output}");
        return 0;
    }
}
