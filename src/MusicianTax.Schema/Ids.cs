using System.Security.Cryptography;
using System.Text;

namespace MusicianTax.Schema;

/// <summary>Crockford base32 (no I, L, O, U), lower-case.</summary>
public static class Crockford32
{
    private const string Alphabet = "0123456789abcdefghjkmnpqrstvwxyz";

    /// <summary>Encode the first <paramref name="chars"/>×5 bits of <paramref name="bytes"/>.</summary>
    public static string Encode(ReadOnlySpan<byte> bytes, int chars)
    {
        if (chars * 5 > bytes.Length * 8)
        {
            throw new ArgumentOutOfRangeException(nameof(chars), "Not enough bytes.");
        }

        var sb = new StringBuilder(chars);
        for (var i = 0; i < chars; i++)
        {
            var bit = i * 5;
            var value = 0;
            for (var b = 0; b < 5; b++)
            {
                var pos = bit + b;
                var set = (bytes[pos / 8] >> (7 - (pos % 8))) & 1;
                value = (value << 1) | set;
            }

            sb.Append(Alphabet[value]);
        }

        return sb.ToString();
    }
}

/// <summary>
/// Stable identifiers derived from (dataset seed, generator major version, path). They do
/// not change when unrelated configuration changes.
/// </summary>
public static class StableId
{
    /// <summary>The number of base32 characters after the prefix.</summary>
    public const int Length = 20;

    /// <summary>Derive an ID such as <c>doc_0123…</c>.</summary>
    public static string Derive(string prefix, ulong seed, int generatorMajor, string path)
    {
        var input = Encoding.UTF8.GetBytes($"{seed}\u001f{generatorMajor}\u001f{path}");
        var hash = SHA256.HashData(input);
        return prefix + "_" + Crockford32.Encode(hash, Length);
    }

    /// <summary>Whether <paramref name="id"/> has the shape of a stable ID with <paramref name="prefix"/>.</summary>
    public static bool IsValid(string id, string prefix) =>
        id.Length == prefix.Length + 1 + Length
        && id.StartsWith(prefix + "_", StringComparison.Ordinal)
        && id[(prefix.Length + 1)..]
            .All(c => "0123456789abcdefghjkmnpqrstvwxyz".Contains(c, StringComparison.Ordinal));
}

/// <summary>Hex SHA-256 helpers.</summary>
public static class Sha256Hex
{
    public static string Of(ReadOnlySpan<byte> data) =>
        Convert.ToHexStringLower(SHA256.HashData(data));

    public static string OfFile(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(fs));
    }
}
