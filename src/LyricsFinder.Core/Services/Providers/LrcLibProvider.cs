using System.Net.Http.Json;
using System.Text.Json.Serialization;
using LyricsFinder.Core.Models;

namespace LyricsFinder.Core.Services.Providers;

public sealed class LrcLibProvider : ILyricsProvider
{
    private const string BaseUrl = "https://lrclib.net/api";
    private readonly HttpClient _httpClient;

    public string Name => "LRCLIB";

    public LrcLibProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<LyricsResult>> SearchAsync(
        SearchQuery query,
        CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string>();

        if (query.Mode == SearchMode.LyricsSnippet)
        {
            if (string.IsNullOrWhiteSpace(query.LyricsSnippet))
            {
                return Array.Empty<LyricsResult>();
            }

            queryParams.Add($"q={Uri.EscapeDataString(query.LyricsSnippet.Trim())}");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(query.Title))
            {
                queryParams.Add($"track_name={Uri.EscapeDataString(query.Title.Trim())}");
            }

            if (!string.IsNullOrWhiteSpace(query.Artist))
            {
                queryParams.Add($"artist_name={Uri.EscapeDataString(query.Artist.Trim())}");
            }

            if (!string.IsNullOrWhiteSpace(query.Album))
            {
                queryParams.Add($"album_name={Uri.EscapeDataString(query.Album.Trim())}");
            }

            // LRCLIB requires either q or track_name; if user only filled artist or album, use q.
            if (string.IsNullOrWhiteSpace(query.Title))
            {
                var combined = string.Join(" ",
                    new[] { query.Artist, query.Album }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));
                if (string.IsNullOrWhiteSpace(combined))
                {
                    return Array.Empty<LyricsResult>();
                }

                queryParams.Clear();
                queryParams.Add($"q={Uri.EscapeDataString(combined)}");
            }
        }

        var url = $"{BaseUrl}/search?{string.Join("&", queryParams)}";
        using var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Array.Empty<LyricsResult>();
        }

        var items = await response.Content.ReadFromJsonAsync<List<LrcLibItem>>(cancellationToken: cancellationToken);
        if (items is null || items.Count == 0)
        {
            return Array.Empty<LyricsResult>();
        }

        var results = new List<LyricsResult>();
        foreach (var item in items.Take(20))
        {
            var mapped = MapToResult(item);
            if (mapped is not null)
            {
                results.Add(mapped);
            }
        }

        return results;
    }

    public async Task<LyricsResult?> GetBestMatchAsync(
        string title,
        string artist,
        string? album = null,
        double? durationSeconds = null,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(artist))
        {
            var exactParams = new List<string>
            {
                $"track_name={Uri.EscapeDataString(title.Trim())}",
                $"artist_name={Uri.EscapeDataString(artist.Trim())}"
            };

            if (!string.IsNullOrWhiteSpace(album))
            {
                exactParams.Add($"album_name={Uri.EscapeDataString(album.Trim())}");
            }

            if (durationSeconds is > 0)
            {
                exactParams.Add($"duration={(int)Math.Round(durationSeconds.Value)}");
            }

            try
            {
                var exactUrl = $"{BaseUrl}/get?{string.Join("&", exactParams)}";
                using var exactResp = await _httpClient.GetAsync(exactUrl, cancellationToken);
                if (exactResp.IsSuccessStatusCode)
                {
                    var item = await exactResp.Content.ReadFromJsonAsync<LrcLibItem>(cancellationToken: cancellationToken);
                    var mapped = item is not null ? MapToResult(item) : null;
                    if (mapped is not null)
                    {
                        return mapped;
                    }
                }
            }
            catch
            {
                // Fall back to fuzzy search below.
            }
        }

        var candidates = await SearchAsync(new SearchQuery
        {
            Mode = SearchMode.Metadata,
            Title = title,
            Artist = artist,
            Album = album ?? string.Empty
        }, cancellationToken);

        return candidates.FirstOrDefault();
    }

    private LyricsResult? MapToResult(LrcLibItem item)
    {
        var rawLyrics = !string.IsNullOrWhiteSpace(item.PlainLyrics)
            ? item.PlainLyrics
            : item.SyncedLyrics;

        var plain = LyricsTextHelper.ToPlainLyrics(rawLyrics);
        if (string.IsNullOrWhiteSpace(plain))
        {
            return null;
        }

        return new LyricsResult
        {
            Id = $"lrclib:{item.Id}",
            Title = item.TrackName ?? string.Empty,
            Artist = item.ArtistName ?? string.Empty,
            Album = item.AlbumName ?? string.Empty,
            PlainLyrics = plain,
            Source = Name,
            DurationSeconds = item.Duration
        };
    }

    private sealed class LrcLibItem
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("trackName")]
        public string? TrackName { get; set; }

        [JsonPropertyName("artistName")]
        public string? ArtistName { get; set; }

        [JsonPropertyName("albumName")]
        public string? AlbumName { get; set; }

        [JsonPropertyName("duration")]
        public double? Duration { get; set; }

        [JsonPropertyName("plainLyrics")]
        public string? PlainLyrics { get; set; }

        [JsonPropertyName("syncedLyrics")]
        public string? SyncedLyrics { get; set; }
    }
}
