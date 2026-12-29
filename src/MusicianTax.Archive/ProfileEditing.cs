using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Archive;

/// <summary>The lists of a user profile (keys of <see cref="UserProfile"/> in snake case).</summary>
public static class ProfileFields
{
    public const string Names = "names";
    public const string Ibans = "ibans";
    public const string VatIds = "vat_ids";
    public const string TaxNumbers = "tax_numbers";

    public static readonly IReadOnlyList<string> Values = [Names, Ibans, VatIds, TaxNumbers];

    /// <summary>The entries of one list of <paramref name="profile"/>.</summary>
    public static IReadOnlyList<string> Of(UserProfile profile, string field)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return field switch
        {
            Names => profile.Names,
            Ibans => profile.Ibans,
            VatIds => profile.VatIds,
            TaxNumbers => profile.TaxNumbers,
            _ => throw new ArgumentException($"{field} is not a profile field."),
        };
    }
}

/// <summary>An entry of the profile that cannot be saved.</summary>
/// <param name="Field">The list (<see cref="ProfileFields"/>).</param>
/// <param name="Entry">The 1-based entry among the non-empty entries of the list.</param>
/// <param name="Text">The entry as typed (trimmed).</param>
public sealed record ProfileError(string Field, int Entry, string Text)
{
    /// <summary>An English sentence for the CLI and for exceptions.</summary>
    public string Message =>
        Field switch
        {
            ProfileFields.Names => $"name \"{Text}\" has no letter",
            ProfileFields.Ibans =>
                $"IBAN \"{Text}\" is not valid (wrong check digits, length or characters)",
            ProfileFields.VatIds =>
                $"VAT ID \"{Text}\" is not valid (a country code and 2–12 letters or digits; a German one DE and 9 digits with a valid check digit)",
            _ =>
                $"tax number \"{Text}\" is not valid (digits with spaces, slashes or hyphens only)",
        };
}

/// <summary>A doubt about the profile; it can still be saved.</summary>
/// <param name="Code">
/// <c>empty</c>: no entry at all; <c>no_name</c>: no name; <c>duplicate</c>: an entry of
/// <paramref name="Field"/> given twice (saved once); <c>tax_number_digits</c>: a tax number
/// without the 10 to 13 digits of a Steuernummer.
/// </param>
/// <param name="Field">The list concerned (<see cref="ProfileFields"/>), or empty.</param>
/// <param name="Text">The entry concerned, as it would be saved, or empty.</param>
public sealed record ProfileWarning(string Code, string Field = "", string Text = "")
{
    /// <summary>An English sentence for the CLI and the audit log.</summary>
    public string Message =>
        Code switch
        {
            "empty" => "the profile is empty: invoices cannot be told apart as income or expense",
            "no_name" =>
                "no name: invoices are recognised as the user's only by an IBAN or a tax ID",
            "duplicate" => $"\"{Text}\" is given twice; it is saved once",
            _ => $"tax number \"{Text}\" does not have the 10 to 13 digits of a Steuernummer",
        };
}

/// <summary>A checked profile: the entries as they would be saved, errors and doubts.</summary>
/// <param name="Profile">Trimmed, normalized (NFC, single spaces, IBANs in groups of four, VAT IDs without spaces, upper case) and without duplicates or empty entries.</param>
/// <param name="Errors">Entries that cannot be saved; any blocks saving.</param>
/// <param name="Warnings">Doubts that do not block saving.</param>
public sealed record ProfileCheck(
    UserProfile Profile,
    IReadOnlyList<ProfileError> Errors,
    IReadOnlyList<ProfileWarning> Warnings
);

/// <summary>The outcome of saving a profile (D44).</summary>
/// <param name="Profile">The profile as saved.</param>
/// <param name="Warnings">The doubts at the time of saving.</param>
/// <param name="Redecided">The unreviewed documents whose direction or subtype changed with the new profile.</param>
public sealed record ProfileSaveResult(
    UserProfile Profile,
    IReadOnlyList<ProfileWarning> Warnings,
    IReadOnlyList<long> Redecided
);

