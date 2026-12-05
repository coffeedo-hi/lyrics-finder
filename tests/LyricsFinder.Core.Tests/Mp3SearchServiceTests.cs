using System.Net;
using System.Text;
using LyricsFinder.Core.Models;
using LyricsFinder.Core.Services;
using Xunit;

namespace LyricsFinder.Core.Tests;

public sealed class Mp3SearchServiceTests : IDisposable
{
    private readonly string _tempDir;

    public Mp3SearchServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"LyricsFinderMp3Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ScanMp3FolderAsync_FindsOnlyMp3FilesAndParsesNames()
    {
        var subDir = Path.Combine(_tempDir, "Sub");
        Directory.CreateDirectory(subDir);

        File.WriteAllText(Path.Combine(_tempDir, "周杰倫 - 晴天.mp3"), "dummy");
        File.WriteAllText(Path.Combine(subDir, "02. Mayday - 溫柔.mp3"), "dummy");
        File.WriteAllText(Path.Combine(_tempDir, "notes.txt"), "not mp3");

        var service = new LocalMp3SearchService();
        var tracks = await service.ScanMp3FolderAsync(_tempDir, includeSubdirectories: true);

        Assert.Equal(2, tracks.Count);
        Assert.All(tracks, t => Assert.Equal(Mp3SourceKind.Local, t.SourceKind));
        Assert.Contains(tracks, t => t.Artist == "周杰倫" && t.Title == "晴天");
        Assert.Contains(tracks, t => t.Artist == "Mayday" && t.Title == "溫柔");
    }

    [Fact]
    public void Filter_MatchesMultiTokenKeywordsAcrossFields()
    {
        var items = new[]
        {
            new Mp3TrackItem { Title = "晴天", Artist = "周杰倫", Album = "葉惠美", FileName = "sunny.mp3" },
            new Mp3TrackItem { Title = "稻香", Artist = "周杰倫", Album = "魔杰座", FileName = "rice.mp3" },
            new Mp3TrackItem { Title = "倔強", Artist = "五月天", Album = "神的孩子都在跳舞", FileName = "stubborn.mp3" }
        };

        var filtered = LocalMp3SearchService.Filter(items, "周杰倫 晴天");
        Assert.Single(filtered);
        Assert.Equal("晴天", filtered[0].Title);
    }

    [Fact]
    public async Task OnlineMp3SearchService_ParsesItunesAndArchiveResponses()
    {
        var handler = new StubHttpMessageHandler(req =>
        {
            var uri = req.RequestUri!.ToString();
            if (uri.Contains("itunes.apple.com"))
            {
                const string json = """
                {
                  "results": [
                    {
                      "trackName": "晴天",
                      "artistName": "周杰倫",
                      "collectionName": "葉惠美",
                      "trackTimeMillis": 269000,
                      "previewUrl": "https://example.com/preview.m4a",
                      "trackViewUrl": "https://music.apple.com/track/1"
                    }
                  ]
                }
                """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
            }

            if (uri.Contains("archive.org/advancedsearch.php"))
            {
                const string json = """
                {
                  "response": {
                    "docs": [
                      { "identifier": "test-audio-001", "title": "Acoustic Demo", "creator": "Indie Artist" }
                    ]
                  }
                }
                """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
            }

            if (uri.Contains("archive.org/metadata/test-audio-001/files"))
            {
                const string json = """
                {
                  "result": [
                    { "name": "demo_track.mp3", "size": "3145728", "length": "185.4", "title": "Acoustic Demo" }
                  ]
                }
                """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        var service = new OnlineMp3SearchService(httpClient);
        var results = await service.SearchAsync("test");

        Assert.Equal(2, results.Count);

        var itunes = Assert.Single(results, r => r.SourceKind == Mp3SourceKind.ItunesPreview);
        Assert.Equal("晴天", itunes.Title);
        Assert.False(itunes.CanDownload);
        Assert.True(itunes.CanPlay);

        var archive = Assert.Single(results, r => r.SourceKind == Mp3SourceKind.InternetArchive);
        Assert.Equal("Acoustic Demo", archive.Title);
        Assert.True(archive.CanDownload);
        Assert.Equal("3.0 MB", archive.FileSizeDisplay);
        Assert.Equal("03:05", archive.DurationDisplay);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }
}
