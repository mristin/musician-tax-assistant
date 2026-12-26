using System.Numerics;
using System.Text;

namespace MusicianTax.Schema;

/// <summary>IBAN checksums (ISO 13616, mod 97).</summary>
public static class Iban
{
    /// <summary>Build a German IBAN from an 8-digit bank code and a 10-digit account number.</summary>
    public static string BuildGerman(string bankCode, string accountNumber)
    {
        if (bankCode.Length != 8 || !bankCode.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("Bank code must have 8 digits.", nameof(bankCode));
        }

        if (accountNumber.Length != 10 || !accountNumber.All(char.IsAsciiDigit))
        {
            throw new ArgumentException(
                "Account number must have 10 digits.",
                nameof(accountNumber)
            );
        }

        return Build("DE", bankCode + accountNumber);
    }

    /// <summary>Build an IBAN from a country code and a BBAN by computing the check digits.</summary>
    public static string Build(string country, string bban)
    {
        var rem = Mod97(bban + country + "00");
        var check = 98 - rem;
        return country
            + check.ToString("00", System.Globalization.CultureInfo.InvariantCulture)
            + bban;
    }

    /// <summary>Whether the IBAN (spaces allowed) has a valid checksum.</summary>
    public static bool IsValid(string iban)
    {
        var s = iban.Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        if (s.Length < 15 || s.Length > 34 || !s.All(char.IsAsciiLetterOrDigit))
        {
            return false;
        }

        return Mod97(s[4..] + s[..4]) == 1;
    }

    /// <summary>Group into blocks of four, as printed: <c>DE89 3704 0044 0532 0130 00</c>.</summary>
    public static string Format(string iban)
    {
        var s = iban.Replace(" ", "", StringComparison.Ordinal);
        var sb = new StringBuilder();
        for (var i = 0; i < s.Length; i++)
        {
            if (i > 0 && i % 4 == 0)
            {
                sb.Append(' ');
            }

            sb.Append(s[i]);
        }

        return sb.ToString();
    }

    private static int Mod97(string s)
    {
        var digits = new StringBuilder();
        foreach (var c in s)
        {
            if (char.IsAsciiDigit(c))
            {
                digits.Append(c);
            }
            else
            {
                digits.Append(
                    (char.ToUpperInvariant(c) - 'A' + 10).ToString(
                        System.Globalization.CultureInfo.InvariantCulture
                    )
                );
            }
        }

        return (int)(
            BigInteger.Parse(digits.ToString(), System.Globalization.CultureInfo.InvariantCulture)
            % 97
        );
    }
}

/// <summary>German VAT identification numbers (USt-IdNr.), ISO 7064 MOD 11,10.</summary>
public static class GermanVatId
{
    /// <summary>Compute the check digit for the first 8 digits.</summary>
    public static int CheckDigit(string eightDigits)
    {
        if (eightDigits.Length != 8 || !eightDigits.All(char.IsAsciiDigit))
        {
            throw new ArgumentException("Expected 8 digits.", nameof(eightDigits));
        }

        var product = 10;
        foreach (var c in eightDigits)
        {
            var sum = (c - '0' + product) % 10;
            if (sum == 0)
            {
                sum = 10;
            }

            product = (2 * sum) % 11;
        }

        var check = 11 - product;
        return check == 10 ? 0 : check;
    }

    /// <summary>Build <c>DE</c> + 8 digits + check digit. The first digit must not be 0.</summary>
    public static string Build(string eightDigits) => "DE" + eightDigits + CheckDigit(eightDigits);

    /// <summary>Whether <paramref name="vatId"/> is a valid German VAT ID.</summary>
    public static bool IsValid(string vatId)
    {
        var s = vatId.Replace(" ", "", StringComparison.Ordinal);
        return s.Length == 11
            && s.StartsWith("DE", StringComparison.Ordinal)
            && s[2..].All(char.IsAsciiDigit)
            && s[2] != '0'
            && CheckDigit(s[2..10]) == s[10] - '0';
    }
}
