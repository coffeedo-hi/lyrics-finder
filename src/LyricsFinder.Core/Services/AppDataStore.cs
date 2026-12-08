using System.Text.Json;
using LyricsFinder.Core.Models;

namespace LyricsFinder.Core.Services;

public sealed class AppDataStore
{
    private const int MaxHistoryCount = 50;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _filePath;
    private readonly object _syncLock = new();
    private StoredData _data = new();

    public AppDataStore(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _filePath = customFilePath;
        }
        else
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var folder = Path.Combine(appData, "LyricsFinder");
            _filePath = Path.Combine(folder, "data.json");
        }

        Load();
    }

    public IReadOnlyList<FavoriteLyricsItem> GetFavorites()
    {
        lock (_syncLock)
        {
            return _data.Favorites
                .OrderByDescending(f => f.SavedAt)
                .ToList();
        }
    }

    public bool IsFavorite(string title, string artist)
    {
        lock (_syncLock)
        {
            return _data.Favorites.Any(f =>
                string.Equals(f.Title.Trim(), title.Trim(), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(f.Artist.Trim(), artist.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }

    public FavoriteLyricsItem AddOrUpdateFavorite(LyricsResult result, string? overrideLyrics = null)
    {
        lock (_syncLock)
        {
            var existing = _data.Favorites.FirstOrDefault(f =>
                string.Equals(f.Title.Trim(), result.Title.Trim(), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(f.Artist.Trim(), result.Artist.Trim(), StringComparison.OrdinalIgnoreCase));

            var lyricsText = overrideLyrics ?? result.PlainLyrics;

            if (existing is not null)
            {
                existing.Album = result.Album;
                existing.Source = result.Source;
                existing.Lyrics = lyricsText;
                existing.SavedAt = DateTimeOffset.Now;
                Save();
                return existing;
            }

            var item = new FavoriteLyricsItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Title = result.Title,
                Artist = result.Artist,
                Album = result.Album,
                Source = result.Source,
                Lyrics = lyricsText,
                SavedAt = DateTimeOffset.Now
            };

            _data.Favorites.Add(item);
            Save();
            return item;
        }
    }

    public bool RemoveFavorite(string id)
    {
        lock (_syncLock)
        {
            var removed = _data.Favorites.RemoveAll(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;
            if (removed)
            {
                Save();
            }

            return removed;
        }
    }

    public bool RemoveFavoriteBySong(string title, string artist)
    {
        lock (_syncLock)
        {
            var removed = _data.Favorites.RemoveAll(f =>
                string.Equals(f.Title.Trim(), title.Trim(), StringComparison.OrdinalIgnoreCase) &&
                string.Equals(f.Artist.Trim(), artist.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;

            if (removed)
            {
                Save();
            }

            return removed;
        }
    }

    public IReadOnlyList<SearchHistoryItem> GetHistory()
    {
        lock (_syncLock)
        {
            return _data.History
                .OrderByDescending(h => h.SearchedAt)
                .ToList();
        }
    }

    public SearchHistoryItem RecordSearch(SearchQuery query)
    {
        var summary = query.BuildDisplaySummary();
        lock (_syncLock)
        {
            _data.History.RemoveAll(h =>
                h.Mode == query.Mode &&
                string.Equals(h.DisplaySummary, summary, StringComparison.OrdinalIgnoreCase));

            var item = new SearchHistoryItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Mode = query.Mode,
                Title = query.Title.Trim(),
                Artist = query.Artist.Trim(),
                Album = query.Album.Trim(),
                LyricsSnippet = query.LyricsSnippet.Trim(),
                DisplaySummary = summary,
                SearchedAt = DateTimeOffset.Now
            };

            _data.History.Insert(0, item);
            if (_data.History.Count > MaxHistoryCount)
            {
                _data.History.RemoveRange(MaxHistoryCount, _data.History.Count - MaxHistoryCount);
            }

            Save();
            return item;
        }
    }

    public bool RemoveHistoryItem(string id)
    {
        lock (_syncLock)
        {
            var removed = _data.History.RemoveAll(h => string.Equals(h.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;
            if (removed)
            {
                Save();
            }

            return removed;
        }
    }

    public void ClearHistory()
    {
        lock (_syncLock)
        {
            _data.History.Clear();
            Save();
        }
    }

    private void Load()
    {
        lock (_syncLock)
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    _data = new StoredData();
                    return;
                }

                var json = File.ReadAllText(_filePath);
                _data = JsonSerializer.Deserialize<StoredData>(json, JsonOptions) ?? new StoredData();
            }
            catch
            {
                _data = new StoredData();
            }
        }
    }

    private void Save()
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(_data, JsonOptions);
        var tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _filePath, overwrite: true);
    }

    private sealed class StoredData
    {
        public List<FavoriteLyricsItem> Favorites { get; set; } = new();
        public List<SearchHistoryItem> History { get; set; } = new();
    }
}
