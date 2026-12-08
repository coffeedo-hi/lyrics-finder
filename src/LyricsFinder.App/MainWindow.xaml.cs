using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LyricsFinder.Core.Models;
using LyricsFinder.Core.Services;
using Microsoft.Win32;

namespace LyricsFinder.App;

public partial class MainWindow : Window
{
    private readonly HttpClient _httpClient;
    private readonly ChineseConverterService _chineseConverter;
    private readonly LyricsAggregatorService _lyricsService;
    private readonly LocalAudioScannerService _scannerService;
    private readonly AppDataStore _dataStore;

    private readonly ObservableCollection<LyricsResult> _onlineResults = new();
    private readonly ObservableCollection<LocalAudioTrack> _localTracks = new();
    private readonly ObservableCollection<FavoriteLyricsItem> _favorites = new();
    private readonly ObservableCollection<SearchHistoryItem> _history = new();

    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _localMatchCts;
    private double _lyricsFontSize = 14.0;

    public MainWindow()
    {
        InitializeComponent();

        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 5 * 1024 * 1024
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("LyricsFinder/1.0 (+https://github.com/coffeedo-hi/lyrics-finder)");

        _chineseConverter = new ChineseConverterService();
        _lyricsService = LyricsAggregatorService.CreateDefault(_httpClient, _chineseConverter);
        _scannerService = new LocalAudioScannerService();
        _dataStore = new AppDataStore();

        SearchResultsListView.ItemsSource = _onlineResults;
        LocalTracksDataGrid.ItemsSource = _localTracks;
        FavoritesListView.ItemsSource = _favorites;
        HistoryListView.ItemsSource = _history;

        RefreshFavoritesAndHistory();
        Closed += (_, _) =>
        {
            _searchCts?.Cancel();
            _localMatchCts?.Cancel();
            _httpClient.Dispose();
        };
    }

    private bool AutoTraditional => AutoTraditionalCheckBox.IsChecked == true;

    private string FormatLyricsForDisplay(string? rawLyrics)
    {
        if (string.IsNullOrWhiteSpace(rawLyrics))
        {
            return string.Empty;
        }

        return AutoTraditional ? _chineseConverter.ToTraditional(rawLyrics) : rawLyrics;
    }

    private void SetStatus(string message, bool isBusy = false)
    {
        StatusTextBlock.Text = message;
        BusyProgressBar.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AutoTraditionalCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        UpdateOnlineLyricsView();
        UpdateLocalLyricsView();
        UpdateFavoriteLyricsView();
    }

    private void DecreaseFontButton_Click(object sender, RoutedEventArgs e)
    {
        _lyricsFontSize = Math.Max(10, _lyricsFontSize - 1);
        ApplyLyricsFontSize();
    }

    private void IncreaseFontButton_Click(object sender, RoutedEventArgs e)
    {
        _lyricsFontSize = Math.Min(28, _lyricsFontSize + 1);
        ApplyLyricsFontSize();
    }

    private void ApplyLyricsFontSize()
    {
        OnlineLyricsTextBox.FontSize = _lyricsFontSize;
        LocalLyricsTextBox.FontSize = _lyricsFontSize;
        FavoriteLyricsTextBox.FontSize = _lyricsFontSize;
    }

    #region Tab 1 - Online Search

