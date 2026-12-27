using System.Text;

namespace MusicianTax.Schema;

/// <summary>
/// Unicode normalization forms C and KC (UAX #15), implemented without ICU.
/// </summary>
/// <remarks>
/// The build sets <c>InvariantGlobalization</c>, under which <see cref="string.Normalize()"/>
/// returns its input unchanged. The tables come from <c>dev/generate_unicode_tables.py</c>
/// (Unicode <see cref="UnicodeVersion"/>); Hangul syllables are handled algorithmically.
/// </remarks>
public static class UnicodeNormalizer
{
    /// <summary>The Unicode version of the tables.</summary>
    public const string UnicodeVersion = UnicodeData.Version;

    private const int SBase = 0xAC00;
    private const int LBase = 0x1100;
    private const int VBase = 0x1161;
    private const int TBase = 0x11A7;
    private const int LCount = 19;
    private const int VCount = 21;
    private const int TCount = 28;
    private const int NCount = VCount * TCount;
    private const int SCount = LCount * NCount;

    private static readonly Dictionary<int, int> Ccc = LoadCcc();
    private static readonly Dictionary<int, int[]> CanonicalMap = LoadMap(UnicodeData.Canonical);
    private static readonly Dictionary<int, int[]> CompatMap = LoadMap(UnicodeData.Compatibility);
    private static readonly Dictionary<long, int> Composites = LoadComposites();

    /// <summary>Canonical composition (NFC).</summary>
    public static string ToNfc(string s) => Normalize(s, compatibility: false, compose: true);

    /// <summary>Compatibility composition (NFKC): folds ligatures, full-width forms and the like.</summary>
    public static string ToNfkc(string s) => Normalize(s, compatibility: true, compose: true);

    /// <summary>Canonical decomposition (NFD).</summary>
    public static string ToNfd(string s) => Normalize(s, compatibility: false, compose: false);

    /// <summary>Compatibility decomposition (NFKD).</summary>
    public static string ToNfkd(string s) => Normalize(s, compatibility: true, compose: false);

    private static string Normalize(string s, bool compatibility, bool compose)
    {
        // Below U+00A0 nothing decomposes; below U+00C0 nothing decomposes canonically; and
        // below U+0300 nothing composes, since there are no combining marks.
        var stable =
            compatibility ? 0xA0
            : compose ? 0x300
            : 0xC0;
        var fast = true;
        foreach (var c in s)
        {
            if (c >= stable)
            {
                fast = false;
                break;
            }
        }

        if (fast)
        {
            return s;
        }

        var buffer = new List<int>(s.Length + 8);
        for (var i = 0; i < s.Length; i++)
        {
            int cp = s[i];
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                cp = char.ConvertToUtf32(s[i], s[i + 1]);
                i++;
            }

            Decompose(cp, compatibility, buffer);
        }

        CanonicalOrder(buffer);
        if (compose)
        {
            Compose(buffer);
        }

        var sb = new StringBuilder(buffer.Count);
        foreach (var cp in buffer)
        {
            if (cp < 0x10000)
            {
                sb.Append((char)cp);
            }
            else
            {
                sb.Append(char.ConvertFromUtf32(cp));
            }
        }

        return sb.ToString();
    }

    private static void Decompose(int cp, bool compatibility, List<int> output)
    {
        var s = cp - SBase;
        if (s is >= 0 and < SCount)
        {
            output.Add(LBase + s / NCount);
            output.Add(VBase + s % NCount / TCount);
            var t = s % TCount;
            if (t != 0)
            {
                output.Add(TBase + t);
            }

            return;
        }

        if (compatibility && CompatMap.TryGetValue(cp, out var compat))
        {
            output.AddRange(compat);
        }
        else if (CanonicalMap.TryGetValue(cp, out var canonical))
        {
            output.AddRange(canonical);
        }
        else
        {
            output.Add(cp);
        }
    }

    private static int CombiningClass(int cp) => Ccc.GetValueOrDefault(cp);

    private static void CanonicalOrder(List<int> buffer)
    {
        // Stable insertion sort of each run of non-starters by combining class.
        for (var i = 1; i < buffer.Count; i++)
        {
            var c = CombiningClass(buffer[i]);
            if (c == 0)
            {
                continue;
            }

            var j = i;
            var cp = buffer[i];
            while (j > 0)
            {
                var prev = CombiningClass(buffer[j - 1]);
                if (prev <= c)
                {
                    break;
                }

                buffer[j] = buffer[j - 1];
                j--;
            }

            buffer[j] = cp;
        }
    }

    private static void Compose(List<int> buffer)
    {
        if (buffer.Count == 0)
        {
            return;
        }

        var starter = -1;
        var lastClass = -1;
        var write = 0;
        for (var read = 0; read < buffer.Count; read++)
        {
            var cp = buffer[read];
            var cc = CombiningClass(cp);
            if (starter >= 0 && (lastClass < cc || lastClass == 0 && write - 1 == starter))
            {
                // Not blocked: the previous kept character is the starter itself or has a lower class.
                if (TryCompose(buffer[starter], cp, out var composite))
                {
                    buffer[starter] = composite;
                    continue;
                }
            }

            if (cc == 0)
            {
                starter = write;
                lastClass = 0;
            }
            else
            {
                lastClass = cc;
            }

            buffer[write++] = cp;
        }

        buffer.RemoveRange(write, buffer.Count - write);
    }

    private static bool TryCompose(int first, int second, out int composite)
    {
        var l = first - LBase;
        if (l is >= 0 and < LCount)
        {
            var v = second - VBase;
            if (v is >= 0 and < VCount)
            {
                composite = SBase + (l * VCount + v) * TCount;
                return true;
            }
        }

        var s = first - SBase;
        if (s is >= 0 and < SCount && s % TCount == 0)
        {
            var t = second - TBase;
            if (t is > 0 and < TCount)
            {
                composite = first + t;
                return true;
            }
        }

        return Composites.TryGetValue(Key(first, second), out composite);
    }

    private static long Key(int first, int second) => ((long)first << 21) | (uint)second;

    private static Dictionary<int, int> LoadCcc()
    {
        var data = UnicodeData.CombiningClasses;
        var result = new Dictionary<int, int>(data.Length / 2);
        for (var i = 0; i < data.Length; i += 2)
        {
            result[data[i]] = data[i + 1];
        }

        return result;
    }

    private static Dictionary<int, int[]> LoadMap(ReadOnlySpan<int> data)
    {
        var result = new Dictionary<int, int[]>();
        for (var i = 0; i < data.Length; )
        {
            var key = data[i];
            var length = data[i + 1];
            result[key] = data.Slice(i + 2, length).ToArray();
            i += 2 + length;
        }

        return result;
    }

    private static Dictionary<long, int> LoadComposites()
    {
        var data = UnicodeData.Compositions;
        var result = new Dictionary<long, int>(data.Length / 3);
        for (var i = 0; i < data.Length; i += 3)
        {
            result[Key(data[i], data[i + 1])] = data[i + 2];
        }

        return result;
    }
}
