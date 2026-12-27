# D21: Words only the generator prints are removed before features

**Context.** Every synthetic page carries "MUSTER · SYNTHETISCH". Some classes also carry
generator-specific words: the fictional royalty societies, social-insurance offices and
tax offices are named "… (fiktiv)", and the administrative letters end with "Dieses
Schreiben ist ein synthetisches Muster ohne Rechtswirkung". A text model trained on
corpus-v1 would use them as shortcuts to the class; real documents never have them.

**Decision.** `TextNormalizer` drops the marker (also as OCR reads it: joined or with a
misread separator), the word "fiktiv" and the phrase "synthetisches Muster ohne
Rechtswirkung" before any feature is computed, at training and at run time alike.

**Consequences.** The classifier cannot learn these shortcuts. Any further words the
generator adds only for fiction must be added to this list; the vocabulary
(`vocabulary.json`) can be searched for them after each export. Reversible.