    private void SearchModeRadio_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        var isSnippet = SnippetModeRadio.IsChecked == true;
        MetadataInputPanel.Visibility = isSnippet ? Visibility.Collapsed : Visibility.Visible;
        SnippetInputPanel.Visibility = isSnippet ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void SearchInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await ExecuteOnlineSearchAsync();
        }
    }

    private async void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        await ExecuteOnlineSearchAsync();
    }

    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        TitleTextBox.Clear();
        ArtistTextBox.Clear();
        AlbumTextBox.Clear();
        SnippetTextBox.Clear();
        _onlineResults.Clear();
        SearchResultsHeader.Text = "搜尋結果";
        UpdateOnlineLyricsView();
        SetStatus("已清除搜尋條件");
    }

    private async Task ExecuteOnlineSearchAsync()
    {
        var query = new SearchQuery
        {
            Mode = SnippetModeRadio.IsChecked == true ? SearchMode.LyricsSnippet : SearchMode.Metadata,
            Title = TitleTextBox.Text.Trim(),
            Artist = ArtistTextBox.Text.Trim(),
            Album = AlbumTextBox.Text.Trim(),
            LyricsSnippet = SnippetTextBox.Text.Trim()
        };

        if (query.IsEmpty)
        {
            MessageBox.Show(this, "請先輸入歌名、歌手、專輯或歌詞片段。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var ct = _searchCts.Token;

        SearchButton.IsEnabled = false;
        _onlineResults.Clear();
        UpdateOnlineLyricsView();
        SetStatus($"正在搜尋「{query.BuildDisplaySummary()}」...", isBusy: true);

        try
        {
            _dataStore.RecordSearch(query);
            RefreshHistoryList();

            var results = await _lyricsService.SearchAsync(query, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            foreach (var item in results)
            {
                _onlineResults.Add(item);
            }

            SearchResultsHeader.Text = $"搜尋結果（共 {_onlineResults.Count} 筆）";

            if (_onlineResults.Count > 0)
            {
                SearchResultsListView.SelectedIndex = 0;
                SetStatus($"搜尋完成，共找到 {_onlineResults.Count} 筆歌詞。");
            }
            else
            {
                SetStatus("找不到符合的歌詞，請嘗試調整關鍵字或切換搜尋模式。");
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消搜尋。");
        }
        catch (Exception ex)
        {
            SetStatus("搜尋發生錯誤。");
            MessageBox.Show(this, $"搜尋時發生錯誤：{ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SearchButton.IsEnabled = true;
            BusyProgressBar.Visibility = Visibility.Collapsed;
        }
    }

    private void SearchResultsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateOnlineLyricsView();
    }

    private void UpdateOnlineLyricsView()
    {
        if (SearchResultsListView.SelectedItem is LyricsResult selected)
        {
            var title = FormatLyricsForDisplay(selected.Title);
            var artist = FormatLyricsForDisplay(selected.Artist);
            OnlineSongTitleText.Text = string.IsNullOrWhiteSpace(artist) ? title : $"{title} - {artist}";
            OnlineLyricsTextBox.Text = FormatLyricsForDisplay(selected.PlainLyrics);

            OnlineCopyButton.IsEnabled = true;
            OnlineExportButton.IsEnabled = true;
            OnlineFavoriteButton.IsEnabled = true;
            OnlineFavoriteButton.Content = _dataStore.IsFavorite(selected.Title, selected.Artist) ? "移除收藏" : "加入收藏";
        }
        else
        {
            OnlineSongTitleText.Text = "請選擇左側歌曲檢視歌詞";
            OnlineLyricsTextBox.Clear();
            OnlineCopyButton.IsEnabled = false;
            OnlineExportButton.IsEnabled = false;
            OnlineFavoriteButton.IsEnabled = false;
            OnlineFavoriteButton.Content = "加入收藏";
        }
    }

    private void OnlineCopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(OnlineLyricsTextBox.Text))
        {
            return;
        }

        Clipboard.SetText(OnlineLyricsTextBox.Text);
        SetStatus("已複製歌詞到剪貼簿。");
    }

    private void OnlineExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (SearchResultsListView.SelectedItem is not LyricsResult selected)
        {
            return;
        }

        ExportLyricsWithDialog(selected.Title, selected.Artist, OnlineLyricsTextBox.Text);
    }

    private void OnlineFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if (SearchResultsListView.SelectedItem is not LyricsResult selected)
        {
            return;
        }

        if (_dataStore.IsFavorite(selected.Title, selected.Artist))
        {
            _dataStore.RemoveFavoriteBySong(selected.Title, selected.Artist);
            SetStatus($"已從收藏移除「{selected.Title}」。");
        }
        else
        {
            _dataStore.AddOrUpdateFavorite(selected, FormatLyricsForDisplay(selected.PlainLyrics));
            SetStatus($"已加入收藏「{selected.Title}」。");
        }

        RefreshFavoritesList();
        UpdateOnlineLyricsView();
    }

    #endregion

    #region Tab 2 - Local Audio Matching

    private void SelectFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "選擇包含音樂檔案的資料夾"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var scanned = _scannerService.ScanFolder(dialog.FolderName, includeSubdirectories: true);
        AddLocalTracks(scanned);
        SetStatus($"已從資料夾載入 {scanned.Count} 個音檔。");
    }

    private void AddAudioFilesButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "選擇音樂檔案",
            Multiselect = true,
            Filter = "音樂檔案 (*.mp3;*.flac;*.m4a;*.wav;*.ogg;*.wma;*.aac;*.opus)|*.mp3;*.flac;*.m4a;*.wav;*.ogg;*.wma;*.aac;*.opus|所有檔案 (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var scanned = _scannerService.ScanFiles(dialog.FileNames);
        AddLocalTracks(scanned);
        SetStatus($"已加入 {scanned.Count} 個音檔。");
    }

    private void AddLocalTracks(IReadOnlyList<LocalAudioTrack> tracks)
    {
        var existingPaths = _localTracks.Select(t => t.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var track in tracks)
        {
            if (existingPaths.Add(track.FilePath))
            {
                _localTracks.Add(track);
            }
        }

        LocalTracksHeader.Text = $"本機音檔清單（共 {_localTracks.Count} 首）";
        if (_localTracks.Count > 0 && LocalTracksDataGrid.SelectedItem is null)
        {
            LocalTracksDataGrid.SelectedIndex = 0;
        }
    }

    private void ClearLocalListButton_Click(object sender, RoutedEventArgs e)
    {
        _localMatchCts?.Cancel();
        _localTracks.Clear();
        LocalTracksHeader.Text = "本機音檔清單（支援 MP3 / FLAC / M4A / WAV / OGG）";
        UpdateLocalLyricsView();
        SetStatus("已清空本機音檔清單。");
    }

    private async void MatchSelectedTrackButton_Click(object sender, RoutedEventArgs e)
    {
        if (LocalTracksDataGrid.SelectedItem is not LocalAudioTrack track)
        {
            MessageBox.Show(this, "請先在左側清單選取一首音檔。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await MatchTracksAsync(new[] { track });
    }

    private async void MatchAllTracksButton_Click(object sender, RoutedEventArgs e)
    {
        if (_localTracks.Count == 0)
        {
            MessageBox.Show(this, "請先選擇音樂資料夾或新增音檔。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await MatchTracksAsync(_localTracks.ToList());
    }

    private void CancelMatchButton_Click(object sender, RoutedEventArgs e)
    {
        _localMatchCts?.Cancel();
        SetStatus("正在停止配對...");
    }

    private async Task MatchTracksAsync(IReadOnlyList<LocalAudioTrack> targets)
    {
        _localMatchCts?.Cancel();
        _localMatchCts = new CancellationTokenSource();
        var ct = _localMatchCts.Token;

        MatchAllTracksButton.IsEnabled = false;
        MatchSelectedTrackButton.IsEnabled = false;
        CancelMatchButton.IsEnabled = true;

        var matchedCount = 0;
        var completed = 0;

        try
        {
            foreach (var track in targets)
            {
                if (ct.IsCancellationRequested)
                {
                    break;
                }

                completed++;
                track.Status = TrackMatchStatus.Searching;
                track.StatusMessage = "搜尋中...";
                SetStatus($"正在配對 ({completed}/{targets.Count})：{track.Title}", isBusy: true);

                try
                {
                    var match = await _lyricsService.FindBestMatchAsync(track, ct);
                    if (match is not null)
                    {
                        track.MatchedLyrics = match;
                        track.Status = TrackMatchStatus.Matched;
                        track.StatusMessage = "已找到";
                        matchedCount++;
                    }
                    else
                    {
                        track.Status = TrackMatchStatus.NotFound;
                        track.StatusMessage = "未找到";
                    }
                }
                catch (OperationCanceledException)
                {
                    track.Status = TrackMatchStatus.Pending;
                    track.StatusMessage = "已取消";
                    break;
                }
                catch
                {
                    track.Status = TrackMatchStatus.Error;
                    track.StatusMessage = "查詢失敗";
                }

                if (ReferenceEquals(LocalTracksDataGrid.SelectedItem, track))
                {
                    UpdateLocalLyricsView();
                }
            }

            SetStatus(ct.IsCancellationRequested
                ? $"已停止配對，完成 {matchedCount}/{targets.Count} 首。"
                : $"配對完成：成功找到 {matchedCount}/{targets.Count} 首歌詞。");
        }
        finally
        {
            MatchAllTracksButton.IsEnabled = true;
            MatchSelectedTrackButton.IsEnabled = true;
            CancelMatchButton.IsEnabled = false;
            BusyProgressBar.Visibility = Visibility.Collapsed;
        }
    }

    private void BatchExportTxtButton_Click(object sender, RoutedEventArgs e)
    {
        var readyTracks = _localTracks.Where(t => t.HasLyrics).ToList();
        if (readyTracks.Count == 0)
        {
            MessageBox.Show(this, "目前沒有已配對到歌詞的音檔可匯出。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var existingCount = readyTracks.Count(t => File.Exists(Path.ChangeExtension(t.FilePath, ".txt")));
        var overwriteExisting = true;
        if (existingCount > 0)
        {
            var choice = MessageBox.Show(
                this,
                $"偵測到 {existingCount} 個同名 .txt 檔案已存在。\n\n按「是(Y)」覆寫所有既有檔案\n按「否(N)」僅匯出新檔案並略過已存在檔案\n按「取消」中止匯出",
                "確認覆寫既有檔案",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (choice == MessageBoxResult.Cancel)
            {
                return;
            }

            overwriteExisting = choice == MessageBoxResult.Yes;
        }

        var exported = 0;
        var skipped = 0;
        foreach (var track in readyTracks)
        {
            try
            {
                var txtPath = Path.ChangeExtension(track.FilePath, ".txt");
                if (!overwriteExisting && File.Exists(txtPath))
                {
                    skipped++;
                    continue;
                }

                var content = FormatLyricsForDisplay(track.MatchedLyrics!.PlainLyrics);
                File.WriteAllText(txtPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                track.Status = TrackMatchStatus.Exported;
                track.StatusMessage = "已匯出 .txt";
                exported++;
            }
            catch
            {
                track.Status = TrackMatchStatus.Error;
                track.StatusMessage = "匯出失敗";
            }
        }

        var summary = skipped > 0
            ? $"批次匯出完成：已儲存 {exported} 個同名 .txt，略過 {skipped} 個既有檔案。"
            : $"批次匯出完成：已儲存 {exported} 個同名 .txt 檔案。";
        SetStatus(summary);
        MessageBox.Show(this, summary, "匯出完成", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void LocalTracksDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateLocalLyricsView();
    }

    private void UpdateLocalLyricsView()
    {
        if (LocalTracksDataGrid.SelectedItem is LocalAudioTrack track)
        {
            LocalSongTitleText.Text = string.IsNullOrWhiteSpace(track.Artist)
                ? track.Title
                : $"{track.Title} - {track.Artist}";

            if (track.HasLyrics)
            {
                LocalLyricsTextBox.Text = FormatLyricsForDisplay(track.MatchedLyrics!.PlainLyrics);
                LocalCopyButton.IsEnabled = true;
                LocalSaveAlongsideButton.IsEnabled = true;
                LocalSaveAsButton.IsEnabled = true;
                LocalFavoriteButton.IsEnabled = true;
            }
            else
            {
                LocalLyricsTextBox.Text = track.Status == TrackMatchStatus.NotFound
                    ? "（尚未找到符合的歌詞，可嘗試使用「線上搜尋」手動微調關鍵字）"
                    : string.Empty;
                LocalCopyButton.IsEnabled = false;
                LocalSaveAlongsideButton.IsEnabled = false;
                LocalSaveAsButton.IsEnabled = false;
                LocalFavoriteButton.IsEnabled = false;
            }
        }
        else
        {
            LocalSongTitleText.Text = "請選擇左側音檔檢視配對歌詞";
            LocalLyricsTextBox.Clear();
            LocalCopyButton.IsEnabled = false;
            LocalSaveAlongsideButton.IsEnabled = false;
            LocalSaveAsButton.IsEnabled = false;
            LocalFavoriteButton.IsEnabled = false;
        }
    }

    private void LocalCopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(LocalLyricsTextBox.Text))
        {
            return;
        }

        Clipboard.SetText(LocalLyricsTextBox.Text);
        SetStatus("已複製歌詞到剪貼簿。");
    }

    private void LocalSaveAlongsideButton_Click(object sender, RoutedEventArgs e)
    {
        if (LocalTracksDataGrid.SelectedItem is not LocalAudioTrack track || !track.HasLyrics)
        {
            return;
        }

        try
        {
            var txtPath = Path.ChangeExtension(track.FilePath, ".txt");
            if (File.Exists(txtPath))
            {
                var confirm = MessageBox.Show(
                    this,
                    $"檔案已存在：\n{txtPath}\n\n確定要覆寫嗎？",
                    "確認覆寫",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (confirm != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            File.WriteAllText(txtPath, LocalLyricsTextBox.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            track.Status = TrackMatchStatus.Exported;
            track.StatusMessage = "已匯出 .txt";
            SetStatus($"已儲存：{txtPath}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"儲存失敗：{ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LocalSaveAsButton_Click(object sender, RoutedEventArgs e)
    {
        if (LocalTracksDataGrid.SelectedItem is not LocalAudioTrack track || !track.HasLyrics)
        {
            return;
        }

        ExportLyricsWithDialog(track.Title, track.Artist, LocalLyricsTextBox.Text);
    }

    private void LocalFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if (LocalTracksDataGrid.SelectedItem is not LocalAudioTrack track || !track.HasLyrics)
        {
            return;
        }

        _dataStore.AddOrUpdateFavorite(track.MatchedLyrics!, LocalLyricsTextBox.Text);
        RefreshFavoritesList();
        SetStatus($"已加入收藏「{track.Title}」。");
    }

    #endregion

    #region Tab 3 - Favorites & History

    private void RefreshFavoritesAndHistory()
    {
        RefreshFavoritesList();
        RefreshHistoryList();
    }

    private void RefreshFavoritesList()
    {
        var filter = FavoritesFilterTextBox?.Text?.Trim() ?? string.Empty;
        var all = _dataStore.GetFavorites();

        _favorites.Clear();
        foreach (var item in all)
        {
            if (string.IsNullOrEmpty(filter) ||
                item.Title.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Artist.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Lyrics.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                _favorites.Add(item);
            }
        }
    }

    private void RefreshHistoryList()
    {
        _history.Clear();
        foreach (var item in _dataStore.GetHistory())
        {
            _history.Add(item);
        }
    }

    private void FavoritesFilterTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        RefreshFavoritesList();
    }

    private void FavoritesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateFavoriteLyricsView();
    }

    private void UpdateFavoriteLyricsView()
    {
        if (FavoritesListView.SelectedItem is FavoriteLyricsItem fav)
        {
            FavoriteSongTitleText.Text = string.IsNullOrWhiteSpace(fav.Artist)
                ? fav.Title
                : $"{fav.Title} - {fav.Artist}";
            FavoriteLyricsTextBox.Text = FormatLyricsForDisplay(fav.Lyrics);
            RemoveFavoriteButton.IsEnabled = true;
            FavoriteCopyButton.IsEnabled = true;
            FavoriteExportButton.IsEnabled = true;
        }
        else
        {
            FavoriteSongTitleText.Text = "請選擇左側收藏歌曲離線閱讀";
            FavoriteLyricsTextBox.Clear();
            RemoveFavoriteButton.IsEnabled = false;
            FavoriteCopyButton.IsEnabled = false;
            FavoriteExportButton.IsEnabled = false;
        }
    }

    private void RemoveFavoriteButton_Click(object sender, RoutedEventArgs e)
    {
        if (FavoritesListView.SelectedItem is not FavoriteLyricsItem fav)
        {
            return;
        }

        _dataStore.RemoveFavorite(fav.Id);
        RefreshFavoritesList();
        UpdateFavoriteLyricsView();
        UpdateOnlineLyricsView();
        SetStatus($"已刪除收藏「{fav.Title}」。");
    }

    private void FavoriteCopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(FavoriteLyricsTextBox.Text))
        {
            return;
        }

        Clipboard.SetText(FavoriteLyricsTextBox.Text);
        SetStatus("已複製收藏歌詞到剪貼簿。");
    }

    private void FavoriteExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (FavoritesListView.SelectedItem is not FavoriteLyricsItem fav)
        {
            return;
        }

        ExportLyricsWithDialog(fav.Title, fav.Artist, FavoriteLyricsTextBox.Text);
    }

    private void HistoryListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RerunHistoryButton.IsEnabled = HistoryListView.SelectedItem is SearchHistoryItem;
    }

    private async void HistoryListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        await RerunSelectedHistoryAsync();
    }

    private async void RerunHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        await RerunSelectedHistoryAsync();
    }

    private async Task RerunSelectedHistoryAsync()
    {
        if (HistoryListView.SelectedItem is not SearchHistoryItem item)
        {
            return;
        }

        MainTabControl.SelectedIndex = 0;

        if (item.Mode == SearchMode.LyricsSnippet)
        {
            SnippetModeRadio.IsChecked = true;
            SnippetTextBox.Text = item.LyricsSnippet;
        }
        else
        {
            MetadataModeRadio.IsChecked = true;
            TitleTextBox.Text = item.Title;
            ArtistTextBox.Text = item.Artist;
            AlbumTextBox.Text = item.Album;
        }

        await ExecuteOnlineSearchAsync();
    }

    private void ClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_history.Count == 0)
        {
            return;
        }

        var confirm = MessageBox.Show(this, "確定要清除所有搜尋歷史紀錄嗎？", "確認", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        _dataStore.ClearHistory();
        RefreshHistoryList();
        SetStatus("已清除所有搜尋歷史紀錄。");
    }

    #endregion

    private void ExportLyricsWithDialog(string title, string artist, string lyricsText)
    {
        if (string.IsNullOrWhiteSpace(lyricsText))
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "另存純文字歌詞",
            Filter = "純文字檔 (*.txt)|*.txt|所有檔案 (*.*)|*.*",
            DefaultExt = ".txt",
            FileName = LyricsTextHelper.BuildDefaultExportFileName(title, artist)
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, lyricsText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            SetStatus($"已另存歌詞：{dialog.FileName}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"另存檔案失敗：{ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
