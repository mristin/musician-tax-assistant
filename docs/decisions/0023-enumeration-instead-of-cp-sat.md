# D23: The constraint checks choose readings by exact enumeration, not with CP-SAT

**Context.** DESIGN.md §7.2 planned CP-SAT (OR-Tools) over integer minor units for
Phase 5, if its macOS natives could be verified, and otherwise a small custom solver.
The natives cannot be verified offline. The problem itself is tiny: at most nine header
amounts and dates, each with the extracted value and up to three other readings.

**Decision.** `ConstraintChecker` enumerates every combination of the readings (at most
4096) and keeps those that satisfy every check that was checkable before. A reading
replaces the extracted value only if exactly one combination of distinct values remains
and it fixes a violated check or settles an ambiguous field. The checks themselves are
plain integer arithmetic with tolerances that admit the rounding policies of §5.2.

**Consequences.** No native dependency, exact and deterministic. Line items and
statement lines are checked but not re-read (the search covers header fields only);
extending the search to table cells would need a real solver. Reversible.
