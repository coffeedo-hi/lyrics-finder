namespace LyricsFinder.Core.Models;

public sealed class LyricsResult
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string PlainLyrics { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public double? DurationSeconds { get; set; }
    public string? MatchedSnippet { get; set; }

    public string DisplayTitle =>
        string.IsNullOrWhiteSpace(Artist) ? Title : $"{Title} - {Artist}";
}
