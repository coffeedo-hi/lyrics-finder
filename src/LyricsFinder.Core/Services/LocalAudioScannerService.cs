using System.Text.RegularExpressions;
using LyricsFinder.Core.Models;

namespace LyricsFinder.Core.Services;

public sealed partial class LocalAudioScannerService
{
    public static readonly IReadOnlySet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".m4a", ".wav", ".ogg", ".wma", ".aac", ".opus"
    };

    [GeneratedRegex(@"^\s*\d{1,3}\s*[-._)]\s*", RegexOptions.Compiled)]
    private static partial Regex LeadingTrackNumberRegex();

    public IReadOnlyList<LocalAudioTrack> ScanFolder(string folderPath, bool includeSubdirectories = true)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return Array.Empty<LocalAudioTrack>();
        }

        var enumOptions = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubdirectories,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        var files = Directory.EnumerateFiles(folderPath, "*.*", enumOptions)
            .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return ScanFiles(files);
    }

    public IReadOnlyList<LocalAudioTrack> ScanFiles(IEnumerable<string> filePaths)
    {
        var results = new List<LocalAudioTrack>();
        foreach (var path in filePaths)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                continue;
            }

            if (!SupportedExtensions.Contains(Path.GetExtension(path)))
            {
                continue;
            }

            results.Add(ReadTrackMetadata(path));
        }

        return results;
    }

    public LocalAudioTrack ReadTrackMetadata(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        var (fallbackArtist, fallbackTitle) = ParseFileName(fileName);

        var track = new LocalAudioTrack
        {
            FilePath = filePath,
            FileName = fileName,
            Artist = fallbackArtist,
            Title = fallbackTitle,
            Album = string.Empty,
            Status = TrackMatchStatus.Pending,
            StatusMessage = "待配對"
        };

        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Title))
            {
                track.Title = tagFile.Tag.Title.Trim();
            }

            var artist = tagFile.Tag.FirstPerformer
                ?? tagFile.Tag.FirstAlbumArtist
                ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(artist))
            {
                track.Artist = artist.Trim();
            }

            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Album))
            {
                track.Album = tagFile.Tag.Album.Trim();
            }

            if (tagFile.Properties?.Duration.TotalSeconds > 0)
            {
                track.DurationSeconds = Math.Round(tagFile.Properties.Duration.TotalSeconds, 1);
            }
        }
        catch
        {
            // Keep filename-parsed fallback metadata if audio tags cannot be read.
        }

        return track;
    }

    /// <summary>
    /// Parses common audio filenames such as "01. Artist - Song Title.mp3" into (Artist, Title).
    /// </summary>
    public static (string Artist, string Title) ParseFileName(string fileName)
    {
        var baseName = Path.GetFileNameWithoutExtension(fileName).Trim();
        baseName = LeadingTrackNumberRegex().Replace(baseName, string.Empty).Trim();

        var separators = new[] { " - ", " – ", " — ", "-" };
        foreach (var sep in separators)
        {
            var idx = baseName.IndexOf(sep, StringComparison.Ordinal);
            if (idx > 0 && idx < baseName.Length - sep.Length)
            {
                var left = baseName[..idx].Trim();
                var right = baseName[(idx + sep.Length)..].Trim();
                if (!string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right))
                {
                    return (left, right);
                }
            }
        }

        return (string.Empty, baseName);
    }
}
