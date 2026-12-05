using System.Text.Json;
using LyricsFinder.Core.Models;

namespace LyricsFinder.Core.Services;

/// <summary>
/// Searches legal online audio sources:
/// 1) iTunes Search API (official 30-second previews)
/// 2) Internet Archive Audio (public domain / Creative Commons downloadable MP3 files)
/// </summary>
public sealed class OnlineMp3SearchService
{
    private readonly HttpClient _httpClient;

    public OnlineMp3SearchService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<Mp3TrackItem>> SearchAsync(
        string keyword,
        bool includeItunes = true,
        bool includeInternetArchive = true,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return Array.Empty<Mp3TrackItem>();
        }

        var trimmed = keyword.Trim();
        var tasks = new List<Task<IReadOnlyList<Mp3TrackItem>>>();

        if (includeItunes)
        {
            tasks.Add(SearchItunesSafeAsync(trimmed, cancellationToken));
        }

        if (includeInternetArchive)
        {
            tasks.Add(SearchInternetArchiveSafeAsync(trimmed, cancellationToken));
        }

        var batches = await Task.WhenAll(tasks);
        return batches.SelectMany(b => b).ToList();
    }

    public async Task DownloadMp3Async(
        string downloadUrl,
        string destinationPath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength;
        await using var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken);

        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await using var destStream = File.Create(destinationPath);
        var buffer = new byte[81920];
        long totalRead = 0;
        int bytesRead;

        while ((bytesRead = await sourceStream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await destStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            totalRead += bytesRead;

            if (totalBytes is > 0)
            {
                progress?.Report(Math.Min(100.0, totalRead * 100.0 / totalBytes.Value));
            }
        }

        progress?.Report(100.0);
    }

    private async Task<IReadOnlyList<Mp3TrackItem>> SearchItunesSafeAsync(string keyword, CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(12));

            var url = $"https://itunes.apple.com/search?term={Uri.EscapeDataString(keyword)}&media=music&entity=song&limit=15&country=TW";
            using var response = await _httpClient.GetAsync(url, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return Array.Empty<Mp3TrackItem>();
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token);

            if (!doc.RootElement.TryGetProperty("results", out var resultsProp) ||
                resultsProp.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<Mp3TrackItem>();
            }

            var items = new List<Mp3TrackItem>();
            foreach (var entry in resultsProp.EnumerateArray())
            {
                var previewUrl = entry.TryGetProperty("previewUrl", out var p) ? p.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(previewUrl))
                {
                    continue;
                }

                var title = entry.TryGetProperty("trackName", out var t) ? t.GetString() ?? string.Empty : string.Empty;
                var artist = entry.TryGetProperty("artistName", out var a) ? a.GetString() ?? string.Empty : string.Empty;
                var album = entry.TryGetProperty("collectionName", out var al) ? al.GetString() ?? string.Empty : string.Empty;
                var webUrl = entry.TryGetProperty("trackViewUrl", out var w) ? w.GetString() ?? string.Empty : string.Empty;

                double? duration = null;
                if (entry.TryGetProperty("trackTimeMillis", out var msProp) && msProp.TryGetDouble(out var ms) && ms > 0)
                {
                    duration = Math.Round(ms / 1000.0, 1);
                }

                items.Add(new Mp3TrackItem
                {
                    SourceKind = Mp3SourceKind.ItunesPreview,
                    Title = title,
                    Artist = artist,
                    Album = album,
                    DurationSeconds = duration,
                    StreamUrl = previewUrl,
                    WebUrl = webUrl
                });
            }

            return items;
        }
        catch
        {
            return Array.Empty<Mp3TrackItem>();
        }
    }

    private async Task<IReadOnlyList<Mp3TrackItem>> SearchInternetArchiveSafeAsync(string keyword, CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(14));

            var query = $"({keyword}) AND mediatype:audio AND format:\"VBR MP3\"";
            var searchUrl =
                $"https://archive.org/advancedsearch.php?q={Uri.EscapeDataString(query)}&fl[]=identifier&fl[]=title&fl[]=creator&rows=6&page=1&output=json";

            using var response = await _httpClient.GetAsync(searchUrl, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return Array.Empty<Mp3TrackItem>();
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token);

            if (!doc.RootElement.TryGetProperty("response", out var respProp) ||
                !respProp.TryGetProperty("docs", out var docsProp) ||
                docsProp.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<Mp3TrackItem>();
            }

            var candidates = new List<(string Identifier, string Title, string Creator)>();
            foreach (var item in docsProp.EnumerateArray())
            {
                var id = item.TryGetProperty("identifier", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                var title = ExtractStringOrFirst(item, "title");
                var creator = ExtractStringOrFirst(item, "creator");
                candidates.Add((id, string.IsNullOrWhiteSpace(title) ? id : title, creator));
            }

            var metadataTasks = candidates.Select(c => FetchArchiveMp3FileAsync(c.Identifier, c.Title, c.Creator, timeoutCts.Token));
            var resolved = await Task.WhenAll(metadataTasks);

            return resolved.Where(r => r is not null).Cast<Mp3TrackItem>().ToList();
        }
        catch
        {
            return Array.Empty<Mp3TrackItem>();
        }
    }

    private async Task<Mp3TrackItem?> FetchArchiveMp3FileAsync(
        string identifier,
        string fallbackTitle,
        string creator,
        CancellationToken cancellationToken)
    {
        try
        {
            var metaUrl = $"https://archive.org/metadata/{Uri.EscapeDataString(identifier)}/files";
            using var resp = await _httpClient.GetAsync(metaUrl, cancellationToken);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!doc.RootElement.TryGetProperty("result", out var filesProp) ||
                filesProp.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (var file in filesProp.EnumerateArray())
            {
                var name = file.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                if (!name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var encodedFilePath = string.Join("/", name.Split('/').Select(Uri.EscapeDataString));
                var mp3Url = $"https://archive.org/download/{Uri.EscapeDataString(identifier)}/{encodedFilePath}";

                long? sizeBytes = null;
                if (file.TryGetProperty("size", out var sProp) && long.TryParse(sProp.GetString(), out var parsedSize))
                {
                    sizeBytes = parsedSize;
                }

                double? duration = null;
                if (file.TryGetProperty("length", out var lProp) && double.TryParse(lProp.GetString(), out var parsedLen))
                {
                    duration = Math.Round(parsedLen, 1);
                }

                var trackTitle = file.TryGetProperty("title", out var tProp) && !string.IsNullOrWhiteSpace(tProp.GetString())
                    ? tProp.GetString()!.Trim()
                    : fallbackTitle;

                return new Mp3TrackItem
                {
                    SourceKind = Mp3SourceKind.InternetArchive,
                    Title = trackTitle,
                    Artist = creator,
                    Album = identifier,
                    FileName = Path.GetFileName(name),
                    FileSizeBytes = sizeBytes,
                    DurationSeconds = duration,
                    StreamUrl = mp3Url,
                    DownloadUrl = mp3Url,
                    WebUrl = $"https://archive.org/details/{Uri.EscapeDataString(identifier)}"
                };
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static string ExtractStringOrFirst(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop))
        {
            return string.Empty;
        }

        if (prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString() ?? string.Empty;
        }

        if (prop.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in prop.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                {
                    return item.GetString()!;
                }
            }
        }

        return string.Empty;
    }
}
