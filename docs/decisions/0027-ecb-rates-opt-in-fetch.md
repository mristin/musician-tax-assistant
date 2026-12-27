# D27: Exchange rates come from the ECB, fetched only on an explicit command

**Context.** Foreign-currency documents (4 % of a musician's paperwork, see
docs/research/german-musician-paperwork.md) were left out of the tax draft. Converting them
needs the day's rate. Until now no code in `src/` touched the network (DESIGN.md §2,
check_offline.py).

**Decision.** `mtax fx fetch` downloads the ECB euro foreign exchange reference rates
(eurofxref-daily.xml, -hist-90d.xml or -hist.zip) and merges them into a local JSON cache
(`ExchangeRateSet`). It is the only network access in the product. It runs only when the user
types the command. No cookies, a generic user agent, and no data about the user is sent.
`MusicianTax.ExchangeRates/EcbClient.cs` is the one file that check_offline.py allows to use
an HTTP client and the wall clock. Everything else reads the cache (`tax draft --rates`). A
document paid from the euro account is converted by its booked euro amount first. Only
otherwise is it converted with the ECB rate of the document date, falling back to the last
fixing within 7 days. A document with neither is excluded, and the reason names the command.
Synthetic datasets carry fictional rates (`exchange_rates.json`, source marked synthetic).

**Consequences.** Offline by default; the draft says which conversion it used per document.
Two limits:
- ECB reference rates are not the monthly BMF rates that §16 Abs. 6 UStG prescribes for VAT
  in foreign currency. The difference is usually below 1 %, and the draft stays a draft.
- The bank's booked amount includes its fees.

Reversible: the cache format does not depend on the source.
