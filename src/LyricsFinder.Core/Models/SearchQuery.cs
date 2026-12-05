namespace LyricsFinder.Core.Models;

public enum SearchMode
{
    Metadata = 0,
    LyricsSnippet = 1
}

public sealed class SearchQuery
{
    public SearchMode Mode { get; set; } = SearchMode.Metadata;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string LyricsSnippet { get; set; } = string.Empty;

    public bool IsEmpty =>
        Mode == SearchMode.LyricsSnippet
            ? string.IsNullOrWhiteSpace(LyricsSnippet)
            : string.IsNullOrWhiteSpace(Title)
              && string.IsNullOrWhiteSpace(Artist)
              && string.IsNullOrWhiteSpace(Album);

    public string BuildDisplaySummary()
    {
        if (Mode == SearchMode.LyricsSnippet)
        {
            return $"[歌詞片段] {LyricsSnippet.Trim()}";
        }

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(Title)) parts.Add(Title.Trim());
        if (!string.IsNullOrWhiteSpace(Artist)) parts.Add(Artist.Trim());
        if (!string.IsNullOrWhiteSpace(Album)) parts.Add($"({Album.Trim()})");
        return string.Join(" - ", parts);
    }
}
