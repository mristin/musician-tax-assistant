namespace MusicianTax.Dataset;

/// <summary>Compares two generated datasets file by file.</summary>
public static partial class DatasetComparer
{
    /// <summary>Files that hold timing or the environment and are expected to differ.</summary>
    public static readonly IReadOnlySet<string> Ignored = new HashSet<string>(
        StringComparer.Ordinal
    )
    {
        "reports/run.json",
    };

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".json",
        ".jsonl",
        ".xml",
        ".md",
    };

    /// <summary>
    /// The differences between <paramref name="left"/> and <paramref name="right"/>. With
    /// <paramref name="jsonOnly"/>, only text files (JSON, JSON Lines, XML) are compared, and
    /// the SHA-256 of binaries in documents.jsonl is ignored: binaries may differ between
    /// platforms' Skia builds.
    /// </summary>
    public static List<string> Compare(string left, string right, bool jsonOnly)
    {
        var differences = new List<string>();
        var a = Files(left, jsonOnly);
        var b = Files(right, jsonOnly);
        foreach (var f in a.Except(b, StringComparer.Ordinal))
        {
            differences.Add($"only in {left}: {f}");
        }

        foreach (var f in b.Except(a, StringComparer.Ordinal))
        {
            differences.Add($"only in {right}: {f}");
        }

        foreach (var f in a.Intersect(b, StringComparer.Ordinal))
        {
            var x = File.ReadAllBytes(Path.Combine(left, f));
            var y = File.ReadAllBytes(Path.Combine(right, f));
            if (jsonOnly && f == "documents.jsonl")
            {
                // The SHA-256 of binaries may differ between platforms' Skia builds.
                x = WithoutBinaryHashes(x);
                y = WithoutBinaryHashes(y);
            }

            if (!x.AsSpan().SequenceEqual(y))
            {
                differences.Add($"differs: {f}");
            }
        }

        differences.Sort(StringComparer.Ordinal);
        return differences;
    }

    private static byte[] WithoutBinaryHashes(byte[] jsonl) =>
        System.Text.Encoding.UTF8.GetBytes(
            Sha256Field().Replace(System.Text.Encoding.UTF8.GetString(jsonl), "\"sha256\":\"\"")
        );

    [System.Text.RegularExpressions.GeneratedRegex("\"sha256\":\"[0-9a-f]{64}\"")]
    private static partial System.Text.RegularExpressions.Regex Sha256Field();

    private static List<string> Files(string root, bool jsonOnly) =>
        [
            .. Directory
                .EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(f =>
                    Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/')
                )
                .Where(f =>
                    !Ignored.Contains(f) && !f.StartsWith("reports/", StringComparison.Ordinal)
                )
                .Where(f => !jsonOnly || TextExtensions.Contains(Path.GetExtension(f)))
                .Order(StringComparer.Ordinal),
        ];
}
