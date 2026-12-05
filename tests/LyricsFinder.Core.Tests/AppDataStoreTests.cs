using LyricsFinder.Core.Models;
using LyricsFinder.Core.Services;
using Xunit;

namespace LyricsFinder.Core.Tests;

public sealed class AppDataStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dataFile;

    public AppDataStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"LyricsFinderTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _dataFile = Path.Combine(_tempDir, "data.json");
    }

    [Fact]
    public void Favorites_AddReloadAndRemove_PersistsOffline()
    {
        var store = new AppDataStore(_dataFile);
        var added = store.AddOrUpdateFavorite(new LyricsResult
        {
            Title = "晴天",
            Artist = "周杰倫",
            Album = "葉惠美",
            Source = "LRCLIB",
            PlainLyrics = "故事的小黃花"
        });

        Assert.True(store.IsFavorite("晴天", "周杰倫"));

        // Reload from disk to verify persistence
        var reloaded = new AppDataStore(_dataFile);
        var favs = reloaded.GetFavorites();
        Assert.Single(favs);
        Assert.Equal("故事的小黃花", favs[0].Lyrics);

        Assert.True(reloaded.RemoveFavorite(added.Id));
        Assert.Empty(reloaded.GetFavorites());
    }

    [Fact]
    public void History_DeduplicatesAndClears()
    {
        var store = new AppDataStore(_dataFile);
        var query = new SearchQuery { Mode = SearchMode.Metadata, Title = "稻香", Artist = "周杰倫" };

        store.RecordSearch(query);
        store.RecordSearch(query);

        Assert.Single(store.GetHistory());

        store.RecordSearch(new SearchQuery { Mode = SearchMode.LyricsSnippet, LyricsSnippet = "回家吧 回到最初的美好" });
        Assert.Equal(2, store.GetHistory().Count);

        store.ClearHistory();
        Assert.Empty(store.GetHistory());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
