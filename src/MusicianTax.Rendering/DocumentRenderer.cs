using MusicianTax.Rendering.Families;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.Rendering;

/// <summary>A clean, rendered document: layout, annotation and native PDF.</summary>
public sealed record RenderedDocument(
    DocumentSpec Spec,
    Layout Layout,
    DocumentAnnotation Annotation,
    byte[] Pdf
);

/// <summary>Composes, annotates and renders clean documents.</summary>
public sealed class DocumentRenderer
{
    private readonly FontRegistry _fonts;
    private readonly SkiaRenderer _skia;
    private readonly ulong _seed;

    public DocumentRenderer(FontRegistry fonts, ulong seed)
    {
        _fonts = fonts;
        _skia = new SkiaRenderer(fonts);
        _seed = seed;
    }

    public SkiaRenderer Skia => _skia;

    public FontRegistry Fonts => _fonts;

    /// <summary>Compose the layout of a document (including the synthetic marker).</summary>
    public Layout Compose(DocumentSpec spec)
    {
        var rng = Rng.For(_seed, $"render/{spec.Id}");
        var family = FamilyRegistry.Get(spec.Family);
        if (family.Class != spec.Class)
        {
            throw new InvalidOperationException(
                $"Family {family.Name} cannot render class {spec.Class}."
            );
        }

        var layout = family.Compose(new RenderContext(spec, _fonts, rng.Child("layout")));
        return Composer.WithSyntheticMarker(layout, _fonts, rng.Child("marker"));
    }

    /// <summary>Render a clean native document.</summary>
    public RenderedDocument Render(DocumentSpec spec)
    {
        var layout = Compose(spec);
        var tokens = AnnotationBuilder.Tokens(layout, _fonts, spec.Id);
        var pages = layout
            .Pages.Select(
                (p, i) =>
                    new PageAnnotation
                    {
                        Index = i + 1,
                        WidthPt = Math.Round(p.Width, 3),
                        HeightPt = Math.Round(p.Height, 3),
                        Kind = PageKind.Native,
                    }
            )
            .ToList();
        var hard = layout
            .HardCases.Concat(spec.HardCases.Where(h => h == "ambiguous_date"))
            .Distinct()
            .ToList();
        var annotation = AnnotationBuilder.Build(spec, spec.Id, pages, tokens, hard);
        var pdf = _skia.RenderNativePdf(layout, Title(spec));
        return new RenderedDocument(spec, layout, annotation, pdf);
    }

    public static string Title(DocumentSpec spec) =>
        $"{spec.Class} {spec.Id} (MUSTER · SYNTHETISCH)";
}
