# D18: Visibility from parameters, not pixels

**Context.** Degraded tokens are labelled visible, partially clipped, clipped or
degraded (illegible). Measuring legibility from pixels would tie the labels to Skia's
blur, resampling and JPEG output, which may differ between platforms and versions, and
the JSON must be identical on all three systems.

**Decision.** Clipping comes from the transformed quad against the page. Legibility is a
score from the token's height in pixels after scaling and resampling, the blur, the
contrast (fade, illumination, shadow), strong JPEG compression and noise
(`Degrader.TokenVisibility`). It is tuned so that the severe tier leaves about a fifth
to a third of the tokens illegible (20 % in corpus-v1) and the medium tier none.

**Consequences.** Labels are reproducible everywhere. The score is a model, not a
measurement: an OCR benchmark in Phase 2 should check it against real recognition
rates and recalibrate. Reversible.
