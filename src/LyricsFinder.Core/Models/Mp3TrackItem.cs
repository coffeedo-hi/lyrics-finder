namespace LyricsFinder.Core.Models;

public enum Mp3SourceKind
{
    Local = 0,
    ItunesPreview = 1,
    InternetArchive = 2
}

public sealed class Mp3TrackItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public Mp3SourceKind SourceKind { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public double? DurationSeconds { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long? FileSizeBytes { get; set; }
    public int? BitrateKbps { get; set; }
    public string StreamUrl { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string WebUrl { get; set; } = string.Empty;

    public bool IsLocal => SourceKind == Mp3SourceKind.Local;

    public bool CanPlay => IsLocal
        ? !string.IsNullOrWhiteSpace(FilePath)
        : !string.IsNullOrWhiteSpace(StreamUrl);

    public bool CanDownload => !IsLocal && !string.IsNullOrWhiteSpace(DownloadUrl);

    public string PlaybackTarget => IsLocal ? FilePath : StreamUrl;

    public string SourceDisplay => SourceKind switch
    {
        Mp3SourceKind.Local => "本機 MP3",
        Mp3SourceKind.ItunesPreview => "iTunes (30秒試聽)",
        Mp3SourceKind.InternetArchive => "Internet Archive (免費下載)",
        _ => string.Empty
    };

    public string DurationDisplay
    {
        get
        {
            if (DurationSeconds is null or <= 0)
            {
                return "--:--";
            }

            var ts = TimeSpan.FromSeconds(DurationSeconds.Value);
            return ts.TotalHours >= 1
                ? $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}"
                : $"{ts.Minutes:D2}:{ts.Seconds:D2}";
        }
    }

    public string FileSizeDisplay
    {
        get
        {
            if (FileSizeBytes is null or <= 0)
            {
                return string.Empty;
            }

            double mb = FileSizeBytes.Value / (1024.0 * 1024.0);
            return mb >= 1.0 ? $"{mb:0.0} MB" : $"{FileSizeBytes.Value / 1024.0:0} KB";
        }
    }

    public string DisplayName =>
        string.IsNullOrWhiteSpace(Artist) ? Title : $"{Title} - {Artist}";
}
