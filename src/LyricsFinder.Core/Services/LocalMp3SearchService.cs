using LyricsFinder.Core.Models;

namespace LyricsFinder.Core.Services;

public sealed class LocalMp3SearchService
{
    public Task<IReadOnlyList<Mp3TrackItem>> ScanMp3FolderAsync(
        string folderPath,
        bool includeSubdirectories = true,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<Mp3TrackItem>>(() =>
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                return Array.Empty<Mp3TrackItem>();
            }

            var results = new List<Mp3TrackItem>();
            var pendingDirs = new Stack<string>();
            pendingDirs.Push(folderPath);

            while (pendingDirs.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var currentDir = pendingDirs.Pop();

                IEnumerable<string> files;
                try
                {
                    files = Directory.EnumerateFiles(currentDir, "*.mp3", SearchOption.TopDirectoryOnly);
                }
                catch
                {
                    continue;
                }

                foreach (var filePath in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    results.Add(ReadMp3Track(filePath));
                    progress?.Report(results.Count);
                }

                if (!includeSubdirectories)
                {
                    continue;
                }

                try
                {
                    foreach (var subDir in Directory.EnumerateDirectories(currentDir))
                    {
                        var dirName = Path.GetFileName(subDir);
                        if (dirName.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase) ||
                            dirName.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        pendingDirs.Push(subDir);
                    }
                }
                catch
                {
                    // Skip folders without read permission.
                }
            }

            return results
                .OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(t => t.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }, cancellationToken);
    }

    public static IReadOnlyList<Mp3TrackItem> Filter(IEnumerable<Mp3TrackItem> items, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return items.ToList();
        }

        var tokens = keyword.Trim()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return items.Where(item =>
            tokens.All(token =>
                item.Title.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                item.Artist.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                item.Album.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                item.FileName.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                item.FilePath.Contains(token, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public static Mp3TrackItem ReadMp3Track(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        var (fallbackArtist, fallbackTitle) = LocalAudioScannerService.ParseFileName(fileName);

        long? fileSize = null;
        try
        {
            fileSize = new FileInfo(filePath).Length;
        }
        catch
        {
            // Ignore file info errors.
        }

        var item = new Mp3TrackItem
        {
            SourceKind = Mp3SourceKind.Local,
            FilePath = filePath,
            FileName = fileName,
            Title = fallbackTitle,
            Artist = fallbackArtist,
            Album = string.Empty,
            FileSizeBytes = fileSize
        };

        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Title))
            {
                item.Title = tagFile.Tag.Title.Trim();
            }

            var artist = tagFile.Tag.FirstPerformer ?? tagFile.Tag.FirstAlbumArtist;
            if (!string.IsNullOrWhiteSpace(artist))
            {
                item.Artist = artist.Trim();
            }

            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Album))
            {
                item.Album = tagFile.Tag.Album.Trim();
            }

            if (tagFile.Properties is not null)
            {
                if (tagFile.Properties.Duration.TotalSeconds > 0)
                {
                    item.DurationSeconds = Math.Round(tagFile.Properties.Duration.TotalSeconds, 1);
                }

                if (tagFile.Properties.AudioBitrate > 0)
                {
                    item.BitrateKbps = tagFile.Properties.AudioBitrate;
                }
            }
        }
        catch
        {
            // Keep filename fallback metadata if MP3 tags cannot be parsed.
        }

        return item;
    }
}
