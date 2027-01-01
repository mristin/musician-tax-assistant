using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Classification;

/// <summary>
/// Goods that are commonly used privately as well as for business (computers, phones,
/// screens, cameras and their peripherals), found by their names on a purchase (D48). Only
/// the business share of such a purchase counts (Vorsteuer and expense), and no document says
/// what that share is, so a purchase that names one is classified with the purpose
/// <c>mixed</c> and flagged for review, whatever purpose the head guessed. It never decides
/// an amount: the user enters the share during review.
/// </summary>
public static class MixedUseGoods
{
    /// <summary>The review reason of a purchase with the purpose <c>mixed</c>.</summary>
    public const string ReviewReason = "mixed_use";

    /// <summary>Folded names found anywhere in a word (German compounds such as "Gaming-Laptop").</summary>
    private static readonly string[] Parts =
    [
        "laptop",
        "notebook",
        "computer",
        "macbook",
        "smartphone",
        "mobiltelefon",
        "iphone",
        "ipad",
        "bildschirm",
        "festplatte",
        "kamera",
        "camera",
        "camcorder",
        "fernseher",
        "webcam",
        "headset",
        "audio-interface",
        "audiointerface",
        "usb-mikrofon",
        "spielkonsole",
        "tablet-pc",
    ];

    /// <summary>
    /// Folded names that end a word ("Studiomonitor", "Laserdrucker") but are not found
    /// inside one ("Monitorwege", "Druckerpapier", "Druckerei").
    /// </summary>
    private static readonly string[] Endings = ["monitor", "monitore", "drucker", "printer"];

    /// <summary>Folded names that are a whole word only ("PC", not "PCs-Service").</summary>
    private static readonly string[] Words = ["pc", "handy", "tablet", "router", "ssd"];

    /// <summary>The first word that names mixed-use goods, folded, or null.</summary>
    public static string? Find(IReadOnlyList<IngestedWord> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        var keep = TextNormalizer.MarkerMask(words);
        for (var i = 0; i < words.Count; i++)
        {
            if (!keep[i])
            {
                continue;
            }

            var w = TextNormalizer.Fold(words[i].Text).TrimEnd('.', ',', ':', ';', ')', '!', '?');
            if (Names(w))
            {
                return w;
            }
        }

        return null;
    }

    /// <summary>Whether one folded word names mixed-use goods.</summary>
    public static bool Names(string folded)
    {
        ArgumentNullException.ThrowIfNull(folded);
        return Parts.Any(p => folded.Contains(p, StringComparison.Ordinal))
            || Endings.Any(e => folded.EndsWith(e, StringComparison.Ordinal))
            || Words.Contains(folded, StringComparer.Ordinal);
    }
}
