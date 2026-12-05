using System.Text.Json;
using LyricsFinder.Core.Models;

namespace LyricsFinder.Core.Services.Providers;

/// <summary>
/// Queries NetEase Cloud Music public endpoints, supporting both metadata search (type=1)
/// and reverse lyrics snippet lookup (type=1006).
/// </summary>
public sealed class NetEaseProvider : ILyricsProvider
{
    private readonly HttpClient _httpClient;
    private readonly ChineseConverterService _chineseConverter;

    public string Name => "網易雲音樂";

    public NetEaseProvider(HttpClient httpClient, ChineseConverterService chineseConverter)
    {
        _httpClient = httpClient;
        _chineseConverter = chineseConverter;
    }

    public async Task<IReadOnlyList<LyricsResult>> SearchAsync(
        SearchQuery query,
        CancellationToken cancellationToken = default)
    {
        var searchType = query.Mode == SearchMode.LyricsSnippet ? 1006 : 1;
        var keyword = query.Mode == SearchMode.LyricsSnippet
            ? query.LyricsSnippet.Trim()
            : string.Join(" ", new[] { query.Title, query.Artist, query.Album }
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim()));

        if (string.IsNullOrWhiteSpace(keyword))
        {
            return Array.Empty<LyricsResult>();
        }

        // NetEase indexes primarily in Simplified Chinese for Chinese tracks.
        var simplifiedKeyword = _chineseConverter.ToSimplified(keyword);
        var songs = await SearchSongsAsync(simplifiedKeyword, searchType, limit: 8, cancellationToken);
        if (songs.Count == 0 && !string.Equals(simplifiedKeyword, keyword, StringComparison.Ordinal))
        {
            songs = await SearchSongsAsync(keyword, searchType, limit: 8, cancellationToken);
        }

        if (songs.Count == 0)
        {
            return Array.Empty<LyricsResult>();
        }

        var tasks = songs.Take(6).Select(async song =>
        {
            var lyrics = await FetchLyricsByIdAsync(song.Id, cancellationToken);
            if (string.IsNullOrWhiteSpace(lyrics))
            {
                return null;
            }

            return new LyricsResult
            {
                Id = $"netease:{song.Id}",
                Title = song.Title,
                Artist = song.Artist,
                Album = song.Album,
                PlainLyrics = lyrics,
                Source = Name,
                DurationSeconds = song.DurationSeconds,
                MatchedSnippet = song.Snippet
            };
        });

        var resolved = await Task.WhenAll(tasks);
        return resolved.Where(r => r is not null).Cast<LyricsResult>().ToList();
    }

    public async Task<LyricsResult?> GetBestMatchAsync(
        string title,
        string artist,
        string? album = null,
        double? durationSeconds = null,
        CancellationToken cancellationToken = default)
    {
        var results = await SearchAsync(new SearchQuery
        {
            Mode = SearchMode.Metadata,
            Title = title,
            Artist = artist,
            Album = album ?? string.Empty
        }, cancellationToken);

        return results.FirstOrDefault();
    }

    private async Task<List<NetEaseSongInfo>> SearchSongsAsync(
        string keyword,
        int type,
        int limit,
        CancellationToken cancellationToken)
    {
        var url = "https://music.163.com/api/cloudsearch/pc";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["s"] = keyword,
                ["type"] = type.ToString(),
                ["offset"] = "0",
                ["limit"] = limit.ToString()
            })
        };
        request.Headers.Referrer = new Uri("https://music.163.com/");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new List<NetEaseSongInfo>();
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!doc.RootElement.TryGetProperty("result", out var resultElement) ||
            !resultElement.TryGetProperty("songs", out var songsElement) ||
            songsElement.ValueKind != JsonValueKind.Array)
        {
            return new List<NetEaseSongInfo>();
        }

        var list = new List<NetEaseSongInfo>();
        foreach (var song in songsElement.EnumerateArray())
        {
            if (!song.TryGetProperty("id", out var idProp) || !idProp.TryGetInt64(out var id))
            {
                continue;
            }

            var name = song.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? string.Empty : string.Empty;

            var artistNames = new List<string>();
            if (song.TryGetProperty("ar", out var arProp) && arProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var ar in arProp.EnumerateArray())
                {
                    if (ar.TryGetProperty("name", out var arName) && !string.IsNullOrWhiteSpace(arName.GetString()))
                    {
                        artistNames.Add(arName.GetString()!);
                    }
                }
            }
            else if (song.TryGetProperty("artists", out var artistsProp) && artistsProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var ar in artistsProp.EnumerateArray())
                {
                    if (ar.TryGetProperty("name", out var arName) && !string.IsNullOrWhiteSpace(arName.GetString()))
                    {
                        artistNames.Add(arName.GetString()!);
                    }
                }
            }

            var album = string.Empty;
            if (song.TryGetProperty("al", out var alProp) && alProp.TryGetProperty("name", out var alName))
            {
                album = alName.GetString() ?? string.Empty;
            }
            else if (song.TryGetProperty("album", out var albumProp) && albumProp.TryGetProperty("name", out var albumName))
            {
                album = albumName.GetString() ?? string.Empty;
            }

            double? duration = null;
            if (song.TryGetProperty("dt", out var dtProp) && dtProp.TryGetDouble(out var dtMs) && dtMs > 0)
            {
                duration = Math.Round(dtMs / 1000.0, 1);
            }

            string? snippet = null;
            if (song.TryGetProperty("lyrics", out var lyricsArray) && lyricsArray.ValueKind == JsonValueKind.Array)
            {
                var lines = lyricsArray.EnumerateArray()
                    .Select(e => e.GetString())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Take(2)
                    .ToList();
                if (lines.Count > 0)
                {
                    snippet = string.Join(" / ", lines);
                }
            }

            list.Add(new NetEaseSongInfo(
                id,
                name,
                string.Join(", ", artistNames),
                album,
                duration,
                snippet));
        }

        return list;
    }

    private async Task<string> FetchLyricsByIdAsync(long songId, CancellationToken cancellationToken)
    {
        try
        {
            var url = $"https://music.163.com/api/song/lyric?id={songId}&lv=1&tv=-1";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Referrer = new Uri("https://music.163.com/");

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return string.Empty;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (doc.RootElement.TryGetProperty("lrc", out var lrcProp) &&
                lrcProp.TryGetProperty("lyric", out var lyricProp))
            {
                return LyricsTextHelper.ToPlainLyrics(lyricProp.GetString());
            }

            return string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private sealed record NetEaseSongInfo(
        long Id,
        string Title,
        string Artist,
        string Album,
        double? DurationSeconds,
        string? Snippet);
}
