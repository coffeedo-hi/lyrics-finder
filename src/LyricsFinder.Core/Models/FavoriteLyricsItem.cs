namespace LyricsFinder.Core.Models;

public sealed class FavoriteLyricsItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Lyrics { get; set; } = string.Empty;
    public DateTimeOffset SavedAt { get; set; } = DateTimeOffset.Now;

    public string SavedAtDisplay => SavedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}
