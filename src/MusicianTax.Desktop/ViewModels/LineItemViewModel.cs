using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using MusicianTax.Archive;
using MusicianTax.Desktop.Services;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>
/// A choice in a drop-down of a line item: a VAT rate (<see cref="Key"/> is the German text
/// sent to the correction, empty for none) or a purpose (null for the document's own).
/// </summary>
public sealed class LineOption(string? key, Func<string> label) : ViewModelBase
{
    public string? Key { get; } = key;

    public string Label => label();

    public void Relocalize() => OnPropertyChanged(nameof(Label));
}

/// <summary>
/// One line item of the document under review, editable (D43): description, quantity, unit
/// price, VAT rate, line total and the line's purpose. The values are the German
/// document's and stay as printed; <see cref="Input"/> sends only what was changed.
/// </summary>
public sealed partial class LineItemViewModel : ViewModelBase
{
    private readonly string _description0;
    private readonly string _quantity0;
    private readonly string _unitPrice0;
    private readonly LineOption _vatRate0;
    private readonly string _lineTotal0;
    private readonly LineOption _purpose0;

    [ObservableProperty]
    private string _description;

    [ObservableProperty]
    private string _quantity;

    [ObservableProperty]
    private string _unitPrice;

    [ObservableProperty]
    private LineOption _vatRate;

    [ObservableProperty]
    private string _lineTotal;

    [ObservableProperty]
    private LineOption _purpose;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NumberText))]
    private int _number;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _error = "";

    /// <summary>A stored line (<paramref name="source"/> its index) or, with null fields, a new one.</summary>
    public LineItemViewModel(
        int? source,
        LineItemFields? line,
        string? purpose,
        IReadOnlyList<LineOption> vatRates,
        IReadOnlyList<LineOption> purposes
    )
    {
        Source = source;
        VatRates = vatRates;
        Purposes = purposes;
        _description = _description0 = line is null ? "" : Text(line.Description);
        _quantity = _quantity0 = line is null ? "" : Text(line.Quantity);
        _unitPrice = _unitPrice0 = line is null ? "" : Text(line.UnitPrice);
        _lineTotal = _lineTotal0 = line is null ? "" : Text(line.LineTotal);
        var rate = line?.VatRate is FieldValue<decimal>.Present r ? r.Value : (decimal?)null;
        var rateKey = rate is { } x ? GermanRate(x) : "";
        var rateOption = vatRates.FirstOrDefault(o => o.Key == rateKey);
        if (rateOption is null)
        {
            // A rate of a foreign document (8,1 %): offered as printed for this line.
            rateOption = new LineOption(rateKey, () => rateKey);
            VatRates = [.. vatRates, rateOption];
        }

        _vatRate = _vatRate0 = rateOption;
        _purpose = _purpose0 = purposes.FirstOrDefault(o => o.Key == purpose) ?? purposes[0];
    }

    /// <summary>The index of the stored line, or null for a line the user added.</summary>
    public int? Source { get; }

    public bool IsNew => Source is null;

    public IReadOnlyList<LineOption> VatRates { get; }

    public IReadOnlyList<LineOption> Purposes { get; }

    public string NumberText => F(T.LineNumber, Number);

    public bool HasError => Error.Length > 0;

    /// <summary>The German text of a rate: <c>19 %</c>, <c>8,1 %</c>.</summary>
    public static string GermanRate(decimal rate) =>
        (rate * 100m).ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',') + " %";

    private static string Text<TV>(FieldValue<TV> value) =>
        value switch
        {
            FieldValue<TV>.Present p when !string.IsNullOrWhiteSpace(p.VisibleText) =>
                p.VisibleText,
            FieldValue<Money>.Present m => Display.GermanAmount(m.Value.ToDecimal()),
            FieldValue<decimal>.Present d => d
                .Value.ToString("0.####", CultureInfo.InvariantCulture)
                .Replace('.', ','),
            FieldValue<TV>.Present p => p.Value?.ToString() ?? "",
            _ => "",
        };

    /// <summary>Whether anything differs from the line as stored (always for a new line).</summary>
    public bool IsChanged =>
        IsNew
        || Changed(Description, _description0)
        || Changed(Quantity, _quantity0)
        || Changed(UnitPrice, _unitPrice0)
        || Changed(LineTotal, _lineTotal0)
        || !ReferenceEquals(VatRate, _vatRate0)
        || !ReferenceEquals(Purpose, _purpose0);

    private static bool Changed(string text, string original) =>
        !string.Equals(text.Trim(), original.Trim(), StringComparison.Ordinal);

    /// <summary>The line for the correction: changed texts only; for a new line, what was typed.</summary>
    public LineItemInput Input
    {
        get
        {
            string? Send(string text, string original) =>
                IsNew ? (string.IsNullOrWhiteSpace(text) ? null : text)
                : Changed(text, original) ? text
                : null;
            return new LineItemInput
            {
                Source = Source,
                Description = Send(Description, _description0),
                Quantity = Send(Quantity, _quantity0),
                UnitPrice = Send(UnitPrice, _unitPrice0),
                LineTotal = Send(LineTotal, _lineTotal0),
                VatRate =
                    IsNew ? (string.IsNullOrEmpty(VatRate.Key) ? null : VatRate.Key)
                    : ReferenceEquals(VatRate, _vatRate0) ? null
                    : VatRate.Key,
                Purpose = Purpose.Key,
            };
        }
    }

    /// <summary>Restores the line as stored.</summary>
    public void Revert()
    {
        Description = _description0;
        Quantity = _quantity0;
        UnitPrice = _unitPrice0;
        LineTotal = _lineTotal0;
        VatRate = _vatRate0;
        Purpose = _purpose0;
    }

    /// <summary>Shows the number in the current language (option labels are relocalized by their owner).</summary>
    public void Relocalize() => OnPropertyChanged(nameof(NumberText));
}
