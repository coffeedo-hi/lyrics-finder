using ToolGood.Words;

namespace LyricsFinder.Core.Services;

public sealed class ChineseConverterService
{
    /// <summary>
    /// Converts Simplified Chinese text to Traditional Chinese (Taiwan standard where applicable).
    /// Non-Chinese text is preserved untouched.
    /// </summary>
    public string ToTraditional(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return WordsHelper.ToTraditionalChinese(text);
    }

    /// <summary>
    /// Converts Traditional Chinese text to Simplified Chinese (useful for querying mainland music APIs).
    /// </summary>
    public string ToSimplified(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return WordsHelper.ToSimplifiedChinese(text);
    }
}
