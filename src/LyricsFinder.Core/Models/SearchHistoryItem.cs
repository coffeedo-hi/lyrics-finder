namespace LyricsFinder.Core.Models;

public sealed class SearchHistoryItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public SearchMode Mode { get; set; } = SearchMode.Metadata;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string LyricsSnippet { get; set; } = string.Empty;
    public string DisplaySummary { get; set; } = string.Empty;
    public DateTimeOffset SearchedAt { get; set; } = DateTimeOffset.Now;

    public string SearchedAtDisplay => SearchedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    public SearchQuery ToSearchQuery() => new()
    {
        Mode = Mode,
        Title = Title,
        Artist = Artist,
        Album = Album,
        LyricsSnippet = LyricsSnippet
    };
}
