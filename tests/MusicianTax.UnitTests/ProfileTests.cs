using MusicianTax.Archive;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

/// <summary>Checking, normalizing, writing and reading the user profile (S30, D44).</summary>
public sealed class ProfileTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(),
        "mtax-profile-" + Guid.NewGuid().ToString("N")
    );

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static readonly string ValidIban = Iban.BuildGerman("37040044", "0532013000");

    private static readonly string ValidVatId = GermanVatId.Build("12345678");

    [Fact]
    public void A_valid_profile_is_normalized_for_saving()
    {
        var check = ProfileEditing.Check(
            new UserProfile
            {
                Names = ["  Felix   Haas ", "", "Fe\u0301lix Trio"],
                Ibans = [ValidIban.ToLowerInvariant()],
                VatIds = ["de " + ValidVatId[2..], "ATU12345678"],
                TaxNumbers = [" 21/815/08150 "],
            }
        );
        Assert.Empty(check.Errors);
        Assert.Empty(check.Warnings);
        Assert.Equal(["Felix Haas", "F\u00e9lix Trio"], check.Profile.Names);
        Assert.Equal(["DE89 3704 0044 0532 0130 00"], check.Profile.Ibans);
        Assert.Equal([ValidVatId, "ATU12345678"], check.Profile.VatIds);
        Assert.Equal(["21/815/08150"], check.Profile.TaxNumbers);
    }

    [Fact]
    public void Entries_that_are_not_valid_are_errors()
    {
        var wrongCheckDigit = ValidVatId[..^1] + (char)('0' + ((ValidVatId[^1] - '0' + 1) % 10));
        var check = ProfileEditing.Check(
            new UserProfile
            {
                Names = ["Felix Haas", "1234"],
                Ibans = [ValidIban, "DE00 3704 0044 0532 0130 00", "kein IBAN"],
                VatIds = [wrongCheckDigit, "DE12345", "X1", ValidVatId],
                TaxNumbers = ["21/815/0815O"],
            }
        );
        Assert.Equal(
            [
                (ProfileFields.Names, 2, "1234"),
                (ProfileFields.Ibans, 2, "DE00 3704 0044 0532 0130 00"),
                (ProfileFields.Ibans, 3, "kein IBAN"),
                (ProfileFields.VatIds, 1, wrongCheckDigit),
                (ProfileFields.VatIds, 2, "DE12345"),
                (ProfileFields.VatIds, 3, "X1"),
                (ProfileFields.TaxNumbers, 1, "21/815/0815O"),
            ],
            check.Errors.Select(e => (e.Field, e.Entry, e.Text))
        );
        Assert.Contains(
            "IBAN \"kein IBAN\" is not valid",
            check.Errors[2].Message,
            StringComparison.Ordinal
        );
        // The valid entries are kept.
        Assert.Equal(["Felix Haas"], check.Profile.Names);
        Assert.Equal([ValidVatId], check.Profile.VatIds);
    }

    [Fact]
    public void Doubts_are_warnings()
    {
        Assert.Equal(
            ["empty"],
            ProfileEditing.Check(new UserProfile { Names = [" ", ""] }).Warnings.Select(w => w.Code)
        );
        var check = ProfileEditing.Check(
            new UserProfile
            {
                Ibans = [ValidIban, Iban.Format(ValidIban).ToLowerInvariant()],
                TaxNumbers = ["123/456", "21/815/08150", "2181508150"],
            }
        );
        Assert.Empty(check.Errors);
        Assert.Equal(
            [
                ("no_name", "", ""),
                ("duplicate", ProfileFields.Ibans, "DE89 3704 0044 0532 0130 00"),
                ("tax_number_digits", ProfileFields.TaxNumbers, "123/456"),
                ("duplicate", ProfileFields.TaxNumbers, "2181508150"),
            ],
            check.Warnings.Select(w => (w.Code, w.Field, w.Text))
        );
        // A duplicate is saved once.
        Assert.Single(check.Profile.Ibans);
        Assert.Equal(["123/456", "21/815/08150"], check.Profile.TaxNumbers);
    }

    [Fact]
    public void Names_that_differ_only_in_case_or_spacing_are_duplicates()
    {
        var check = ProfileEditing.Check(
            new UserProfile { Names = ["Felix Haas", "FELIX  HAAS", "Felix-Haas"] }
        );
        Assert.Equal(["Felix Haas"], check.Profile.Names);
        Assert.Equal(2, check.Warnings.Count(w => w.Code == "duplicate"));
    }

    [Fact]
    public void Lines_are_split_trimmed_and_empty_ones_dropped() =>
        Assert.Equal(["a", "b c"], ProfileEditing.Lines(" a \r\n\r\n b c \n"));

    [Fact]
    public void The_profile_is_written_and_read_back()
    {
        Directory.CreateDirectory(_dir);
        Assert.Null(ProfileEditing.Read(_dir));
        var profile = new UserProfile { Names = ["Felix Haas"], Ibans = [ValidIban] };
        ProfileEditing.Write(_dir, profile);
        ProfileEditing.Write(_dir, profile with { Names = ["Felix Haas", "Haas Trio"] });
        var read = ProfileEditing.Read(_dir)!;
        Assert.Equal(["Felix Haas", "Haas Trio"], read.Names);
        Assert.Equal([ValidIban], read.Ibans);
        Assert.Equal(SchemaVersions.Profile, read.SchemaVersion);
        // Only profile.json is left: the temporary file was renamed over it.
        Assert.Equal([ArchiveStore.ProfileFile], Directory.GetFiles(_dir).Select(Path.GetFileName));
    }
}
