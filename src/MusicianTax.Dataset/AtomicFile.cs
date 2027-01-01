namespace MusicianTax.Dataset;

/// <summary>
/// Writes files so that they are never left half-written: the data goes into a temporary
/// file next to the target, is flushed to the disk and is then renamed over the target.
/// Adapted from hajde-ano (same author, MIT).
/// </summary>
public static class AtomicFile
{
    public const string TemporarySuffix = ".tmp";

    /// <summary>Write <paramref name="data"/> to <paramref name="path"/>, replacing it.</summary>
    public static void Write(string path, byte[] data, bool readOnly = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = $"{path}.{Guid.NewGuid():N}{TemporarySuffix}";
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
        };
        try
        {
            using (var fs = new FileStream(tmp, options))
            {
                fs.Write(data);
                fs.Flush(true);
            }

            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
            }

            File.Move(tmp, path, overwrite: true);
            if (readOnly)
            {
                File.SetAttributes(path, FileAttributes.ReadOnly);
            }
        }
        catch
        {
            TryDelete(tmp);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Left over; harmless.
        }
    }
}

/// <summary>Resolves output paths and refuses any that escape their root.</summary>
public static class SafePath
{
    public static string Under(string root, string relative)
    {
        var full = Path.GetFullPath(Path.Combine(root, relative));
        var rootFull =
            Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (
            !full.StartsWith(
                rootFull,
                OperatingSystem.IsLinux()
                    ? StringComparison.Ordinal
                    : StringComparison.OrdinalIgnoreCase
            )
        )
        {
            throw new InvalidOperationException($"Path {relative} escapes {root}.");
        }

        return full;
    }
}
