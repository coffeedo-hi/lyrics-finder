using LyricsFinder.Core.Services;
using Xunit;

namespace LyricsFinder.Core.Tests;

public sealed class LocalAudioScannerTests
{
    [Theory]
    [InlineData("周杰倫 - 晴天.mp3", "周杰倫", "晴天")]
    [InlineData("01. Mayday - 倔強.flac", "Mayday", "倔強")]
    [InlineData("03 - Hikaru Utada - First Love.m4a", "Hikaru Utada", "First Love")]
    [InlineData("稻香.wav", "", "稻香")]
    public void ParseFileName_ExtractsArtistAndTitle(string fileName, string expectedArtist, string expectedTitle)
    {
        var (artist, title) = LocalAudioScannerService.ParseFileName(fileName);

        Assert.Equal(expectedArtist, artist);
        Assert.Equal(expectedTitle, title);
    }
}
