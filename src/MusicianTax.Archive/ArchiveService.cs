using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Classification;
using MusicianTax.Constraints;
using MusicianTax.Extraction;
using MusicianTax.Ingestion;
using MusicianTax.Schema;
using MusicianTax.Templates;
using MusicianTax.Uncertainty;

namespace MusicianTax.Archive;

/// <summary>Confidence of the present header values of a document, by field.</summary>
/// <param name="Values">Probability (calibrated) or raw tagger score, by field.</param>
/// <param name="Calibrated">Whether <paramref name="Values"/> are calibrated probabilities.</param>
public sealed record FieldConfidences(IReadOnlyDictionary<string, double> Values, bool Calibrated);

/// <summary>The outcome of adding a file.</summary>
public sealed record AddResult(DocumentRow Document, bool Duplicate);

/// <summary>
/// The application core (DESIGN.md §7.10.1): the whole pipeline for one file, corrections,
/// export. It holds no UI and no global state; the CLI and a future UI call it.
/// </summary>
public sealed class ArchiveService(
    ArchiveStore store,
    ClassifierModel classifierModel,
    ExtractorModel extractorModel,
    CalibrationModel? calibration,
    IngestionOptions ingestion,
    UserProfile? profile
)
{
    /// <summary>Template similarity threshold (DESIGN.md §7.7.1).</summary>
    public const double TemplateThreshold = 0.55;

    private readonly DocumentClassifier _classifier = new(classifierModel);
    private readonly DocumentExtractor _extractor = new(extractorModel);

    /// <summary>The user profile: the archive's when the service was made, then the one last saved.</summary>
    private UserProfile? _profile = profile;

    /// <summary>The user profile the service uses, or null.</summary>
    public UserProfile? Profile => _profile;

    private static string Text(object o) => Encoding.UTF8.GetString(Json.ToBytes(o));

    private static string Quote(string s) => JsonSerializer.Serialize(s);

    public AddResult Add(byte[] bytes, string originalName)
    {
        var sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
        if (store.BySha256(sha) is { } existing)
        {
            store.Audit(
                existing.Id,
                "duplicate_ignored",
                $"{{\"original_name\":{Quote(originalName)}}}"
            );
            return new AddResult(existing, true);
        }

        var ext = Path.GetExtension(originalName).ToLowerInvariant();
        var stored = "originals/" + sha + (ext.Length is > 0 and <= 8 ? ext : ".bin");
        var storedFull = store.FullPath(stored);
        if (!File.Exists(storedFull))
        {
            File.WriteAllBytes(storedFull, bytes);
        }

        var doc = Ingestor.Ingest(bytes, ingestion);
        var classification = _classifier.Classify(doc, _profile);
        var cls = classification.FromEInvoice ? "invoice" : classification.ClassHead.Value;
        var fingerprint = Fingerprints.Of(doc);
        var template = MatchTemplate(fingerprint);
        var extraction = template is null
            ? _extractor.Extract(doc, cls, _profile, subtype: classification.Subtype.Value)
            : TemplateLearner.Extract(
                _extractor,
                doc,
                cls,
                _profile,
                template,
                TemplatePolicy.Adaptive,
                classification.Subtype.Value
            );
        var checks = ConstraintChecker.Check(extraction);
        var row = new DocumentRow
        {
            Sha256 = sha,
            OriginalName = originalName,
            StoredPath = stored,
            AddedAt = store.Now(),
            Class = classification.OutOfScope.IsOutOfScope ? "unknown" : cls,
            Direction = classification.Direction.Value,
            Risk = Risk(classification, extraction, checks),
            Reviewed = false,
            TemplateId = template?.Id,
            ClassifierVersion = classifierModel.Spec.ModelVersion,
            ExtractorVersion = extractorModel.Spec.ModelVersion,
            IngestedJson = Text(doc),
            ClassificationJson = Text(classification),
            ExtractionJson = Text(extraction),
            ConstraintsJson = Text(checks),
            FieldsJson = Text(checks.Fields),
            Fingerprint = fingerprint.Encode(),
        };
        row = row with { NamedPath = Name(row, null) };
        var id = store.Insert(
            row,
            $"{{\"original_name\":{Quote(originalName)},\"classifier\":{Quote(row.ClassifierVersion)},\"extractor\":{Quote(row.ExtractorVersion)},\"template\":{(template is null ? "null" : Quote(template.Id + "@" + template.Version.ToString(CultureInfo.InvariantCulture)))}}}"
        );
        return new AddResult(store.Document(id)!, false);
    }

    private DocumentTemplate? MatchTemplate(Fingerprint fingerprint)
    {
        var templates = store.Templates();
        if (templates.Count == 0)
        {
            return null;
        }

        var weights = new WordWeights([
            .. store.Documents().Select(d => Fingerprint.Decode(d.Fingerprint)),
            fingerprint,
        ]);
        return templates
            .Select(t =>
                (
                    T: t,
                    S: Fingerprints.Similarity(
                        fingerprint,
                        Fingerprint.Decode(t.Fingerprint),
                        weights
                    )
                )
            )
            .Where(x => x.S >= TemplateThreshold)
            .OrderByDescending(x => x.S)
            .ThenBy(x => x.T.Id, StringComparer.Ordinal)
            .Select(x => x.T)
            .FirstOrDefault();
    }

    private double Risk(DocumentClassification c, DocumentExtraction e, ConstraintReport checks)
    {
        var fields = JsonSerializer.SerializeToNode(checks.Fields, Json.Compact)!.AsObject();
        var unresolved = fields.Any(kv =>
            kv.Value is JsonObject o
            && (string?)o["state"] is FieldStates.Ambiguous or FieldStates.Illegible
        );
        var present = e.Scores.Where(kv =>
            fields[kv.Key] is JsonObject o && (string?)o["state"] == FieldStates.Present
        );
        var classSet = calibration?.Head("class", 0.1)?.Set(c.ClassHead.Scores).Count ?? 1;
        return ReviewPriority.Risk(
            present.Select(kv => calibration?.Fields.Apply(kv.Value) ?? kv.Value),
            checks.Checks.Any(x => x.Status == CheckStatus.Violated) || unresolved,
            c.OutOfScope.IsOutOfScope,
            classSet
        );
    }

    /// <summary>
    /// The value above which a present header value may skip review (DESIGN.md §7.9.2), or
    /// null without a matching calibration.
    /// </summary>
    public double? AcceptThreshold => calibration?.AcceptThreshold;

    /// <summary>
    /// The confidence of each present header value of a stored document, by field: the
    /// calibrated probability that the value is right, or the raw tagger score without a
    /// calibration. Values the user typed have none.
    /// </summary>
    public FieldConfidences FieldConfidence(DocumentRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var extraction = JsonSerializer.Deserialize<DocumentExtraction>(
            row.ExtractionJson,
            Json.Compact
        );
        var values = (extraction?.Scores ?? new Dictionary<string, double>())
            .Where(kv => Tags.IsHeader(kv.Key))
            .ToDictionary(
                kv => kv.Key,
                kv => calibration?.Fields.Apply(kv.Value) ?? kv.Value,
                StringComparer.Ordinal
            );
        return new FieldConfidences(values, calibration is not null);
    }

    /// <summary>Writes (or renames) the named copy and returns its relative path.</summary>
    private string Name(DocumentRow row, string? previous)
    {
        var name = FileNaming.For(
            row.Fields,
            row.Direction,
            row.Class,
            Path.GetExtension(row.StoredPath)
        );
        if (previous is not null && Path.GetFileName(previous) == name)
        {
            return previous;
        }

        var named = Path.Combine(store.Root, "named");
        name = FileNaming.Unique(name, n => File.Exists(Path.Combine(named, n)));
        var target = "named/" + name;
        if (previous is not null && File.Exists(store.FullPath(previous)))
        {
            File.Move(store.FullPath(previous), store.FullPath(target));
        }
        else
        {
            File.Copy(store.FullPath(row.StoredPath), store.FullPath(target));
        }

        return target;
    }

    /// <summary>
    /// Applies corrections to header fields and, when <paramref name="lines"/> is given, to
    /// the line items (the whole new table, D43), marks the document reviewed, learns or
    /// updates its template and renames its named copy. Every change goes to the audit log;
    /// the extraction stays as read. A line that cannot be saved (see
    /// <see cref="LineItemError"/>) throws an <see cref="ArgumentException"/> and changes
    /// nothing. <paramref name="businessShare"/>, when given, sets the share of business use
    /// of an expense used privately too (D48): empty clears it, else a whole percentage from
    /// 0 to 100; anything else, or a share on a document that is not an expense, throws.
    /// </summary>
    public DocumentRow Correct(
        long id,
        IReadOnlyList<(string Field, string Text)> changes,
        IReadOnlyList<LineItemInput>? lines = null,
        string? businessShare = null
    )
    {
        var row = store.Document(id) ?? throw new ArgumentException($"No document {id}.");
        var share = row.BusinessShare;
        var shareDetail = "";
        if (businessShare is not null)
        {
            var input = BusinessShares.Parse(businessShare);
            if (!input.Valid)
            {
                throw new ArgumentException(
                    $"business share: \"{businessShare}\" is not a whole percentage from 0 to 100."
                );
            }

            if (input.Percent is not null && row.Direction != "expense")
            {
                throw new ArgumentException("A business share applies to expenses only.");
            }

            if (input.Percent != row.BusinessShare)
            {
                share = input.Percent;
                static string J(int? p) =>
                    p is { } x ? x.ToString(CultureInfo.InvariantCulture) : "null";
                shareDetail =
                    $",\"business_share\":{{\"before\":{J(row.BusinessShare)},\"after\":{J(share)}}}";
            }
        }

        var doc = JsonSerializer.Deserialize<IngestedDocument>(row.IngestedJson, Json.Compact)!;
        var cls = row.Class == "unknown" ? "invoice" : row.Class;
        var stored = JsonSerializer.Deserialize<DocumentClassification>(
            row.ClassificationJson,
            Json.Compact
        );
        var graph = GraphBuilder.Build(doc, _profile, cls, stored?.Subtype.Value);
        var fields = row.Fields;
        var details = new List<string>();
        foreach (var (field, text) in changes)
        {
            var before = JsonSerializer
                .SerializeToNode(fields, Json.Compact)![field]
                ?.ToJsonString()
                ?? "null";
            (fields, var located) = Corrections.Apply(fields, graph, field, text);
            var after = JsonSerializer.SerializeToNode(fields, Json.Compact)![
                field
            ]!.ToJsonString();
            details.Add(
                $"{{\"field\":{Quote(field)},\"before\":{before},\"after\":{after},\"located\":{(located ? "true" : "false")}}}"
            );
        }

        var linePurposes = row.LinePurposesJson;
        var lineDetail = "";
        if (lines is not null)
        {
            var result = LineItemCorrections.Apply(fields, row.LinePurposes, lines, graph);
            if (result.Errors.Count > 0)
            {
                throw new ArgumentException(
                    string.Join("; ", result.Errors.Select(e => e.Message)) + "."
                );
            }

            fields = result.Fields;
            linePurposes = JsonSerializer.Serialize(result.Purposes, Json.Compact);
            lineDetail =
                $",\"lines\":[{string.Join(",", result.Changes)}],\"line_warnings\":[{string.Join(",", result.Warnings.Select(w => Quote(w.Message)))}]";
        }

        var existing = row.TemplateId is null
            ? null
            : store.Templates().FirstOrDefault(t => t.Id == row.TemplateId);
        var template = TemplateLearner.Learn(
            graph,
            fields,
            row.Sha256,
            Fingerprint.Decode(row.Fingerprint),
            existing,
            modelErrors: changes.Select(c => c.Field)
        );
        store.SaveTemplate(template);
        var updated = row with
        {
            FieldsJson = Text(fields),
            LinePurposesJson = linePurposes,
            BusinessShare = share,
            Reviewed = true,
            TemplateId = template.Id,
            Risk = 0,
        };
        updated = updated with { NamedPath = Name(updated, row.NamedPath) };
        store.Update(
            updated,
            "corrected",
            $"{{\"changes\":[{string.Join(",", details)}]{lineDetail}{shareDetail},\"template\":{Quote(template.Id + "@" + template.Version.ToString(CultureInfo.InvariantCulture))}}}"
        );
        return store.Document(id)!;
    }

    /// <summary>The classes a document can have, as stored (<c>unknown</c> = out of scope).</summary>
    public static readonly IReadOnlyList<string> Classes =
    [
        "invoice",
        "receipt",
        "bank_statement",
        "contract",
        "royalty_statement",
        "insurance",
        "administrative",
        "unknown",
    ];

    /// <summary>
    /// Sets the class of a stored document, the user's decision during review (for example
    /// for a document the classifier flagged as out of scope), and extracts its fields again
    /// for that class. With the classifier's own best class, its subtype and direction are
    /// kept; with another class the direction is the one every subtype of the class has
    /// (unknown for invoices, which need the subtype). The document stays unreviewed; the
    /// change goes to the audit log.
    /// </summary>
    public DocumentRow SetClass(long id, string cls)
    {
        if (!Classes.Contains(cls))
        {
            throw new ArgumentException($"{cls} is not a document class.");
        }

        var row = store.Document(id) ?? throw new ArgumentException($"No document {id}.");
        if (row.Class == cls)
        {
            return row;
        }

        var c = JsonSerializer.Deserialize<DocumentClassification>(
            row.ClassificationJson,
            Json.Compact
        )!;
        var guessed = c.FromEInvoice ? "invoice" : c.ClassHead.Value;
        var updated = row with { Class = cls };
        if (cls != "unknown")
        {
            var doc = JsonSerializer.Deserialize<IngestedDocument>(row.IngestedJson, Json.Compact)!;
            var same = cls == guessed;
            var extraction = _extractor.Extract(
                doc,
                cls,
                _profile,
                subtype: same ? c.Subtype.Value : null
            );
            var checks = ConstraintChecker.Check(extraction);
            var inScope = c with { OutOfScope = c.OutOfScope with { IsOutOfScope = false } };
            updated = updated with
            {
                Direction = same
                    ? c.Direction.Value
                    : cls switch
                    {
                        "receipt" or "insurance" or "administrative" => "expense",
                        "royalty_statement" or "contract" => "income",
                        "bank_statement" => "neutral",
                        _ => DocumentClassifier.Unknown,
                    },
                ExtractionJson = Text(extraction),
                ConstraintsJson = Text(checks),
                FieldsJson = Text(checks.Fields),
                Risk = Risk(inScope, extraction, checks),
                TemplateId = null,
                // The lines were read again: corrections of the old ones no longer apply.
                LinePurposesJson = null,
            };
        }

        updated = updated with { NamedPath = Name(updated, row.NamedPath) };
        store.Update(
            updated,
            "class_changed",
            $"{{\"before\":{Quote(row.Class)},\"after\":{Quote(cls)}}}"
        );
        return store.Document(id)!;
    }

    /// <summary>Confirms a document without changes (it still teaches its template).</summary>
    public DocumentRow Confirm(long id) => Correct(id, []);

    /// <summary>
    /// Saves the user profile (D44): checks it (an error throws an
    /// <see cref="ArgumentException"/> and changes nothing), writes <c>profile.json</c>
    /// (normalized, by renaming a temporary file over the old one), audits
    /// <c>profile_saved</c> with the profile before and after, and uses the new profile from
    /// now on. Then every unreviewed document is classified again with it; where the
    /// classifier keeps the stored class but decides another subtype, direction or set of
    /// review reasons, the new classification is stored (fields stay as they are), the risk
    /// and the named copy follow, and the change is audited as <c>profile_applied</c>.
    /// Reviewed documents, and documents whose class the classifier would no longer choose
    /// (out of scope, or set by the user), are never changed.
    /// </summary>
    public ProfileSaveResult SaveProfile(UserProfile input)
    {
        var check = ProfileEditing.Check(input);
        if (check.Errors.Count > 0)
        {
            throw new ArgumentException(
                string.Join("; ", check.Errors.Select(e => e.Message)) + "."
            );
        }

        // Compact JSON: one line in the audit log.
        static string Compact(UserProfile p) => JsonSerializer.Serialize(p, Json.Compact);
        var before = _profile is null ? "null" : Compact(_profile);
        ProfileEditing.Write(store.Root, check.Profile);
        _profile = check.Profile;
        store.Audit(
            null,
            "profile_saved",
            $"{{\"before\":{before},\"after\":{Compact(check.Profile)},\"warnings\":[{string.Join(",", check.Warnings.Select(w => Quote(w.Message)))}]}}"
        );

        var redecided = new List<long>();
        foreach (var row in store.Documents().Where(d => !d.Reviewed && d.Class != "unknown"))
        {
            var doc = JsonSerializer.Deserialize<IngestedDocument>(row.IngestedJson, Json.Compact)!;
            var c = _classifier.Classify(doc, _profile);
            var cls = c.FromEInvoice ? "invoice" : c.ClassHead.Value;
            var old = JsonSerializer.Deserialize<DocumentClassification>(
                row.ClassificationJson,
                Json.Compact
            )!;
            if (
                cls != row.Class
                || c.OutOfScope.IsOutOfScope
                || (
                    c.Subtype.Value == old.Subtype.Value
                    && c.Direction.Value == row.Direction
                    && c.Review.SequenceEqual(old.Review, StringComparer.Ordinal)
                )
            )
            {
                continue;
            }

            var extraction = JsonSerializer.Deserialize<DocumentExtraction>(
                row.ExtractionJson,
                Json.Compact
            )!;
            var checks = JsonSerializer.Deserialize<ConstraintReport>(
                row.ConstraintsJson,
                Json.Compact
            )!;
            var updated = row with
            {
                ClassificationJson = Text(c),
                ClassifierVersion = classifierModel.Spec.ModelVersion,
                Direction = c.Direction.Value,
                Risk = Risk(c, extraction, checks),
            };
            updated = updated with { NamedPath = Name(updated, row.NamedPath) };
            store.Update(
                updated,
                "profile_applied",
                $"{{\"before\":{{\"subtype\":{Quote(old.Subtype.Value)},\"direction\":{Quote(row.Direction)}}},\"after\":{{\"subtype\":{Quote(c.Subtype.Value)},\"direction\":{Quote(c.Direction.Value)}}}}}"
            );
            redecided.Add(row.Id);
        }

        return new ProfileSaveResult(check.Profile, check.Warnings, redecided);
    }

    public static readonly IReadOnlyList<string> ExportHeader =
    [
        "id",
        "date",
        "kind",
        "class",
        "party",
        "number",
        "net",
        "vat",
        "gross",
        "currency",
        "file",
        "reviewed",
        "risk",
    ];

    public IEnumerable<IReadOnlyList<object?>> ExportRows()
    {
        foreach (var d in store.Documents())
        {
            var f = d.Fields;
            static decimal? M(FieldValue<Money> v) =>
                v is FieldValue<Money>.Present p ? p.Value.ToDecimal() : null;
            var currency = new[] { f.GrossTotal, f.NetTotal, f.VatTotal }
                .OfType<FieldValue<Money>.Present>()
                .FirstOrDefault()
                ?.Value.Currency.Code;
            yield return
            [
                d.Id.ToString(CultureInfo.InvariantCulture),
                f.DocumentDate is FieldValue<DateOnly>.Present dt
                    ? dt.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : null,
                FileNaming.Kind(d.Direction, d.Class),
                d.Class,
                d.Direction == "income"
                    ? (f.RecipientName as FieldValue<string>.Present)?.Value
                    : (f.IssuerName as FieldValue<string>.Present)?.Value,
                (f.DocumentNumber as FieldValue<string>.Present)?.Value,
                M(f.NetTotal),
                M(f.VatTotal),
                M(f.GrossTotal),
                currency,
                d.NamedPath,
                d.Reviewed,
                Math.Round(d.Risk, 3),
            ];
        }
    }

    public void Export(string path)
    {
        if (path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            File.WriteAllBytes(path, Exporter.Xlsx(ExportHeader, ExportRows()));
        }
        else
        {
            File.WriteAllText(
                path,
                Exporter.Csv(ExportHeader, ExportRows()),
                new UTF8Encoding(true)
            );
        }

        store.Audit(null, "exported", $"{{\"file\":{Quote(Path.GetFileName(path))}}}");
    }
}
