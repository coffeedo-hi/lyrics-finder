using LyricsFinder.Core.Services;
using Xunit;

namespace LyricsFinder.Core.Tests;

public sealed class ChineseConverterTests
{
    private readonly ChineseConverterService _converter = new();

    [Fact]
    public void ToTraditional_ConvertsSimplifiedLyricsToTraditional()
    {
        var simplified = "对这个世界如果你有太多的抱怨";
        var traditional = _converter.ToTraditional(simplified);

        Assert.Equal("對這個世界如果你有太多的抱怨", traditional);
    }

    [Fact]
    public void ToTraditional_PreservesEnglishAndPunctuation()
    {
        var input = "Hello World! 123";
        Assert.Equal(input, _converter.ToTraditional(input));
    }

    [Fact]
    public void ToSimplified_ConvertsTraditionalToSimplified()
    {
        var traditional = "周杰倫 稻香";
        var simplified = _converter.ToSimplified(traditional);

        Assert.Equal("周杰伦 稻香", simplified);
    }
}
