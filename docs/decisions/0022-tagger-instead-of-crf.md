# D22: A LightGBM word tagger replaces the CRF baseline; rows are rebuilt from geometry

**Context.** DESIGN.md §7.2 planned a CRF baseline for extraction before the graph
network. No CRF library in our stack exports to ONNX or to plain weights that C# could
score, and a linear chain over reading order fits two-dimensional layouts poorly: on
corpus-v1 the ingestion's reading order (XY-cut) puts a label column and its value column
in different blocks, so "the next word" after "Datum" is often another label.

**Decision.** The baseline M1 is a LightGBM classifier per word over C#-computed features
of the word and its four neighbours (left, right, above, below) plus the keyword group of
the nearest label to the left and above; it exports to ONNX like the Phase 3 fusion.
"Left" and "right" use visual rows rebuilt from the word boxes after removing the page's
skew (median baseline angle), not the ingestion lines.

**Consequences.** M1 and the graph network share the same features and the same decoder,
so the comparison between them measures message passing only. A CRF can still be added
later if a C# scorer for its weights is written. Reversible.
