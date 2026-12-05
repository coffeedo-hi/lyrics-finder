using LyricsFinder.Core.Models;

namespace LyricsFinder.Core.Services.Providers;

public interface ILyricsProvider
{
    string Name { get; }

    Task<IReadOnlyList<LyricsResult>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default);

    Task<LyricsResult?> GetBestMatchAsync(
        string title,
        string artist,
        string? album = null,
        double? durationSeconds = null,
        CancellationToken cancellationToken = default);
}
