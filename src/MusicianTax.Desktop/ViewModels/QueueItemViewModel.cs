using MusicianTax.Archive;
using MusicianTax.Desktop.Services;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>One document in the review queue.</summary>
public sealed class QueueItemViewModel : ViewModelBase
{
    public QueueItemViewModel(DocumentRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        Id = row.Id;
        Reviewed = row.Reviewed;
        Risk = row.Risk;
        var f = row.Fields;
        Name = Path.GetFileName(row.NamedPath ?? row.OriginalName);
        Class = row.Class;
        Direction = row.Direction;
        Party = (
            row.Direction == "income"
                ? (f.RecipientName as FieldValue<string>.Present)?.Value
                : (f.IssuerName as FieldValue<string>.Present)?.Value
        ) ?? row.OriginalName;
        _date = f.DocumentDate is FieldValue<DateOnly>.Present d ? d.Value : null;
        _gross = f.GrossTotal is FieldValue<Money>.Present g ? g.Value : null;
    }

    private readonly DateOnly? _date;
    private readonly Money? _gross;

    /// <summary>Shows every text in the current language.</summary>
    public void Relocalize() => OnPropertyChanged(string.Empty);

    public string Class { get; }

    public long Id { get; }

    public string Name { get; }

    public string ClassText => Display.Class(Class);

    public string Direction { get; }

    public string Party { get; }

    public string DateText => _date is { } d ? Display.Date(d) : "–";

    public string AmountText => _gross is { } g ? Display.Money(g) : "";

    public double Risk { get; }

    /// <summary>The row's full text for its tooltip (the row may be shortened).</summary>
    public string Tip => $"{Party}\n{ClassText} · {DateText}  {AmountText}".TrimEnd();

    public bool Reviewed { get; }

    /// <summary><c>reviewed</c>, <c>high</c> (≥ 0.5), <c>medium</c> (≥ 0.1) or <c>low</c>.</summary>
    public string Level =>
        Reviewed ? "reviewed"
        : Risk >= 0.5 ? "high"
        : Risk >= 0.1 ? "medium"
        : "low";

    public string RiskText => Reviewed ? T.QueueReviewed : F(T.QueueRisk, Display.Percent(Risk));

    public bool IsHigh => Level == "high";

    public bool IsMedium => Level == "medium";

    public bool IsLow => Level == "low";
}
