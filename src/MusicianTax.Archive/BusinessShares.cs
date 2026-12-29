using System.Globalization;

namespace MusicianTax.Archive;

/// <summary>A business share as the user typed it.</summary>
/// <param name="Valid">Whether the text is empty or a whole percentage from 0 to 100.</param>
/// <param name="Percent">The share in percent; null for an empty text (no share: all counts).</param>
public sealed record BusinessShareInput(bool Valid, int? Percent);

/// <summary>
/// The share of business use of an expense used privately too (D48), entered by the user in
/// review: a whole percentage from 0 to 100, with or without a percent sign. Only this share
/// of the net amount and the input VAT counts in the tax draft.
/// </summary>
public static class BusinessShares
{
    /// <summary>Parses a typed share: empty is no share, else a whole number from 0 to 100, optionally followed by %.</summary>
    public static BusinessShareInput Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        // Trim also removes the no-break spaces a localized percentage may carry ("60 %").
        var t = text.Trim().TrimEnd('%', '\u066A').Trim();
        if (t.Length == 0)
        {
            return new BusinessShareInput(true, null);
        }

        return
            int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var percent)
            && percent <= 100
            ? new BusinessShareInput(true, percent)
            : new BusinessShareInput(false, null);
    }

    /// <summary>The stored share as the review page shows it for editing: digits only, or empty.</summary>
    public static string Text(int? percent) =>
        percent is { } p ? p.ToString(CultureInfo.InvariantCulture) : "";
}
