using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

/// <summary>
/// The exported JSON Schemas are checked in under <c>schemas/</c>. Set
/// <c>MTAX_UPDATE_SNAPSHOTS=1</c> to update them after an intended change (and bump the
/// schema version).
/// </summary>
public class SchemaSnapshotTests
{
    public static TheoryData<string> FileNames =>
        [.. SchemaExport.TopLevel.Select(t => t.FileName)];

    [Theory]
    [MemberData(nameof(FileNames))]
    public void Exported_schema_matches_the_checked_in_file(string fileName)
    {
        var type = SchemaExport.TopLevel.Single(t => t.FileName == fileName).Type;
        var actual = SchemaExport.Export(type);
        var path = RepoPaths.Combine("schemas", fileName);
        if (RepoPaths.UpdateSnapshots)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual);
        }

        Assert.True(
            File.Exists(path),
            $"Missing {path}; run the tests with MTAX_UPDATE_SNAPSHOTS=1."
        );
        Assert.Equal(File.ReadAllText(path), actual);
    }
}
