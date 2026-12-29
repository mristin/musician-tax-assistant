namespace MusicianTax.Desktop.Tests;

/// <summary>Checks on the test sources themselves.</summary>
public sealed class TestSourceTests
{
    /// <summary>
    /// The session's Dispatch, given an async lambda without a return value, waits only until the
    /// first await, so the assertions after it may never run; scenarios go through
    /// <see cref="Scenario.Run"/> instead, the only place that calls Dispatch.
    /// </summary>
    [Fact]
    public void Scenarios_run_to_the_end_through_the_shared_helper()
    {
        // Split so that this file does not match itself.
        var call = "." + "Dispatch(";
        var folder = Path.Combine(Repo.Root, "tests", "MusicianTax.Desktop.Tests");
        var offending = Directory
            .GetFiles(folder, "*.cs")
            .Where(f => Path.GetFileName(f) != "TestSupport.cs")
            .Where(f => File.ReadAllText(f).Contains(call, StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Empty(offending);
    }
}
