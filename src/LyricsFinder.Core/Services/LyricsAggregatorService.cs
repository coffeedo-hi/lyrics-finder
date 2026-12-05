using LyricsFinder.Core.Models;
using LyricsFinder.Core.Services.Providers;

namespace LyricsFinder.Core.Services;

public sealed class LyricsAggregatorService
{
    private readonly IReadOnlyList<ILyricsProvider> _providers;
    private readonly ChineseConverterService _chineseConverter;

    public LyricsAggregatorService(
        IEnumerable<ILyricsProvider> providers,
        ChineseConverterService chineseConverter)
    {
        _providers = providers.ToList();
        _chineseConverter = chineseConverter;
    }

    public static LyricsAggregatorService CreateDefault(HttpClient httpClient, ChineseConverterService chineseConverter)
    {
        var providers = new ILyricsProvider[]
        {
            new LrcLibProvider(httpClient),
            new NetEaseProvider(httpClient, chineseConverter),
            new LyricsOvhProvider(httpClient)
        };
        return new LyricsAggregatorService(providers, chineseConverter);
    }

    public async Task<IReadOnlyList<LyricsResult>> SearchAsync(
        SearchQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.IsEmpty)
        {
            return Array.Empty<LyricsResult>();
        }

        var providerTasks = _providers.Select(async provider =>
        {
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(12));
                return await provider.SearchAsync(query, timeoutCts.Token);
            }
            catch
            {
                return Array.Empty<LyricsResult>();
            }
        });

        var allBatches = await Task.WhenAll(providerTasks);
        var merged = new List<LyricsResult>();
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var batch in allBatches)
        {
            foreach (var item in batch)
            {
                if (string.IsNullOrWhiteSpace(item.PlainLyrics))
                {
                    continue;
                }

                // Normalize title/artist in Traditional Chinese for deduplication so Simplified & Traditional duplicates collapse cleanly.
                var normTitle = _chineseConverter.ToTraditional(item.Title).Trim();
                var normArtist = _chineseConverter.ToTraditional(item.Artist).Trim();
                var key = $"{normTitle}|{normArtist}|{item.Source}";
                if (seenKeys.Add(key))
                {
                    merged.Add(item);
                }
            }
        }

        // If searching by lyrics snippet, prioritize results whose lyrics actually contain the snippet.
        if (query.Mode == SearchMode.LyricsSnippet && !string.IsNullOrWhiteSpace(query.LyricsSnippet))
        {
            var tradSnippet = _chineseConverter.ToTraditional(query.LyricsSnippet.Trim());
            merged = merged
                .OrderByDescending(r =>
                    _chineseConverter.ToTraditional(r.PlainLyrics)
                        .Contains(tradSnippet, StringComparison.OrdinalIgnoreCase))
                .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        return merged;
    }

    public async Task<LyricsResult?> FindBestMatchAsync(
        LocalAudioTrack track,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(track.Title) && string.IsNullOrWhiteSpace(track.Artist))
        {
            return null;
        }

        foreach (var provider in _providers)
        {
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(12));

                var match = await provider.GetBestMatchAsync(
                    track.Title,
                    track.Artist,
                    track.Album,
                    track.DurationSeconds,
                    timeoutCts.Token);

                if (match is not null && !string.IsNullOrWhiteSpace(match.PlainLyrics))
                {
                    return match;
                }
            }
            catch
            {
                // Try next provider.
            }
        }

        return null;
    }
}
