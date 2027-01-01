using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace MusicianTax.Schema;

/// <summary>Exports JSON Schemas of the top-level records (checked in under <c>schemas/</c>).</summary>
public static class SchemaExport
{
    /// <summary>The exported top-level records and their file names.</summary>
    public static IReadOnlyList<(string FileName, Type Type)> TopLevel { get; } =
    [
        ("party.schema.json", typeof(Party)),
        ("transaction.schema.json", typeof(EconomicTransaction)),
        ("payment.schema.json", typeof(PaymentEvent)),
        ("document.schema.json", typeof(DocumentRecord)),
        ("annotation.schema.json", typeof(DocumentAnnotation)),
        ("dataset.schema.json", typeof(DatasetManifest)),
        ("split.schema.json", typeof(SplitRecord)),
        ("ingestion.schema.json", typeof(IngestedDocument)),
        ("profile.schema.json", typeof(UserProfile)),
        ("classification.schema.json", typeof(DocumentClassification)),
        ("extraction.schema.json", typeof(DocumentExtraction)),
        ("constraints.schema.json", typeof(ConstraintReport)),
        ("template.schema.json", typeof(DocumentTemplate)),
        ("tax-mapping.schema.json", typeof(TaxMapping)),
        ("tax-draft.schema.json", typeof(TaxDraft)),
        ("exchange-rates.schema.json", typeof(ExchangeRateSet)),
    ];

    /// <summary>Export the schema of <paramref name="type"/> as indented JSON text (LF, trailing newline).</summary>
    public static string Export(Type type)
    {
        var exporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = Transform,
        };
        var node = Json.Indented.GetJsonSchemaAsNode(type, exporterOptions);
        if (node is JsonObject obj)
        {
            obj.Insert(0, "$schema", "https://json-schema.org/draft/2020-12/schema");
            obj.Insert(1, "title", type.Name);
        }

        return node.ToJsonString(Json.Indented) + "\n";
    }

    private static JsonNode Transform(JsonSchemaExporterContext context, JsonNode schema)
    {
        var type = context.TypeInfo.Type;
        if (type == typeof(Currency))
        {
            return new JsonObject
            {
                ["type"] = "string",
                ["enum"] = new JsonArray([.. Currency.All.Select(c => (JsonNode)c.Code)]),
            };
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(FieldValue<>))
        {
            // The converter is hand-written, so describe it by hand.
            var valueSchema = Json.Indented.GetJsonSchemaAsNode(
                type.GetGenericArguments()[0],
                new JsonSchemaExporterOptions
                {
                    TreatNullObliviousAsNonNullable = true,
                    TransformSchemaNode = Transform,
                }
            );
            var evidence = Json.Indented.GetJsonSchemaAsNode(
                typeof(List<EvidenceRef>),
                new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true }
            );
            JsonObject Case(string state, JsonObject props, params string[] required)
            {
                props.Insert(0, "state", new JsonObject { ["const"] = state });
                return new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = props,
                    ["required"] = new JsonArray([
                        .. new[] { "state" }.Concat(required).Select(r => (JsonNode)r),
                    ]),
                    ["additionalProperties"] = false,
                };
            }

            return new JsonObject
            {
                ["oneOf"] = new JsonArray(
                    Case(
                        FieldStates.Present,
                        new JsonObject
                        {
                            ["value"] = valueSchema,
                            ["visible_text"] = new JsonObject { ["type"] = "string" },
                            ["evidence"] = evidence.DeepClone(),
                        },
                        "value",
                        "visible_text",
                        "evidence"
                    ),
                    Case(FieldStates.Absent, []),
                    Case(
                        FieldStates.Illegible,
                        new JsonObject
                        {
                            ["evidence"] = evidence.DeepClone(),
                            ["reason"] = Json.Indented.GetJsonSchemaAsNode(typeof(Visibility)),
                        },
                        "evidence",
                        "reason"
                    ),
                    Case(
                        FieldStates.Ambiguous,
                        new JsonObject
                        {
                            ["candidates"] = new JsonObject
                            {
                                ["type"] = "array",
                                ["items"] = new JsonObject
                                {
                                    ["type"] = "object",
                                    ["properties"] = new JsonObject
                                    {
                                        ["value"] = valueSchema.DeepClone(),
                                        ["visible_text"] = new JsonObject { ["type"] = "string" },
                                        ["evidence"] = evidence.DeepClone(),
                                    },
                                    ["required"] = new JsonArray(
                                        "value",
                                        "visible_text",
                                        "evidence"
                                    ),
                                },
                            },
                        },
                        "candidates"
                    ),
                    Case(FieldStates.NotApplicable, [])
                ),
            };
        }

        return schema;
    }
}
