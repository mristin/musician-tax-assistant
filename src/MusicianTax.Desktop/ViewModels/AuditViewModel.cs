using System.Collections.ObjectModel;
using System.Globalization;
using MusicianTax.Archive;
using MusicianTax.Desktop.Services;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>One audit entry as shown.</summary>
public sealed record AuditRow(string At, string Document, string Action, string Detail);

/// <summary>The audit log of the archive, newest first (DESIGN.md §7.10.2).</summary>
public sealed class AuditViewModel : ViewModelBase
{
    private IReadOnlyList<AuditEntry> _entries = [];

    public ObservableCollection<AuditRow> Entries { get; } = [];

    /// <summary>Shows the entries again in the current language.</summary>
    public void Relocalize() => SetEntries(_entries);

    public void SetEntries(IReadOnlyList<AuditEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        _entries = entries;
        Entries.Clear();
        foreach (var e in entries.OrderByDescending(e => e.Id))
        {
            Entries.Add(
                new AuditRow(
                    Display.Timestamp(e.At),
                    e.DocumentId is { } id ? "#" + id.ToString(CultureInfo.InvariantCulture) : "",
                    Display.AuditAction(e.Action),
                    e.DetailJson
                )
            );
        }
    }
}