/// <summary>
/// Checks, normalizes, reads and writes the user profile (<c>profile.json</c>, D44). The
/// profile holds what identifies the user on a document: names, IBANs, VAT IDs and tax
/// numbers.
/// </summary>
public static class ProfileEditing
{
    /// <summary>The entries of a text with one entry per line (empty lines are dropped).</summary>
    public static IReadOnlyList<string> Lines(string? text) =>
        string.IsNullOrEmpty(text)
            ? []
            : [.. text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)];

    /// <summary>Checks the entries of <paramref name="input"/> and normalizes them for saving.</summary>
    public static ProfileCheck Check(UserProfile input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new List<ProfileError>();
        var warnings = new List<ProfileWarning>();
        var lists = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var field in ProfileFields.Values)
        {
            var kept = new List<string>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var entry = 0;
            foreach (var raw in ProfileFields.Of(input, field))
            {
                var text = Clean(raw ?? "");
                if (text.Length == 0)
                {
                    continue;
                }

                entry++;
                if (!IsValid(field, text))
                {
                    errors.Add(new ProfileError(field, entry, text));
                    continue;
                }

                var value = Normalize(field, text);
                if (!keys.Add(Key(value)))
                {
                    warnings.Add(new ProfileWarning("duplicate", field, value));
                    continue;
                }

                if (
                    field == ProfileFields.TaxNumbers
                    && value.Count(char.IsAsciiDigit) is < 10 or > 13
                )
                {
                    warnings.Add(new ProfileWarning("tax_number_digits", field, value));
                }

                kept.Add(value);
            }

            lists[field] = kept;
        }

        var profile = new UserProfile
        {
            Names = lists[ProfileFields.Names],
            Ibans = lists[ProfileFields.Ibans],
            VatIds = lists[ProfileFields.VatIds],
            TaxNumbers = lists[ProfileFields.TaxNumbers],
        };
        var any = ProfileFields.Values.Any(f =>
            ProfileFields.Of(input, f).Any(e => Clean(e ?? "").Length > 0)
        );
        if (!any)
        {
            warnings.Insert(0, new ProfileWarning("empty"));
        }
        else if (!ProfileFields.Of(input, ProfileFields.Names).Any(e => Clean(e ?? "").Length > 0))
        {
            warnings.Insert(0, new ProfileWarning("no_name"));
        }

        return new ProfileCheck(profile, errors, warnings);
    }

    /// <summary>The profile of the archive in <paramref name="root"/>, or null if it has none.</summary>
    public static UserProfile? Read(string root)
    {
        var file = Path.Combine(root, ArchiveStore.ProfileFile);
        return File.Exists(file) ? Json.Read<UserProfile>(file) : null;
    }

    /// <summary>
    /// Writes <paramref name="profile"/> as <c>profile.json</c> of the archive in
    /// <paramref name="root"/>: into a temporary file next to it, then renamed over the old
    /// one, so the file is either the old or the new profile.
    /// </summary>
    public static void Write(string root, UserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var file = Path.Combine(root, ArchiveStore.ProfileFile);
        var temp = file + ".tmp";
        File.WriteAllBytes(
            temp,
            Json.ToBytes(profile with { SchemaVersion = SchemaVersions.Profile })
        );
        File.Move(temp, file, overwrite: true);
    }

    /// <summary>Trimmed, NFC, every run of white space one space.</summary>
    private static string Clean(string s)
    {
        var sb = new StringBuilder(s.Length);
        var space = false;
        foreach (var c in UnicodeNormalizer.ToNfc(s).Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                space = true;
                continue;
            }

            if (space)
            {
                sb.Append(' ');
                space = false;
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    private static string Compact(string s) =>
        new([.. s.Where(c => !char.IsWhiteSpace(c)).Select(char.ToUpperInvariant)]);

    private static bool IsValid(string field, string text)
    {
        switch (field)
        {
            case ProfileFields.Names:
                return text.Any(char.IsLetter);
            case ProfileFields.Ibans:
                return Iban.IsValid(Compact(text));
            case ProfileFields.VatIds:
                var id = Compact(text);
                if (id.StartsWith("DE", StringComparison.Ordinal))
                {
                    return GermanVatId.IsValid(id);
                }

                return id.Length is >= 4 and <= 14
                    && char.IsAsciiLetterUpper(id[0])
                    && char.IsAsciiLetterUpper(id[1])
                    && id[2..].All(char.IsAsciiLetterOrDigit)
                    && id[2..].Any(char.IsAsciiDigit);
            default:
                return text.Any(char.IsAsciiDigit)
                    && text.All(c => char.IsAsciiDigit(c) || c is ' ' or '/' or '-');
        }
    }

    private static string Normalize(string field, string text) =>
        field switch
        {
            ProfileFields.Ibans => Iban.Format(Compact(text)),
            ProfileFields.VatIds => Compact(text),
            _ => text,
        };

    /// <summary>What makes two entries the same: the letters and digits, case ignored, as the classifier compares them.</summary>
    private static string Key(string value) =>
        new([.. value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant)]);
}
