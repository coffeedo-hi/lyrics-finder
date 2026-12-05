using System.Text.RegularExpressions;

namespace LyricsFinder.Core.Services;

public static partial class LyricsTextHelper
{
    [GeneratedRegex(@"^\s*\[(?:ti|ar|al|by|offset|re|ve|length):.*?\]\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex MetadataTagRegex();

    [GeneratedRegex(@"\[\d{1,3}:\d{2}(?:[.:]\d{1,3})?\]", RegexOptions.Compiled)]
    private static partial Regex TimestampTagRegex();

    [GeneratedRegex(@"<\d{1,3}:\d{2}(?:[.:]\d{1,3})?>", RegexOptions.Compiled)]
    private static partial Regex InlineTimestampRegex();

    /// <summary>
    /// Converts synced LRC or raw lyrics text into clean plain text without timestamps.
    /// </summary>
    public static string ToPlainLyrics(string? rawLyrics)
    {
        if (string.IsNullOrWhiteSpace(rawLyrics))
        {
            return string.Empty;
        }

        var normalized = rawLyrics.Replace("\r\n", "\n").Replace('\r', '\n');
        var rawLines = normalized.Split('\n');
        var outputLines = new List<string>(rawLines.Length);

        var consecutiveBlank = 0;
        foreach (var rawLine in rawLines)
        {
            if (MetadataTagRegex().IsMatch(rawLine))
            {
                continue;
            }

            var cleaned = TimestampTagRegex().Replace(rawLine, string.Empty);
            cleaned = InlineTimestampRegex().Replace(cleaned, string.Empty);
            cleaned = cleaned.Trim();

            if (string.IsNullOrEmpty(cleaned))
            {
                if (outputLines.Count == 0 || consecutiveBlank >= 1)
                {
                    continue;
                }

                consecutiveBlank++;
                outputLines.Add(string.Empty);
            }
            else
            {
                consecutiveBlank = 0;
                outputLines.Add(cleaned);
            }
        }

        while (outputLines.Count > 0 && string.IsNullOrEmpty(outputLines[^1]))
        {
            outputLines.RemoveAt(outputLines.Count - 1);
        }

        return string.Join(Environment.NewLine, outputLines);
    }

    /// <summary>
    /// Replaces characters that are invalid in Windows filenames with underscores.
    /// </summary>
    public static string SanitizeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return "lyrics";
        }

        var invalidChars = Path.GetInvalidFileNameChars()
            .Union(['<', '>', ':', '"', '/', '\\', '|', '?', '*'])
            .ToHashSet();

        var chars = fileName.Trim().Select(c => invalidChars.Contains(c) ? '_' : c).ToArray();
        var result = new string(chars).Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(result) ? "lyrics" : result;
    }

    public static string BuildDefaultExportFileName(string? title, string? artist)
    {
        var baseName = string.IsNullOrWhiteSpace(artist)
            ? title ?? "lyrics"
            : string.IsNullOrWhiteSpace(title)
                ? artist
                : $"{artist} - {title}";

        return $"{SanitizeFileName(baseName)}.txt";
    }
}
