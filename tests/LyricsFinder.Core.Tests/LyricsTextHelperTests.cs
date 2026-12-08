using LyricsFinder.Core.Services;
using Xunit;

namespace LyricsFinder.Core.Tests;

public sealed class LyricsTextHelperTests
{
    [Fact]
    public void ToPlainLyrics_StripsTimestampsAndMetadataTags()
    {
        var raw = """
            [ti:稻香]
            [ar:周杰倫]
            [al:魔杰座]
            [00:01.00]對這個世界如果你有太多的抱怨
            [00:04.50]跌倒了就不敢繼續往前走
            [00:08.00]
            [00:09.00]
            [00:10.25]為什麼人要這麼的脆弱 墮落
            """;

        var plain = LyricsTextHelper.ToPlainLyrics(raw);
        var lines = plain.Split(Environment.NewLine);

        Assert.Equal(4, lines.Length);
        Assert.Equal("對這個世界如果你有太多的抱怨", lines[0]);
        Assert.Equal("跌倒了就不敢繼續往前走", lines[1]);
        Assert.Equal(string.Empty, lines[2]);
        Assert.Equal("為什麼人要這麼的脆弱 墮落", lines[3]);
    }

    [Fact]
    public void SanitizeFileName_ReplacesInvalidWindowsCharacters()
    {
        var sanitized = LyricsTextHelper.SanitizeFileName("A/B:C*D?E\"F<G>H|I");
        Assert.Equal("A_B_C_D_E_F_G_H_I", sanitized);
    }

    [Fact]
    public void BuildDefaultExportFileName_FormatsArtistAndTitle()
    {
        var name = LyricsTextHelper.BuildDefaultExportFileName("晴天", "周杰倫");
        Assert.Equal("周杰倫 - 晴天.txt", name);
    }

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("nul", "_nul")]
    [InlineData("COM1.txt", "_COM1.txt")]
    [InlineData("LPT9", "_LPT9")]
    public void SanitizeFileName_PrefixesWindowsReservedDeviceNames(string input, string expected)
    {
        Assert.Equal(expected, LyricsTextHelper.SanitizeFileName(input));
    }

    [Fact]
    public void SanitizeFileName_TruncatesOverlyLongNames()
    {
        var longName = new string('A', 260);
        var sanitized = LyricsTextHelper.SanitizeFileName(longName);

        Assert.Equal(180, sanitized.Length);
    }
}
