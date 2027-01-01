namespace MusicianTax.UnitTests;

/// <summary>Locates files of the repository from the test output directory.</summary>
internal static class RepoPaths
{
    private const string LfsPointerHeader = "version https://git-lfs.github.com/spec/v1";

    public static string Root { get; } = FindRoot();

    /// <summary>Whether snapshot tests should overwrite the checked-in files.</summary>
    public static bool UpdateSnapshots =>
        Environment.GetEnvironmentVariable("MTAX_UPDATE_SNAPSHOTS") == "1";

    public static string Combine(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>Fail clearly if a binary file is still a Git LFS pointer.</summary>
    public static void AssertNotLfsPointer(string path)
    {
        using var fs = File.OpenRead(path);
        var buffer = new byte[LfsPointerHeader.Length];
        var read = fs.Read(buffer, 0, buffer.Length);
        var head = System.Text.Encoding.ASCII.GetString(buffer, 0, read);
        Assert.False(
            head == LfsPointerHeader,
            $"{path} is a Git LFS pointer. Run `git lfs install && git lfs pull`."
        );
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MusicianTax.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
