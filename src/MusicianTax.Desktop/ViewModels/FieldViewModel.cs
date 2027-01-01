using System.Text.Json;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using MusicianTax.Desktop.Services;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>One header field of the document under review, editable.</summary>
public sealed partial class FieldViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChanged))]
    private string _text;

    [ObservableProperty]
    private bool _isSelected;

    public FieldViewModel(
        string key,
        JsonNode? node,
        double? confidence,
        bool calibrated,
        double? acceptThreshold
    )
    {
        Key = key;
        _calibrated = calibrated;
        State = (string?)node?["state"] ?? FieldStates.Absent;
        Confidence = confidence;
        var evidence = node?["evidence"]?.Deserialize<List<EvidenceRef>>(Json.Compact) ?? [];
        var candidates = node?["candidates"] as JsonArray;
        if (candidates is not null)
        {
            evidence =
            [
                .. candidates.SelectMany(c =>
                    c?["evidence"]?.Deserialize<List<EvidenceRef>>(Json.Compact) ?? []
                ),
            ];
        }

        Evidence = evidence;
        OriginalText = State == FieldStates.Present ? PresentText(node!) : "";
        _text = OriginalText;
        _readings = string.Join(
            " / ",
            candidates?.Select(c => (string?)c?["visible_text"] ?? "?") ?? []
        );
        NeedsAttention =
            State is FieldStates.Ambiguous or FieldStates.Illegible
            || (confidence is { } c && acceptThreshold is { } t && c < t);
    }

    private static string PresentText(JsonNode node)
    {
        var visible = (string?)node["visible_text"];
        if (!string.IsNullOrWhiteSpace(visible))
        {
            return visible;
        }

        return node["value"] switch
        {
            JsonValue v => v.ToString(),
            // The document's own (German) format, which the correction parser reads back.
            JsonObject o when o["minor"] is { } minor && o["currency"] is { } cur =>
                Display.GermanAmount((decimal)minor / 100m) + " " + cur,
            { } other => other.ToJsonString(),
            null => "",
        };
    }

    public string Key { get; }

    private readonly bool _calibrated;

    /// <summary>The readings of an ambiguous field, as printed.</summary>
    private readonly string _readings;

    public string Label => Display.Field(Key);

    /// <summary><c>present</c>, <c>absent</c>, <c>ambiguous</c> or <c>illegible</c>.</summary>
    public string State { get; }

    public double? Confidence { get; }

    public IReadOnlyList<EvidenceRef> Evidence { get; }

    public string OriginalText { get; }

    /// <summary>Confidence, or why the field has no value.</summary>
    public string Hint =>
        State switch
        {
            FieldStates.Ambiguous => F(T.HintAmbiguous, _readings),
            FieldStates.Illegible => T.HintIllegible,
            FieldStates.Absent => T.HintNotFound,
            _ when Confidence is { } p => F(
                _calibrated ? T.HintConfidence : T.HintScore,
                Display.Percent(p)
            ),
            _ => T.HintEntered,
        };

    /// <summary>Shows the label and the hint in the current language (the value is kept).</summary>
    public void Relocalize()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Hint));
    }

    /// <summary>Ambiguous, illegible, or below the calibrated accept threshold.</summary>
    public bool NeedsAttention { get; }

    public bool IsChanged =>
        !string.Equals(Text.Trim(), OriginalText.Trim(), StringComparison.Ordinal);

    /// <summary>The correction for <see cref="MusicianTax.Archive.ArchiveService.Correct"/>, or null if unchanged.</summary>
    public (string Field, string Text)? Change =>
        !IsChanged ? null
        : string.IsNullOrWhiteSpace(Text) ? (Key, FieldStates.Absent)
        : (Key, Text.Trim());

    public void Revert() => Text = OriginalText;
}
