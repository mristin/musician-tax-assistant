# D24: Templates are found with IDF-weighted word sets and single linkage, not MinHash and HDBSCAN

**Context.** DESIGN.md §7.2 named layout fingerprints, MinHash, perceptual hashes and
HDBSCAN for Phase 6. On `validation`, a 64-hash MinHash of page-1 words (with row bands)
plus a layout hash reached a B-cubed F1 of 80.4 against issuer × family. Unweighted
Jaccard is dominated by content words (customer names, items) that differ between any
two documents; MinHash only estimates that same unweighted Jaccard.

**Decision.** A fingerprint is the set of hashed page-1 words that contain letters and no
digits, plus a 64-bit difference hash of the word layout. Similarity is 0.8 × the
Jaccard of the word sets, weighted by log(N/df) with words seen in one document weighted
0, plus 0.2 × the agreement of the layout bits. Clusters are single-linkage components at
a threshold. The weights, the 0.8 and the threshold (0.55) were chosen on `validation`
(B-cubed F1 89.1). Document frequencies come from the documents being clustered: in the
application, the user's own store.

**Consequences.** Clustering is O(n²) in pairs, fine for a personal archive (thousands of
documents); a larger store would need blocking (for example MinHash LSH over the same word
sets). HDBSCAN can replace single linkage later without changing fingerprints. Reversible.
