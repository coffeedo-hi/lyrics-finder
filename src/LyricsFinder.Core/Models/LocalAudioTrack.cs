using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LyricsFinder.Core.Models;

public enum TrackMatchStatus
{
    Pending = 0,
    Searching = 1,
    Matched = 2,
    NotFound = 3,
    Exported = 4,
    Error = 5
}

public sealed class LocalAudioTrack : INotifyPropertyChanged
{
    private TrackMatchStatus _status = TrackMatchStatus.Pending;
    private LyricsResult? _matchedLyrics;
    private string _statusMessage = "待配對";

    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public double? DurationSeconds { get; set; }

    public TrackMatchStatus Status
    {
        get => _status;
        set
        {
            if (_status != value)
            {
                _status = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusDisplay));
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            if (_statusMessage != value)
            {
                _statusMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusDisplay));
            }
        }
    }

    public LyricsResult? MatchedLyrics
    {
        get => _matchedLyrics;
        set
        {
            if (!ReferenceEquals(_matchedLyrics, value))
            {
                _matchedLyrics = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasLyrics));
                OnPropertyChanged(nameof(SourceDisplay));
            }
        }
    }

    public bool HasLyrics => MatchedLyrics is not null && !string.IsNullOrWhiteSpace(MatchedLyrics.PlainLyrics);

    public string SourceDisplay => MatchedLyrics?.Source ?? string.Empty;

    public string StatusDisplay => string.IsNullOrWhiteSpace(StatusMessage)
        ? Status switch
        {
            TrackMatchStatus.Pending => "待配對",
            TrackMatchStatus.Searching => "搜尋中...",
            TrackMatchStatus.Matched => "已找到",
            TrackMatchStatus.NotFound => "未找到",
            TrackMatchStatus.Exported => "已匯出 .txt",
            TrackMatchStatus.Error => "錯誤",
            _ => string.Empty
        }
        : StatusMessage;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
