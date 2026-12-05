using LyricsFinder.Core.Models;
using LyricsFinder.Core.Services;
using LyricsFinder.Core.Services.Providers;
using Xunit;

namespace LyricsFinder.Core.Tests;

public sealed class LyricsAggregatorTests
{
    [Fact]
    public async Task SearchAsync_ContinuesWhenOneProviderThrows()
    {
        var aggregator = new LyricsAggregatorService(
            new ILyricsProvider[]
            {
                new FailingProvider(),
                new FakeProvider("FakeSource", new LyricsResult
                {
                    Id = "1",
                    Title = "稻香",
                    Artist = "周杰倫",
                    PlainLyrics = "回家吧 回到最初的美好",
                    Source = "FakeSource"
                })
            },
            new ChineseConverterService());

        var results = await aggregator.SearchAsync(new SearchQuery
        {
            Mode = SearchMode.Metadata,
            Title = "稻香"
        });

        Assert.Single(results);
        Assert.Equal("稻香", results[0].Title);
    }

    [Fact]
    public async Task FindBestMatchAsync_FallsBackToSecondProvider()
    {
        var aggregator = new LyricsAggregatorService(
            new ILyricsProvider[]
            {
                new FailingProvider(),
                new FakeProvider("Backup", new LyricsResult
                {
                    Id = "2",
                    Title = "晴天",
                    Artist = "周杰倫",
                    PlainLyrics = "從前從前有個人愛你很久",
                    Source = "Backup"
                })
            },
            new ChineseConverterService());

        var match = await aggregator.FindBestMatchAsync(new LocalAudioTrack
        {
            Title = "晴天",
            Artist = "周杰倫"
        });

        Assert.NotNull(match);
        Assert.Equal("Backup", match!.Source);
    }

    private sealed class FailingProvider : ILyricsProvider
    {
        public string Name => "Failing";

        public Task<IReadOnlyList<LyricsResult>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("Simulated network error");

        public Task<LyricsResult?> GetBestMatchAsync(string title, string artist, string? album = null, double? durationSeconds = null, CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("Simulated network error");
    }

    private sealed class FakeProvider : ILyricsProvider
    {
        private readonly LyricsResult _result;
        public string Name { get; }

        public FakeProvider(string name, LyricsResult result)
        {
            Name = name;
            _result = result;
        }

        public Task<IReadOnlyList<LyricsResult>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LyricsResult>>(new[] { _result });

        public Task<LyricsResult?> GetBestMatchAsync(string title, string artist, string? album = null, double? durationSeconds = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<LyricsResult?>(_result);
    }
}
