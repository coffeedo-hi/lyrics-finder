using System.Text.Json;
using LyricsFinder.Core.Models;

namespace LyricsFinder.Core.Services.Providers;

public sealed class LyricsOvhProvider : ILyricsProvider
{
    private readonly HttpClient _httpClient;

    public string Name => "Lyrics.ovh";

    public LyricsOvhProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<LyricsResult>> SearchAsync(
        SearchQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.Mode != SearchMode.Metadata ||
            string.IsNullOrWhiteSpace(query.Title) ||
            string.IsNullOrWhiteSpace(query.Artist))
        {
            return Array.Empty<LyricsResult>();
        }

        var match = await GetBestMatchAsync(query.Title, query.Artist, query.Album, null, cancellationToken);
        return match is null ? Array.Empty<LyricsResult>() : new[] { match };
    }

    public async Task<LyricsResult?> GetBestMatchAsync(
        string title,
        string artist,
        string? album = null,
        double? durationSeconds = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist))
        {
            return null;
        }

        var url = $"https://api.lyrics.ovh/v1/{Uri.EscapeDataString(artist.Trim())}/{Uri.EscapeDataString(title.Trim())}";
        using var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!doc.RootElement.TryGetProperty("lyrics", out var lyricsProp))
        {
            return null;
        }

        var plain = LyricsTextHelper.ToPlainLyrics(lyricsProp.GetString());
        if (string.IsNullOrWhiteSpace(plain))
        {
            return null;
        }

        return new LyricsResult
        {
            Id = $"lyricsovh:{artist.Trim().ToLowerInvariant()}:{title.Trim().ToLowerInvariant()}",
            Title = title.Trim(),
            Artist = artist.Trim(),
            Album = album?.Trim() ?? string.Empty,
            PlainLyrics = plain,
            Source = Name
        };
    }
}
