# Tax reporting for freelance musicians in Germany (tax years 2025 and 2026)

Research status: 26 December 2026. Written as the domain reference for the
*musician-tax-assistant*, an offline bookkeeping helper.

> **Disclaimer: this is not tax advice.** This document collects publicly
> available information to guide software design. It may be incomplete,
> out of date or wrong for an individual case. Tax law changes often, and
> courts and tax offices may read it differently. The software built on it
> must never present its output as tax advice. It must not file anything on
> the user's behalf, and it must recommend that users check drafts with a
> *Steuerberater* (licensed tax adviser) or their *Finanzamt* (tax office).

## How to read this document

Each statement carries a marker:

| Marker | Meaning |
|---|---|
| **[V]** | Verified against an official primary source: statute text on gesetze-im-internet.de, an official form, or a federal or state authority. The URL is given. |
| **[S]** | Taken from a secondary source: chambers (IHK/DIHK), professional publishers (Haufe, NWB, IWW), tax-adviser or software-vendor blogs, associations. Checked only as far as that source goes. |
| **[U]** | Unverified: general knowledge or an inference that this research could not confirm from a source. It must be checked before the software relies on it. |

German legal terms stay in German, with a short English gloss the first
time they appear. Unless stated otherwise, "2025" and "2026" refer to the
*Veranlagungszeitraum* (VZ, assessment/tax year) or calendar year.

---

## 1. Freiberufler vs. Gewerbe

### 1.1 Legal basis

- *Einkünfte aus selbständiger Arbeit* (income from self-employment) under § 18 Abs. 1 Nr. 1 EStG include the independently performed "künstlerische, schriftstellerische, unterrichtende oder erzieherische Tätigkeit" (artistic, writing, teaching or educational activity). **[V]** https://www.gesetze-im-internet.de/estg/__18.html
  - So performing and composing musicians (artistic) and instrument or voice teachers (teaching) are normally *Freiberufler* (members of a liberal profession).
- Anything that is not freiberuflich but is carried on independently, sustainably and for profit is a *Gewerbebetrieb* (trade or business) under § 15 EStG. Its income is *Einkünfte aus Gewerbebetrieb* and goes on Anlage G. **[U]** (standard doctrine; § 15 text not re-fetched)

### 1.2 Typical classifications for musicians

| Activity | Typical classification | Notes / sources |
|---|---|---|
| Performing musician (soloist, band member, orchestral substitute, session player) | Freiberuflich (künstlerisch) | § 18 EStG **[V]**. Artistic quality ("eigenschöpferisch", self-creative) is needed, but it is normally assumed for performing musicians **[U]**. |
| Composer, arranger, songwriter | Freiberuflich (künstlerisch) | § 18 EStG **[V]** |
| Music teacher (private lessons, teaching at a music school as a freelancer) | Freiberuflich (unterrichtend) | § 18 EStG **[V]**. Social-security status at music schools is a separate question (see §1.5). |
| DJ | Disputed: artistic DJs can be freiberuflich; "playing records" is gewerblich | FG Düsseldorf 12.08.2021, 11 K 2430/18 treated a DJ as an artist. The tax office had argued the work was mainly technical. **[S]** https://www.iww.de/pfb/steuern-und-recht-aktuell/einkommensteuer-dj-ist-kuenstler-wenn-ein-plattenteller-den-unterschied-macht-f142985 , https://www.steuertipps.de/selbststaendigkeit/einnahmen-ueberschuss-rechnung/dj-gewerbetreibender-oder-kuenstler |
| Tonstudio (renting studio time, recording and mixing for third parties) | Often gewerblich unless the person's own artistic output dominates | **[U]**. No authoritative source was found in this research. |
| Selling merchandise (T-shirts, CDs, vinyl bought in or produced for sale) | Generally gewerblich (trading) | **[U]**. No authoritative source was found. Treat as a separate activity (see Abfärbung below). |
| Event organising / booking agency (organising concerts with other artists, ticketing at own risk) | Generally gewerblich | **[U]** |
| Band as GbR (*Gesellschaft bürgerlichen Rechts*, civil-law partnership) | Freiberuflich *only if* every partner is freiberuflich and there are no non-trivial commercial activities | Abfärbung, see below **[S]** |
| Equipment rental (PA, backline) to third parties | Gewerblich | **[U]** |

### 1.3 Abfärbung (contagion) for partnerships

- For a partnership (e.g. a band GbR), § 15 Abs. 3 Nr. 1 EStG makes *all*
  income commercial if the partnership also carries on a commercial activity.
- The BFH (*Bundesfinanzhof*, federal tax court) set a de-minimis threshold
  in BFH 27.08.2014, VIII R 16/11. No contagion occurs if commercial net
  revenue is at most **3 % of total net revenue and at most €24,500** a year.
  **[S]** https://www.iww.de/pfb/steuergestaltung/abfaerbung-bfh-setzt-bagatellgrenze-fuer-die-abfaerbung-von-geringfuegigen-gewerblichen-einkuenften-fest-f84018 ,
  https://www.existenzgruendungsportal.de/SharedDocs/Expertenforum_Unterseiten/Freie-Berufe/Gemischte-Taetigkeiten/inhalt.html
- For an *individual* (Einzelunternehmer, sole trader) there is no Abfärbung.
  A musician can run a freiberufliche activity and a separate Gewerbe (e.g.
  merch) side by side. Separate records are needed, and the two activities
  go on separate Anlagen (S and G). **[S]** (existenzgruendungsportal.de, above)

### 1.4 Consequences of being gewerblich

| Consequence | Freiberufler | Gewerbetreibender |
|---|---|---|
| *Gewerbeanmeldung* (trade registration at the municipality) | No | Yes **[U]** |
| IHK membership (chamber of commerce; compulsory, fees) | No | Yes **[U]** |
| *Gewerbesteuer* (municipal trade tax) | No | Yes, above the €24,500 Freibetrag (allowance), see §12 |
| *Buchführungspflicht* (double-entry bookkeeping and balance sheet) under § 141 AO | Never (§ 141 AO does not apply to Freiberufler) **[S]** | Only above **€800,000 turnover or €80,000 profit**, and only after the Finanzamt notifies the taxpayer **[S]** https://www.ihk.de/koblenz/unternehmensservice/recht/steuerrecht/ertragssteuern/buchfuehrungspflichten-7211152 , § 141 AO https://www.gesetze-im-internet.de/ao_1977/__141.html |
| Profit determination | EÜR (§ 4 Abs. 3 EStG) | EÜR below the § 141 thresholds, otherwise balance sheet |
| *Ist-Versteuerung* (cash-basis VAT) under § 20 UStG | Allowed *without* turnover limit (§ 20 Satz 1 Nr. 3) **[V]** | Only if prior-year Gesamtumsatz ≤ **€800,000** (§ 20 Satz 1 Nr. 1) **[V]** https://www.gesetze-im-internet.de/ustg_1980/__20.html |
| Income tax form | Anlage S | Anlage G |

### 1.5 Related, non-tax: music-school teachers and social security

- The BSG (*Bundessozialgericht*, federal social court) decided on
  28.06.2022 (B 12 R 3/20 R, the "Herrenberg" judgment) that teachers at
  municipal music schools are usually employees, not self-employed.
- § 127 SGB IV gives a transitional period. The Bundestag extended it on
  5 March 2026 to **31 December 2027**.
- **[V]** Landtag Baden-Württemberg, Drucksache 18/261 (answer of the BW
  Ministry of Finance, 3 August 2026):
  https://www.landtag-bw.de/resource/blob/644176/e67141d877183e0e6424a4e4e2192fc1/18_0261_D.pdf
- Relevance for the software: a music-school contract may produce wage
  income (Anlage N) instead of freelance income.

---

## 2. Registration

- **Notifying the Finanzamt.** Anyone who starts a freiberufliche activity
  must notify the competent Finanzamt (§ 138 Abs. 1 AO). The detailed
  *Fragebogen zur steuerlichen Erfassung* (tax registration questionnaire)
  must be sent electronically in the official data format (§ 138 Abs. 1b AO).
  This must happen **within one month** of starting (§ 138 Abs. 4 AO). On
  request, the Finanzamt can waive electronic submission in hardship cases.
  **[V]** https://www.gesetze-im-internet.de/ao_1977/__138.html
- **Channel.** The questionnaire is submitted through ELSTER (Mein ELSTER,
  form "Fragebogen zur steuerlichen Erfassung"). **[U]** (the ELSTER portal
  was not fetched; see https://www.elster.de)
- **Kleinunternehmer choice.** The questionnaire asks for an estimate of
  turnover for the current and next year, and whether the § 19 UStG
  Kleinunternehmer scheme is chosen. **[U]**
- **Steuernummer.** The Finanzamt then issues a *Steuernummer* (tax number).
  On request it issues a *USt-IdNr.* (VAT identification number, issued by
  the BZSt). The USt-IdNr. is needed for EU B2B services, e.g. performing
  for an organiser in another EU country, or buying services under reverse
  charge. **[U]**
- **Responsible Finanzamt.** For Freiberufler, the *Wohnsitzfinanzamt*
  (tax office for the place of residence) is generally responsible
  (§ 19 AO). For a Gewerbe it is the *Betriebsfinanzamt* (§ 18 AO; relevant
  if the business premises are elsewhere). **[U]** (§§ 18/19 AO not re-fetched)
- **Electronic filing.** The EÜR must be sent electronically using the
  official data record. An ELSTER certificate is required, and registration
  "can take up to two weeks". **[V]** BMF letter of 29 August 2025 on the
  Anlage EÜR 2025 (copy hosted at
  https://www.steuerschroeder.de/blog/wp-content/uploads/2025/09/2025-08-29-anlage-EUER-2025.pdf ;
  original on bundesfinanzministerium.de)

---

## 3. Income tax (Einkommensteuer)

### 3.1 Forms

| Form | When needed | Content relevant to musicians |
|---|---|---|
| *Hauptvordruck* ESt 1 A | Always | Personal data, bank account, Kirchensteuer membership |
| **Anlage S** | Freelance income (§ 18 EStG) | Profit per freiberufliche activity (taken from the Anlage EÜR). Tax-free amounts such as the Übungsleiterpauschale. Secondary freelance activities. Line numbers not verified here **[U]**. Haufe documents "Nebentätigkeiten, Zeilen 57–58" for 2025 **[S]** https://www.haufe.de/id/beitrag/anlage-s-einkuenfte-aus-selbststaendiger-arbeit-2025-51-nebentaetigkeiten-zeilen57-58-HI16887109.html |
| **Anlage G** | Commercial income (§ 15 EStG): merch, studio, DJ if gewerblich | Profit, Gewerbesteuer-Messbetrag for the § 35 EStG credit |
| **Anlage EÜR** | Every self-employed person who determines profit under § 4 Abs. 3 EStG | One per business. See §3.2. |
| *Anlage AVEÜR* | If depreciable assets exist | Register of fixed assets (instruments, PA, computer) with AfA (*Absetzung für Abnutzung*, depreciation) |
| **Anlage Vorsorgeaufwand** | Social-insurance and pension contributions | KSK contributions (own share of pension, health and long-term care insurance), private health insurance, Rürup/basic pension **[U]** (form not fetched) |
| **Anlage AUS** | Foreign income | Income from performances abroad. Foreign taxes withheld, for credit under § 34c EStG or progression under a treaty **[U]** |
| **Anlage N** | Wage income at the same time (orchestra post, employed teaching, *Lohnsteuerkarte* gigs, e.g. theatre "Aushilfe" contracts) | Wages and Werbungskosten (income-related expenses) |
| *Anlage Sonderausgaben*, *Außergewöhnliche Belastungen*, *Kind* | As applicable | Church tax, donations, etc. |

### 3.2 Anlage EÜR: structure and lines (2025 form)

Source: official form for 2025, published by BMF letter IV C 6 - S
2142/00023/010/001 of 29 August 2025 (copy at the steuerschroeder.de URL
above). **[V]** for line labels.

- The **2026 form** was published by BMF letter of (reportedly)
  1 September 2026 **[S]**:
  https://www.ihk.de/hanau/recht/aktuelles/neuer-inhalt09-september/bmf-veroeffentlicht-neue-formulare-7179892 ,
  https://www.handelskammer-hamburg.de/recht-steuern/steuerrecht/steuerticker/bmf-gibt-euer-fuer-2026-bekannt-7160100
- A line-by-line comparison of 2025 and 2026 was **not** done **[U]**. Line
  numbers must be versioned per tax year in the software.

| Line (2025) | Kennzahl | Label (abridged) | Musician examples |
|---|---|---|---|
| 1–11 | – | General data: Steuernummer, Art des Betriebs, Einkunftsart (3 = selbständige Arbeit), etc. | – |
| 12 | 111 | Betriebseinnahmen als umsatzsteuerlicher Kleinunternehmer (§ 19 Abs. 1 UStG) | All fees if Kleinunternehmer |
| 13 | 119 | thereof non-taxable turnover and turnover under § 19 Abs. 2 … | Foreign performances (place of supply abroad) |
| 14 | 104 | Land- und Forstwirte (§ 24 UStG) | n/a |
| 15 | 112 | Umsatzsteuerpflichtige Betriebseinnahmen (net) | Fees at 7 % or 19 % |
| 16 | 103 | Revenue that is VAT-exempt (§ 4 UStG), not taxable, 0 % rate, or reverse charge § 13b | § 4 Nr. 20/21 exempt fees. Fees to EU businesses under reverse charge. |
| 17 | 140 | Vereinnahmte Umsatzsteuer (VAT collected), plus VAT on private withdrawals | VAT on invoices actually received |
| 18 | 141 | VAT refunded by the Finanzamt (mind the 10-day rule, § 11 Abs. 1 Satz 2 EStG) | – |
| 19 | 102 | Sale or withdrawal of fixed assets | Selling an old instrument |
| 20 | 106 | Private car use | – |
| 21 | 108 | Other private withdrawals | – |
| 23 | 159 | Total income | – |
| 27 | 100 | Goods, raw materials | Merch stock, CDs bought for resale |
| 29 | 110 | Bezogene Fremdleistungen (bought-in services) | Paying substitute musicians, sound engineers |
| 30 | 120 | Own staff | – |
| 31–38 | 136/131/130/134/138/132/137/135 | AfA (depreciation), GWG (low-value assets), Sammelposten (asset pool), disposals | Instruments, PA, laptop |
| 39 | 150 | Rent for business premises | Rehearsal room, external studio |
| 41/42 | 151/153 | Other premises costs | – |
| 43 | 280 | Telecommunication (phone, internet) | Business share |
| 44 | 221 | Accommodation and incidental travel costs | Hotels on tour |
| 45 | 281 | Fortbildung (training, without travel) | Masterclasses, workshops |
| 46 | 194 | Legal and tax advice, bookkeeping | Steuerberater |
| 47 | 222 | Rent/leasing of movable assets (not cars) | Backline rental |
| 48 | 225 | Maintenance and repair (not buildings or cars) | Instrument repairs, piano tuning |
| 49 | 223 | Contributions, fees, levies, insurance (not buildings or cars) | Instrument insurance, professional liability, association fees (e.g. DTKV), GEMA membership fee, Künstlersozialabgabe paid **[U]** for the mapping |
| 50 | 228 | Running IT costs | – |
| 51 | 229 | Arbeitsmittel (office supplies, postage, specialist literature) | Sheet music, strings, reeds, cables (non-GWG consumables) **[U]** for the mapping |
| 54 | 224 | Advertising | Website, promo photos, ads |
| 55/56 | 232/234 | Interest | Instrument loan interest |
| 57 | 185 | Vorsteuer paid and deductible | Input VAT (regular taxpayers only) |
| 58 | 186 | VAT paid to the Finanzamt (10-day rule) | USt-VA payments |
| 60 | 183 | Other fully deductible expenses | – |
| 62/63 | 164/174, 165/175 | Gifts, entertainment (split non-deductible/deductible) | – |
| 64 | 171 | Verpflegungsmehraufwendungen (meal allowances) | Per-diems on tour days |
| 65 | 162/172 | Häusliches Arbeitszimmer (home office room) | – |
| 66 | 163 | Tagespauschale for work at home (Homeoffice-Pauschale) | – |
| 67 | 168/177 | Other partly deductible expenses | – |
| 68–73 | 144–147, 142, 176 | Car and travel costs, private-use correction, Entfernungspauschale | Van for gigs |
| 75 | 199 | Total expenses | – |
| 78 | 240 | minus tax-free income under § 3 Nr. 26, 26a, 26b EStG | Übungsleiter/Ehrenamt payments booked as revenue |
| 81 | 243 | plus expenses relating to such tax-free income | – |
| 88/89 | 187/250 | Investitionsabzugsbetrag (§ 7g) | – |
| 92 / 97 | 290 / 219 | Corrected / taxable profit | Goes to Anlage S/G |
| 106/107 | 122/123 | Withdrawals / contributions (mandatory if the § 4 Abs. 4a check applies) | – |

### 3.3 Deadlines

| Tax year | Without adviser (§ 149 Abs. 2 AO: 7 months after year end) | With Steuerberater / Lohnsteuerhilfeverein (§ 149 Abs. 3 AO: end of February of the second following year) |
|---|---|---|
| 2024 (for context) | 31 July 2025 **[S]** | 30 April 2026 (Corona-era transitional extension) **[S]** (finanztip.de, see below) |
| **2025** | **31 July 2026** (Friday) | **1 March 2027**: 28 Feb 2027 is a Sunday, so the deadline moves to Monday under § 108 Abs. 3 AO |
| **2026** | 31 July 2027 is a Saturday, so **2 August 2027** **[U]** (computed) | **29 February 2028** (Tuesday) **[U]** (computed) |

- Sources: § 149 AO **[V]** https://www.gesetze-im-internet.de/ao_1977/__149.html.
  The 2025 dates are confirmed by several secondary sources **[S]**:
  https://www.finanztip.de/steuererklaerung/steuererklaerung-frist/ ,
  https://www.test.de/Steuererklaerung-Frist-Abgabe-5619211-0/
  - Some secondary sources wrongly print "28 Feb 2027"; the weekend rule moves it.
- The Finanzamt can demand earlier filing (*Vorabanforderung*, § 149 Abs. 4 AO). **[U]**
- *Verspätungszuschlag* (late-filing surcharge, § 152 AO): at least €25 per
  month of delay. **[S]** https://www.netzwelt.de/news/256674-31-juni-schluss-steuererklaerung-2025-abgibt-zahlt-mindestens-25-euro-pro-monat-2707.html
- *Bekanntgabefiktion* (deemed date of receipt of a mailed tax assessment):
  the **fourth** day after posting (§ 122 Abs. 2 Nr. 1 AO; was the third
  day before 2025). **[V]** for the current text:
  https://www.gesetze-im-internet.de/ao_1977/__122.html. The date of the
  change is **[U]**.
  - The one-month *Einspruchsfrist* (objection deadline) runs from that day.
    The software should calculate it from the assessment date.

### 3.4 Vorauszahlungen (income tax prepayments)

- Due **10 March, 10 June, 10 September, 10 December** (§ 37 Abs. 1 EStG).
- They are only set if they are at least **€400 a year** and **€100 per
  date** (§ 37 Abs. 5 EStG).
- **[V]** https://www.gesetze-im-internet.de/estg/__37.html
- Software: extract the Vorauszahlungsbescheid (amounts, dates, Kirchensteuer,
  Solidaritätszuschlag) and track the payments.

### 3.5 Tariff parameters (for orientation only)

| Parameter | 2025 | 2026 | Source |
|---|---|---|---|
| Grundfreibetrag (basic allowance), single | €12,096 | €12,348 | **[S]** https://www.finanzamt.nrw.de/steuerinfos/weitere-themen/steuererklaerung/einkommensteuertarif.md (official NRW tax administration page, read via a search summary) |
| 42 % rate starts at | **[U]** | €69,879 (single) | **[S]** finanzamt.nrw.de |
| Entfernungspauschale (home ↔ first place of work) | €0.30/km for km 1–20, €0.38 from km 21 **[U]** | **€0.38 from the first km** | Steueränderungsgesetz 2025, BGBl. I 2025 Nr. 363 **[S]** https://www.bundesregierung.de/breg-de/bundesregierung/bundeskanzleramt/steueraenderungsgesetz-bundesrat-2383684 ; current § 9 Abs. 1 Satz 3 Nr. 4 EStG reads €0.38 per km **[V]** https://www.gesetze-im-internet.de/estg/__9.html |

The software must not compute final tax. These values are only for
plausibility hints.

---

## 4. Umsatzsteuer (VAT)

### 4.1 Kleinunternehmerregelung (§ 19 UStG): new since 1 January 2025

The Jahressteuergesetz 2024 reformed the scheme. **[V]** statute
https://www.gesetze-im-internet.de/ustg_1980/__19.html ; **[S]** IHK summaries.

- **Thresholds.** Gesamtumsatz (total turnover) of at most **€25,000 in
  the previous year** *and* at most **€100,000 in the current year**.
  - Before 2025 the limits were €22,000 for the previous year and €50,000
    for the *expected* current year.
  - Since 2025 the amounts are net figures.
  - **[S]** https://www.ihk.de/ihklw/produkte/beratung-und-service/rechtsthemen/steuerrecht/neue-regelungen-fuer-kleinunternehmer-6498700 ,
    https://www.ihk-muenchen.de/ratgeber/steuern/umsatzsteuer/kleinunternehmerregelung/
- **New mechanism.** Kleinunternehmer turnover is now formally
  *steuerfrei* (VAT-exempt, without input-VAT deduction). Before 2025 the
  tax was simply not collected. **[S]**
- **Mid-year "Fallbeil" (guillotine).** As soon as turnover in the current
  year exceeds €100,000, the turnover that crosses the line and all later
  turnover is taxable (Abschn. 19.2 Abs. 2 UStAE).
  - This differs from the pre-2025 rule, where the switch happened only
    from the next year.
  - **[S]** https://www.iww.de/astw/umsatzsteuer/umsatzsteuerzahler-kleinunternehmer-zum-vorsteuerabzug-beim-uebergang-zur-regelbesteuerung-f170921
- **Founders.** In the first year the €25,000 limit applies to the current
  year (as reported by IHK). **[S]** **[U]** for detail
- **Gesamtumsatz definition.** Turnover is calculated on amounts actually
  received (*vereinnahmte Entgelte*). Certain exempt turnovers are deducted
  (among others § 4 Nr. 11–29, which includes Nr. 20 and Nr. 21). Sales of
  fixed assets are ignored. **[V]** § 19 Abs. 2 UStG
  - Musicians whose fees are exempt under § 4 Nr. 20 or 21 can therefore
    have high revenue and still be Kleinunternehmer.
- **Opting out (*Verzicht*, § 19 Abs. 3).**
  - Declared to the Finanzamt by the end of February of the second
    following year.
  - It binds for at least **five calendar years**.
  - **[V]**
- **Filing.** Since tax year 2024, Kleinunternehmer are in principle exempt
  from VAT return obligations, both Voranmeldung and annual return. They
  must still file when they owe tax themselves, e.g. under § 13b reverse
  charge, or in certain intra-EU cases. **[S]**
  https://www.ihk.de/bodensee-oberschwaben/recht/steuern-und-abgaben/umsatzsteuer/kleinunternehmerregelung-in-der-umsatzsteuer-3968228
- **Invoices.** Kleinunternehmer invoices must contain a note that the
  § 19 UStG exemption applies, and must not show VAT. **[S]** (IHK, above)
  - Simplified invoice content for Kleinunternehmer is regulated in the
    UStDV. Secondary sources cite it as § 34a UStDV; this could not be
    confirmed **[U]**.
  - If VAT is shown anyway, it is owed under § 14c UStG. **[U]**
- **EU small-business scheme.** § 19 Abs. 4 UStG now lets businesses based
  in another EU state use the German scheme, and vice versa (EU-KU
  procedure via the BZSt). **[S]**
- **Administrative guidance.** BMF letter on the new scheme, reported as
  dated 18 March 2025, III C 3 – S 7360/00027/044/105. One source gives
  10 March. **[S]** https://www.steuerschroeder.de/blog/kleinunternehmerregelung-ab-2025-neue-regeln-und-neue-kritik-am-bmf-schreiben/

### 4.2 Tax rates for musicians

Statute **[V]**: https://www.gesetze-im-internet.de/ustg_1980/__12.html

| Supply | Rate | Basis |
|---|---|---|
| General rate | 19 % | § 12 Abs. 1 UStG |
| Admission tickets for concerts and theatre. **Performances by performing artists comparable to concerts or theatre performances** (*Darbietungen ausübender Künstler*) | **7 %** | § 12 Abs. 2 Nr. 7 Buchst. a UStG |
| Granting, transferring and administering rights under copyright law (*Urheberrecht*): licences, GEMA/GVL distributions, composition commissions with transfer of rights | **7 %** | § 12 Abs. 2 Nr. 7 Buchst. c UStG |
| Sheet music and books (goods listed in Anlage 2) | 7 % | § 12 Abs. 2 Nr. 1 + Anlage 2 UStG **[U]** for the exact Anlage 2 item |
| Music lessons (if not exempt), studio services, equipment rental, merch, DJ services without artistic character, travel cost reimbursements charged as part of the fee | 19 % (reimbursements follow the main supply) | § 12 Abs. 1. The "follows the main supply" rule is **[U]** |

Whether a performance is a "Darbietung ausübender Künstler" (7 %) or, for
example, background music or a DJ service (19 %) depends on the case. **[U]**

### 4.3 Exemptions

**§ 4 Nr. 20 UStG: orchestras, chamber ensembles, choirs, theatres** **[V]**
https://www.gesetze-im-internet.de/ustg_1980/__4.html

- Exempt are the supplies of public-law theatres, orchestras, choirs and
  similar bodies.
- *Gleichartige Einrichtungen anderer Unternehmer* (equivalent institutions
  of other businesses) are also exempt **if the competent Landesbehörde
  (state authority) certifies** that they fulfil the same cultural tasks
  (Buchst. a).
- Concerts organised by other businesses are exempt if the performers are
  such institutions (Buchst. b).
- The BFH extends the exemption to individual musicians, e.g. a soloist or
  a freelance musician playing for a certified orchestra, once the
  certificate exists. **[S]** IWW, https://www.iww.de/astw/archiv/--4-ustg--leistungen-des-musikers-gegen-ueber-dem-orchester-koennen-steuerfrei-sein-f49902
- The certificate is a *Grundlagenbescheid* (binding basis decision) for the
  Finanzamt. It can be issued retroactively, and the Finanzamt can request
  it on its own initiative.
  - **[V]** Bezirksregierung Detmold Merkblatt: https://www.bezreg-detmold.nrw.de/system/files/media/document/file/merkblatt_zu_ss_4_nr_20_ustg.pdf
  - **[S]** UStAE 4.20.5
- Exempt turnover gives **no input-VAT deduction** for related costs. **[U]**

**§ 4 Nr. 21 UStG: education** (new version since 1 January 2025, through the Jahressteuergesetz 2024)

- **Buchst. a.** Services of schools and educational institutions that
  directly serve school or educational purposes. One route is that the
  **competent Landesbehörde certifies** that they provide school or
  university teaching, *Ausbildung, Fortbildung* or *berufliche Umschulung*
  (vocational training, further training, retraining) (Doppelbuchst. bb).
- **Buchst. b.** Teaching by self-employed teachers at universities, public
  schools, or institutions that meet Buchst. a. Example: a freelance music
  teacher teaching at a certified music school.
- **Buchst. c (new).** "Schul- und Hochschulunterricht, der von Privatlehrern
  erteilt wird" (school and university teaching given by private teachers).
- **[V]** statute (gesetze-im-internet.de, above). **[V]** BW Ministry of
  Finance in Landtag-Drucksache 18/261 (3 Aug 2026), which also states:
  - The BMF letter of **24 October 2025**, BStBl 2025 I S. 1841, sets
    criteria to distinguish exempt education from non-exempt
    *Freizeitgestaltung* (leisure activities), and private teachers from
    institutions.
  - **Transitional rule:** turnover carried out up to **31 December 2027**
    may still be treated under the law as it stood until 31 December 2024.
  - Certificates issued before 1 January 2025 remain valid until they
    expire or are revoked.
  - The certificate procedure under Buchst. a bb continues.
  - URL: https://www.landtag-bw.de/resource/blob/644176/e67141d877183e0e6424a4e4e2192fc1/18_0261_D.pdf
- Practical consequences for music teachers:
  - Hobby lessons for adults may count as Freizeitgestaltung and be taxable
    from 2028 at the latest, unless the transitional rule or an exemption
    applies. **[U]** (inference from the above)
  - Lessons preparing for a music degree or a profession, or school-like
    lessons, are more likely exempt. **[U]**
  - Associations (Deutscher Musikrat, DTKV) are lobbying for broader
    exemption. Several lobby-register entries from 2026 seek changes. No
    enacted change was found. **[S]**
    https://miz.org/de/nachrichten/deutscher-musikrat-fordert-steuerfreiheit-fuer-musikalische-bildung

### 4.4 Foreign elements: place of supply and reverse charge

- **Services received from foreign businesses** (e.g. ads from an Irish
  platform, a foreign mixing engineer, foreign software subscriptions sold
  B2B): under § 13b Abs. 1 / Abs. 2 Nr. 1 with Abs. 5 UStG the **German
  recipient owes the VAT** if they are a business.
  - This applies **even if the recipient is a Kleinunternehmer**: § 13b
    Abs. 5 applies "auch wenn … nach § 19 Absatz 1 oder 4 steuerfrei".
  - Consequence: a Kleinunternehmer must file and pay this VAT and cannot
    deduct it as input VAT. **[V]**
    https://www.gesetze-im-internet.de/ustg_1980/__13b.html
- Exception: admission to trade fairs, exhibitions and congresses in
  Germany (§ 13b Abs. 6 Nr. 4). **[V]**
- **Foreign artists performing in Germany for a German musician or
  business:** the German recipient generally owes the VAT under § 13b.
  This comes on top of the income-tax withholding under § 50a (§8.2).
  **[U]** for the detailed interplay; consult UStAE 13b.
- **Performing abroad:**
  - For B2B services the general rule is the place of the recipient
    (§ 3a Abs. 2 UStG). The invoice then shows no German VAT and carries
    the note "Steuerschuldnerschaft des Leistungsempfängers" (reverse
    charge). EU B2B services must be reported in the *Zusammenfassende
    Meldung* (EC sales list).
  - Admission and B2C performances are taxed where the event takes place
    (§ 3a Abs. 3 UStG).
  - **[U]** (§ 3a not re-fetched in this research)

### 4.5 Voranmeldung, Dauerfristverlängerung, annual return

| Prior-year VAT liability | Voranmeldung (advance VAT return) period | Valid from |
|---|---|---|
| > €9,000 | Monthly | 2025 (before: > €7,500) |
| > €2,000 – €9,000 | Quarterly | 2025 (before: €1,000–€7,500) |
| ≤ €2,000 | Finanzamt may waive Voranmeldungen | 2025 (before: €1,000) |
| New business (founding year and following year) | 2021–2026: generally **quarterly**. The founding year uses expected tax, the second year annualised actual tax. | Status from 2027 not verified **[U]** |

- **[V]** Official tax administration pages:
  - NRW: https://www.finanzamt.nrw.de/steuerinfos/unternehmen/umsatzsteuer/umsatzsteuer-voranmeldungen
  - Bavaria: https://lfst.bayern.de/fileadmin/RESSOURCEN/INFORMATIONEN/Steuerinfos/Steuerarten/Umsatzsteuer/Wissenswertes_zur_Umsatzsteuer_Dez_2024_gesamt.pdf
  - Both were read via search summaries.
- **Due date:** the 10th day after the end of the period, via ELSTER. **[V]** (NRW page)
- ***Dauerfristverlängerung*** (permanent one-month extension):
  - Applied for via ELSTER.
  - Monthly filers pay a *Sondervorauszahlung* (special prepayment) of
    **1/11 of the prior year's total prepayments** by 10 February. It is
    credited in the December return.
  - Quarterly filers pay no Sondervorauszahlung.
  - **[S]** https://service.berlin.de/dienstleistung/326203/ (official Berlin
    service portal, read via search summary),
    https://www.datev.de/web/de/berufsgruppenuebergreifend/service-und-support/wichtige-informationen-zum-jahreswechsel/jahreswechsel-rechnungswesen/wichtige-taetigkeiten-beim-jahreswechsel/umsatzsteuer-sondervorauszahlung-ust-1-11
- ***Umsatzsteuererklärung*** (annual VAT return): filed electronically.
  The same deadlines as the income tax return apply (§ 149 AO). **[U]**
- **Typical USt-VA Kennzahlen (field codes)** the software would fill:
  - Kz 81: 19 % turnover
  - Kz 86: 7 % turnover
  - Kz 48: exempt turnover without input-VAT deduction, e.g. § 4 Nr. 20/21
  - Kz 21: non-taxable EU B2B services
  - Kz 45: other non-taxable turnover
  - Kz 46/47: § 13b services from EU businesses
  - Kz 52/53 or 84/85: other § 13b cases
  - Kz 66: input VAT
  - Kz 67: input VAT under § 13b
  - **[U]**: these come from familiarity with past forms. They **must be
    checked against each year's official Vordruck** (form template). The
    BMF publishes the USt-VA templates yearly, e.g. for 2026:
    https://www.ihk.de/hannover/hauptnavigation/recht/aktuell3/neuer-inhalt-6936588 **[S]**

### 4.6 Ist- vs. Soll-Versteuerung

- *Soll-Versteuerung* (accrual basis, the default): VAT is owed when the
  service is performed.
- *Ist-Versteuerung* (cash basis): VAT is owed when payment is received.
- **Freiberufler can apply for Ist-Versteuerung regardless of turnover**
  (§ 20 Satz 1 Nr. 3 UStG). Others need a prior-year Gesamtumsatz of at
  most €800,000. **[V]** https://www.gesetze-im-internet.de/ustg_1980/__20.html
- Input VAT is always deductible on invoice plus performance, not on
  payment. **[U]**

---

## 5. E-invoicing (E-Rechnung)

Legal basis: Wachstumschancengesetz 2024, which amended § 14 UStG. **[S]**

| Date | Rule |
|---|---|
| **1 Jan 2025** | **Every business must be able to receive** e-invoices for domestic B2B supplies, **including Kleinunternehmer**. A plain e-mail inbox is sufficient. The structured original must be archived. **[S]** https://www.ihk.de/koeln/hauptnavigation/recht-steuern/recht/e-rechnungen-5943094 , https://www.etl.de/e-rechnung/regelungen-kleinunternehmer |
| 2025–2026 | Transitional period: paper invoices are allowed, and other electronic formats (PDF) are allowed with the recipient's consent. **[S]** https://www.ihk-muenchen.de/e-rechnung/ |
| **1 Jan 2027** | Businesses with **prior-year (2026) Gesamtumsatz > €800,000** must issue e-invoices for domestic B2B supplies. Others may still use paper or PDF (with consent) until end of 2027. **[S]** https://www.dihk.de/de/serviceportal/fuer-gewerbetreibende-unternehmer/recht-regeln-und-sicherheit/e-rechnung-2027-endet-fuer-groessere-betriebe-die-allgemeine-uebergangsfrist--194590 |
| **New, Dec 2026** | By BMF letter of **3 December 2026** (added to the BMF FAQ, question 11), invoices for supplies made in **2025 and 2026** may still be issued as "sonstige Rechnung" (non-e-invoice) if issued by **30 June 2027**. **[S]** https://www.ebnerstolz.de/de/unser-angebot/leistungen/steuerberatung/umsatzsteuer/e-rechnung-nachlauffrist-2027-vorsteuerabzug-117134.html |
| **1 Jan 2028** | Obligation to issue e-invoices for domestic B2B supplies applies to all businesses (with the exceptions below). **[S]** (Ebner Stolz, above) |
| Proposal, not law | A 2026 lobby-register entry proposes moving the >€800k stage to 2028. **Not enacted** as far as found. **[S]** |

- **Kleinunternehmer (§ 19)** are permanently exempt from *issuing*
  e-invoices for their § 19-exempt turnover. They may issue them voluntarily.
  **[S]** (ETL, Qonto, IHK)
- **Kleinbetragsrechnungen** (≤ €250, § 33 UStDV) and tickets
  (*Fahrausweise*) are exempt from the e-invoice obligation. **[U]** (widely
  reported; the BMF letter text was not checked)
- **B2C** invoices (e.g. private pupils, private wedding clients) are not
  covered. **[U]** (widely reported)
- **Formats.**
  - An e-invoice is a structured format that follows EN 16931: **XRechnung**
    (XML), or **ZUGFeRD** from version 2.0.1 (hybrid PDF/A-3 plus XML),
    excluding the MINIMUM and BASIC-WL profiles.
  - A plain PDF is *not* an e-invoice.
  - **[U]** for the profile details. Primary source: BMF letters of
    15 Oct 2024 and 15 Oct 2025 and the BMF FAQ
    https://www.bundesfinanzministerium.de/Content/DE/FAQ/e-rechnung.html
    (returned HTTP 503 during this research).
- **Archiving.** For e-invoices, the XML is the legally relevant original
  and must be archived unaltered. **[S]** (ETL)

---

## 6. Invoices, records, retention

### 6.1 Invoice requirements (§ 14 Abs. 4 UStG)

Mandatory content of a full invoice **[U]** (standard list; § 14 not re-fetched):
1. Full name and address of the supplier and the recipient
2. Steuernummer or USt-IdNr. of the supplier
3. Issue date
4. Unique sequential invoice number
5. Quantity and type of goods, or scope and type of service
6. Date of the supply or service (or period)
7. Net amount per tax rate or exemption
8. Tax rate and tax amount, or a note on the exemption (e.g. "steuerfrei nach § 4 Nr. 20 Buchst. a UStG", "Kleinunternehmer gemäß § 19 UStG")
9. Note "Steuerschuldnerschaft des Leistungsempfängers" for reverse charge

***Kleinbetragsrechnung*** (§ 33 UStDV) **[V]** https://www.gesetze-im-internet.de/ustdv_1980/__33.html
- Applies when the total is **≤ €250** (gross).
- Required content:
  - Supplier's full name and address
  - Issue date
  - Quantity and type of goods, or scope and type of service
  - Gross amount and tax rate, or a note on the exemption

### 6.2 Record keeping and retention

- **GoBD** (*Grundsätze zur ordnungsmäßigen Führung und Aufbewahrung von
  Büchern … in elektronischer Form*, principles for proper electronic
  bookkeeping and archiving). Records must be complete, accurate, timely,
  orderly and unalterable, with a procedure documentation. Scanned receipts
  need a documented scanning process. **[S]**
  https://www.ihk.de/karlsruhe/fachthemen/steuerrecht/merkblaetter/aufbewahrung-geschaeftsunterlagen-2458728
  - EÜR filers have recording duties too, e.g. separate recording of
    cash receipts and the asset register. **[U]**
- **Retention periods (§ 147 AO).**
  - *Buchungsbelege* (vouchers: invoices, receipts, bank statements): **8
    years** (previously 10). This was shortened by the
    **Bürokratieentlastungsgesetz IV** and applies to all documents whose
    retention period had not expired by 1 January 2025.
  - Business letters: 6 years.
  - Annual accounts, books and procedure documentation: 10 years.
  - **[S]** https://www.frankfurt-main.ihk.de/recht/steuerrecht/abgabenordnung/aufbewahrungsfristen/ ,
    https://www.lexware.de/wissen/buchhaltung-finanzen/buerokratieentlastungsgesetz/
  - The period starts at the end of the calendar year in which the document
    was created. **[U]**
- ***Belegpflicht*** (receipt requirement). Every booking needs a voucher.
  For small cash expenses without a receipt, an *Eigenbeleg*
  (self-made receipt) is accepted only in exceptions. **[U]**
- **Cash payments.** Under the Jahressteuergesetz 2026, cash payments above
  the EU cash limit of €10,000 made **after 9 July 2027** are not
  deductible. **[S]** https://www.ihk.de/darmstadt/produktmarken/recht-und-fair-play/steuerinfo/jahressteuergesetz-2026-beschlossen-7272930

---

## 7. Deductible business expenses for musicians

General rule: expenses caused by the business are *Betriebsausgaben*
(business expenses, § 4 Abs. 4 EStG). Mixed private/business costs must be
split. Costs of private life are not deductible (§ 12 EStG). **[U]**

### 7.1 Instruments and equipment

| Net acquisition cost | Treatment (§ 6 Abs. 2 / 2a, § 7 EStG) |
|---|---|
| ≤ €250 | Immediate expense |
| €250.01 – €800 | **GWG** (*geringwertiges Wirtschaftsgut*, low-value asset): immediate write-off, *or* Sammelposten |
| €250.01 – €1,000 | **Sammelposten** (pool): written off over 5 years, 20 % per year. The choice is made uniformly for all assets of the year. Pool and GWG write-off (€250–€800) cannot be mixed in one year. |
| > €800 (or > €1,000 with pool) | Depreciated over the useful life (AfA) |

- **[S]** https://www.firma.de/rechnungswesen/gwg-geringwertige-wirtschaftsgueter-sammelposten/ ,
  https://forum.elster.de/anwenderforum/forum/elster-webanwendungen/mein-elster/451164-frage-zu-gwg
  - These amounts have been unchanged since 2018/2020 and apply to 2025
    and 2026. **[S]**
- **Useful life of instruments.** The official BMF AfA tables contain no
  general entry for musical instruments **[U]** (not found). In practice
  the life is estimated per instrument:
  - Case law and practice examples often use **about 15 years**, e.g. a
    grand piano and string instruments.
  - Ranges of 10–20 years are cited.
  - **[S]** https://www.haufe.de/id/beitrag/arbeitsmittel-abc-musikinstrumente-HI7025243.html ,
    https://www.haufe.de/id/beitrag/arbeitsmittel-abc-fluegel-HI7025230.html
  - Valuable old master instruments (e.g. antique violins) may not wear out
    at all, so no AfA. **[U]** (frequently discussed; no source verified)
- **Degressive AfA.** For movable fixed assets acquired **1 July 2025 –
  31 December 2027**, declining-balance depreciation of up to **3× the
  linear rate, max 30 %**, is allowed (*Investitionssofortprogramm*, § 7
  Abs. 2 EStG). This is relevant for expensive instruments and PA. **[S]**
  https://www.bundesfinanzministerium.de/Monatsberichte/Ausgabe/2025/08/Inhalte/Kapitel-2-Fokus/investitionssofortprogramm-deutschland.html ,
  https://www.ihk-muenchen.de/ratgeber/steuern/gesetzgebung/investitionsprogramm/
- **Computer hardware and software.** A useful life of 1 year is accepted
  (BMF letter of 2022, later updated). **[U]**
- **Consumables** (strings, reeds, rosin, drumsticks, cables, batteries)
  are expensed immediately. **[U]**

### 7.2 Other typical expenses

| Expense | Treatment | Status |
|---|---|---|
| Sheet music, recordings for study, specialist literature | Arbeitsmittel (Anlage EÜR line 51 in 2025) | **[U]** |
| Rehearsal room / external studio rent | Rent for business premises (line 39) | **[U]** |
| Instrument insurance, professional liability insurance, legal protection (business part) | Line 49 | **[U]** |
| Personal insurance (health, pension, KSK contributions, private liability) | **Not** business expenses. Go to Sonderausgaben / Anlage Vorsorgeaufwand. | **[U]** |
| Repairs, maintenance, piano tuning | Line 48 | **[U]** |
| Fees to other musicians, technicians | Bezogene Fremdleistungen (line 29). Check Künstlersozialabgabe (§9) and § 50a for foreigners (§8.2). | **[U]** |
| Promotion: website, photos, videos, ads | Werbekosten (line 54) | **[U]** |
| Training: lessons, masterclasses, courses | Fortbildungskosten (line 45) | **[U]** |
| Steuerberater, bookkeeping software | Line 46 | **[U]** |
| Phone/internet | Business share (line 43). A flat share is sometimes accepted. | **[U]** |
| **Stage clothing** | Generally **not deductible** if it can be worn privately (e.g. black suit, evening dress), even for orchestral musicians. Only "typical professional clothing" counts. | BFH 18.04.1991, IV R 13/90 (soloist's evening dresses not deductible); FG Münster 13.07.2016, 8 K 3646/15 E (black suit of orchestral musician not deductible) **[S]** https://www.iww.de/mbp/steuern-und-bilanzierung-aktuell/werbungskosten-schwarzer-anzug-ist-keine-typische-berufskleidung-eines-orchestermusikers-n98064 , https://www.steuerschroeder.de/blog/welche-berufskleidung-ist-typisch-fuer-einen-orchestermusiker/ . A tailcoat (*Frack*) is not automatically deductible **[S]**. Costume-like stage outfits may be **[U]**. |
| Gifts to business partners | Limit €50 per person per year since 2024 **[U]** (line 62) | **[U]** |
| Entertainment (*Bewirtung*) | 70 % deductible (line 63) | **[U]** |

### 7.3 Travel (Reisekosten)

- ***Verpflegungsmehraufwand*** (meal allowances, domestic), **2025 and
  2026 unchanged** (§ 9 Abs. 4a EStG, applied to businesses via § 4 Abs. 5
  Satz 1 Nr. 5 EStG):
  - **€28** for a full 24-hour day away.
  - **€14** for arrival and departure days of a multi-day trip.
  - **€14** for a one-day absence of more than 8 hours.
  - **[V]** https://www.gesetze-im-internet.de/estg/__9.html ; **[S]** that the
    amounts are unchanged for 2026: https://www.tk.de/firmenkunden/service/fachthemen/ausland/pauschalen-fuer-reisekosten-2026-2188234
  - Meals provided reduce the allowance (breakfast −20 %, lunch/dinner −40 %
    of the €28). **[U]**
  - The 3-month limit at the same place applies. **[U]**
- **Abroad.** Country-specific rates apply. For 2026 they are set by the
  **BMF letter of 5 December 2025** (rates changed for 46 countries).
  **[S]** (TK page above). The software needs a per-year, per-country table.
- **Mileage with a private car on business trips.** The flat rate follows
  the Bundesreisekostengesetz (§ 9 Abs. 1 Satz 3 Nr. 4a EStG) **[V]** for
  the reference.
  - Commonly €0.30/km for a car and €0.20/km for other motor vehicles **[U]**.
- **Accommodation:** actual costs (hotel invoice). **[U]**
- **Commuting to a fixed place of business** (e.g. own rented rehearsal
  room as *Betriebsstätte*): Entfernungspauschale of €0.38 from the first
  km from 2026 (see §3.5).
- **Business car** (if the van is business assets): the 1 % rule or a
  logbook for private use. **[U]**

### 7.4 Home office

| Option | Rule (since 2023, unchanged 2025/2026) |
|---|---|
| ***Tagespauschale*** (Homeoffice-Pauschale) | **€6 per day** of predominantly working at home, **max €1,260 a year** (210 days). No separate room needed. § 4 Abs. 5 Satz 1 Nr. 6c EStG **[S]** https://www.haufe.de/id/beitrag/arbeitszimmer-4-tagespauschale-HI15404471.html |
| ***Häusliches Arbeitszimmer*** (separate home office room) | Deductible only if it is the **centre of the entire professional and business activity**. Then actual costs **or** an annual flat rate of **€1,260** (reduced by 1/12 for each month the conditions are not met). § 4 Abs. 5 Satz 1 Nr. 6b EStG **[S]** https://www.steuerschroeder.de/Steuerrechner/Arbeitszimmer.html |

- For performing musicians the centre of activity is often the stage, not
  the home. **[U]** (likely, given BFH case law; not verified)
- Whether a **practice room** at home (soundproofed, instrument storage)
  counts as an "Arbeitszimmer" or as a business room of a different kind
  depends on furnishing and use. **[U]** No source was verified.
- Anlage EÜR 2025: line 65 for the Arbeitszimmer, line 66 for the Tagespauschale **[V]**.

---

## 8. Foreign income and foreign performers

### 8.1 Performing abroad (German resident musician)

- German residents are taxed on worldwide income. **[U]**
- Under the *Doppelbesteuerungsabkommen* (DBA, double taxation treaty)
  article on artists (Art. 17 OECD model), the performance state may usually
  tax performance income, often by withholding.
- Germany then either:
  - **credits** the foreign tax (§ 34c EStG, Anlage AUS), or
  - **exempts** the income with *Progressionsvorbehalt* (exemption with
    progression), depending on the treaty.
- **[U]**: treaty-specific; the BMF list of treaties is at
  bundesfinanzministerium.de (not fetched).
- The software must capture: country, gross fee, foreign tax withheld
  (with the withholding certificate), currency and exchange rate, and the
  treaty method. These go to Anlage AUS.

### 8.2 Booking foreign artists: § 50a EStG withholding tax

Statute **[V]** https://www.gesetze-im-internet.de/estg/__50a.html ; BZSt
**[V]** https://www.bzst.de/EN/Businesses/Withholding_taxes/Withholding_taxes/Tax_Witholding_Procedure/tax_witholding_procedure_node.html

- **Who withholds.** If a German musician (as a business, e.g. a bandleader
  or concert organiser) pays a performer **without residence in Germany**
  for a performance in Germany (§ 50a Abs. 1 Nr. 1), the payer must
  withhold. The same applies to fees for the use of rights (Nr. 3).
- **Rate.** **15 %** of the gross fee, plus **5.5 % Solidaritätszuschlag
  on that tax** (effectively 15.825 %).
  - The BZSt page states 15 % "before the solidarity surcharge". The
    effective-rate arithmetic is **[U]**.
- **Net taxation.** For EU/EEA residents, expenses can be deducted. The
  rate is then 30 % on net (natural persons). (§ 50a Abs. 3) **[V]**
- **Freigrenze (exemption limit).** No withholding if income **per
  performance does not exceed €250** (§ 50a Abs. 2 Satz 3). **[V]**
  (consolidated text as of research date)
  - **Planned or recent change:** Haufe reports that from **1 January 2027
    the limit was raised to €500** per performance. **[S]**
    https://www.haufe.de/id/beitrag/jahreswechsel-20262027-lohnsteuerliche-aenderungen-45-steuerabzug-fuer-beschraenkt-steuerpflichtige-HI17368690.html
  - This could not be confirmed against the Bundesgesetzblatt, and the
    consolidated text still shows €250 **[U]**. Version this rule per year.
- **Payer liability.** The payer is liable for correct withholding (§ 50a
  Abs. 5). **[V]**
- **Filing and payment.** Report and pay to the **BZSt** quarterly, by the
  **10th day of the month after the quarter**. **[V]**
  - The BZSt names the BZStOnline portal as the filing channel. Some
    secondary sources mention ELSTER. **[S]**
- **Exemption under a treaty.** Requires a *Freistellungsbescheinigung*
  (exemption certificate) from the BZSt *before* payment. **[S]**
- **Other obligations.**
  - VAT under § 13b on the same fee (see §4.4).
  - Künstlersozialabgabe also applies to fees paid to foreign artists. **[S]**
    https://www.haufe.de/id/beitrag/kuenstlersozialversicherung-und-kuenstlersozialabgabe-4-kuenstler-ohne-inlandswohnsitz-HI2581803.html
- **Scope note.** *Bauabzugsteuer* (construction withholding tax) is not
  relevant here.

---

## 9. Künstlersozialkasse (KSK)

### 9.1 Insured musicians (KSVG)

- Self-employed artists, including musicians and music teachers, are
  generally **compulsorily insured** in the state pension, health and
  long-term care insurance via the KSK.
- The KSK pays the "employer half". It is funded by the Künstlersozialabgabe
  and a federal subsidy.
- **Values 2026** **[V]** (KSK, "Aktuelle Werte in der Sozialversicherung
  für 2026", status 12/2025):
  https://www.kuenstlersozialkasse.de/fileadmin/Dokumente/Mediencenter_K%C3%BCnstler_Publizisten/Allg._Infos_u._Anmeldeunterlagen/Aktuelle_Werte_in_der_SV_2026_bf.pdf

| Item | 2026 |
|---|---|
| Minimum annual artistic income (*Geringfügigkeitsgrenze*) | €3,900 (does not apply during the first 3 years, the *Berufsanfänger* period **[S]**) |
| Non-artistic self-employment counts as *geringfügig* (minor) if annual profit ≤ | €7,236 |
| Pension insurance rate (insured share) | 18.6 % (9.3 %) |
| Health insurance rate (insured share) | 14.6 % (7.3 %) plus half of the fund-specific additional contribution. Average additional contribution 2.9 %. |
| Long-term care rate (insured share) | 3.6 % (1.8 %); 4.2 % (2.4 %) without children |
| Pension contribution ceiling | €101,400/yr (uniform nationwide since 2025) |
| Health/care minimum / maximum assessment base | €7,910 / €69,750 per year |
| Opt-out from health insurance for high earners (2026) | Income > €209,700 in 2023–2025, application by 31.03.2026 |

- **In the tax return:**
  - The insured person's own share of contributions goes into **Anlage
    Vorsorgeaufwand** (pension, health, care). **[U]** (form not fetched)
  - It is **not** a business expense.
  - The KSK's own share is tax-free under **§ 3 Nr. 57 EStG** and is not
    deductible by the musician. **[V]** https://www.gesetze-im-internet.de/estg/__3.html
- **Software:** must extract from KSK letters the monthly contribution,
  the estimated income reported to the KSK, and the KSK membership number.
  It should also flag the annual income estimate (due each December). **[U]**
  for the December deadline.

### 9.2 Künstlersozialabgabe (when musicians commission artists)

- **Rate.** 2025: **5.0 %**. 2026: **4.9 %** (Künstlersozialabgabe-Verordnung
  2026). For 2027 a draft regulation proposes **5.0 %** again; whether it
  was finalised was not confirmed.
  - **[V]** https://www.gesetze-im-internet.de/ksabg2026v/BJNR0DC0A0025.html
  - **[S]** https://www.datev-magazin.de/nachrichten-steuern-recht/recht/kuenstlersozialversicherung-abgabe-steigt-im-jahr-2027-leicht-auf-50-prozent-147611
- **Who pays.**
  - *Typische Verwerter* (typical users of art) such as concert organisers,
    record labels, music schools and orchestras.
  - Also businesses that commission self-employed artists for their own
    advertising, or for use in connection with which they intend to earn
    income (§ 24 Abs. 2 KSVG).
  - Under § 24 Abs. 2 there is no levy if fees in a calendar year total at
    most **€1,000** (until 2024: €450). For events, the exemption applies
    if no more than three events take place per year.
  - **[V]** https://www.gesetze-im-internet.de/ksvg/__24.html ; **[S]** that it was €450 until 2024.
- A freelance bandleader or musician who regularly books other self-employed
  musicians for paid concerts *may* be liable as a Verwerter or organiser.
  **[U]**: needs case review.
- **Assessment base.** All fees paid to self-employed artists, including
  foreign ones and those not insured with the KSK. VAT and reimbursed travel
  costs are excluded. **[U]** for the exclusions.
- **Reporting.** Annual report to the KSK by 31 March of the following
  year. **[U]**
- **In the EÜR:** the levy paid is a business expense. **[U]**

---

## 10. GEMA / GVL royalties

- **GEMA** (*Gesellschaft für musikalische Aufführungs- und mechanische
  Vervielfältigungsrechte*, collecting society for composers, lyricists and
  publishers) and **GVL** (*Gesellschaft zur Verwertung von
  Leistungsschutzrechten*, collecting society for performing artists and
  producers) distribute royalties.
- **Income tax.** Royalties for one's own works or performances belong to
  the freiberufliche (artistic) activity and are Betriebseinnahmen under
  § 18. **[S]** https://www.steuerschroeder.de/Urheberrecht-Steuer.html
- **VAT.** Royalties are consideration for granting rights under copyright
  law, taxed at **7 %** (§ 12 Abs. 2 Nr. 7 Buchst. c UStG **[V]**).
  - Collecting societies settle by *Gutschrift* (self-billing credit note).
  - If the member has registered as VAT-liable (with Steuernummer / not a
    Kleinunternehmer), the distribution is paid *plus* VAT, which the member
    must declare.
  - Kleinunternehmer receive the net amount without VAT.
  - **[S]** GVL FAQ https://gvl.de/en/faq/i-dont-run-small-business-im-not-liable-vat-either-which-rules-apply-me ;
    GEMA cover letters https://www.gema.de/documents/d/guest/begleitschreiben_gva_2024-pdf
- **Status changes.** A musician who changes VAT status (e.g. exceeds the
  §19 limits) must notify GEMA/GVL. Otherwise credit notes show the wrong VAT.
  **[U]**
- **Timing.** Royalties count when received (EÜR, § 11 EStG).
- **Foreign collecting societies** may withhold source tax. This goes to
  Anlage AUS, and the treaty applies. **[U]**
- **Software:** parse GEMA/GVL statements (*Kontoauszug*): gross, VAT, the
  society's commission and deductions, net payout, period, and distribution
  category. **[U]** for the exact field structure; see GEMA's explainer
  https://gema.de/documents/d/guest/user_upload-dokumente-musikurheber-information-der_kontoauszug_leicht_erkl%C3%A4rt-pdf

---

## 11. Tax-free allowances, grants and prizes

| Item | 2025 | 2026 | Source |
|---|---|---|---|
| ***Übungsleiterpauschale*** (§ 3 Nr. 26 EStG): part-time teaching, choir direction or training for a non-profit or public body (e.g. music club, choir, church) | €3,000 | **€3,300** | Steueränderungsgesetz 2025 **[S]**; current text €3,300 **[V]** https://www.gesetze-im-internet.de/estg/__3.html |
| ***Ehrenamtspauschale*** (§ 3 Nr. 26a EStG): other part-time voluntary roles for such bodies | €840 | **€960** | as above **[V]**/**[S]** |

- Both allowances are **annual totals per person**, not per employer.
- They require *nebenberuflich* (part-time) activity, generally no more
  than one third of a full-time job. **[U]**
- Neither can be combined with the other for the same activity. **[U]**
- Booked revenue is deducted in Anlage EÜR line 78; related expenses above
  the allowance go in line 81. **[V]** (form labels)
- **Stipendien (scholarships)** are tax-free under § 3 Nr. 44 EStG.
  Conditions: they promote research or artistic training, do not exceed
  the amount needed for living and training costs, and the recipient is
  not bound to a specific counter-performance or employment. **[V]**
- **Public arts grants** from public funds or public foundations are
  tax-free under § 3 Nr. 11 EStG if granted to directly promote art and the
  recipient is not obliged to a specific artistic counter-performance.
  **[V]**
  - Project funding *with* an obligation to produce a specific work or
    concert is generally a taxable Betriebseinnahme. **[U]**
  - VAT: *echte Zuschüsse* (genuine subsidies, no exchange of services) are
    not VAT-able. **[U]**
- **Prizes.** Prizes connected with professional activity (e.g. a
  competition entered with one's own work, or commissioned prizes) are
  taxable. Prizes honouring a life's work or personality generally are not.
  **[U]**: based on a BMF letter of 1996 frequently cited in literature;
  not verified.

---

## 12. Gewerbesteuer (only if gewerblich)

- **Allowance.** Freibetrag of **€24,500** on the *Gewerbeertrag* (trade
  income) for individuals and partnerships. **[S]**
  https://www.ihk.de/koblenz/unternehmensservice/recht/steuerrecht/ertragssteuern/gewerbesteuer-grundlagen-hebesatz-und-freibetraege-7216470
- **Calculation.** *Steuermesszahl* 3.5 % × Gewerbeertrag gives the
  *Steuermessbetrag*. The municipality multiplies this by its *Hebesatz*
  (municipal multiplier). **[U]**
- **Credit against income tax (§ 35 EStG).** Gewerbesteuer is credited up
  to **4.0 × Messbetrag** (since 2020), limited to the tax actually paid.
  So at a Hebesatz up to about 400 % sole traders are roughly neutralised.
  **[S]** https://www.steuerschroeder.de/Steuerrechner/Gewerbesteueranrechnung.html
- **Minimum Hebesatz.**
  - **200 % in 2026.**
  - Raised to **280 % from Erhebungszeitraum 2027**, by the "Neuntes Gesetz
    zur Änderung von Vorschriften im Steuerberatungsrecht sowie im
    Steuerrecht" (June/July 2026). The consolidated text already reads 280 %.
  - **[V]** https://www.gesetze-im-internet.de/gewstg/__16.html ; **[S]**
    https://www.steuerschroeder.de/blog/gewerbesteuer-mindesthebesatz-280-prozent-was-unternehmen-ab-2027-wissen-muessen/
  - A Bundesrat proposal to go to 300 % is pending. **[S]**
- **Filing.** *Gewerbesteuererklärung* only if Gewerbeertrag > €24,500. **[U]**
- **Prepayments.** Gewerbesteuer prepayments are due 15 Feb, 15 May,
  15 Aug, 15 Nov. **[U]**

---

## 13. State-specific peculiarities (Bundesländer)

**Honest summary:** almost all relevant tax law (EStG, UStG, AO, GewStG,
KSVG) is **federal**. Genuine per-state differences are few. They are
listed below.

### 13.1 Kirchensteuer (church tax)

- Rate: **8 % of income tax in Bayern and Baden-Württemberg, 9 % in the
  other 14 Länder**, for 2025 and 2026. **[S]**
  https://www.vlh.de/wissen-service/steuer-abc/kirchensteuer-was-muss-ich-wissen-was-kann-ich-absetzen.html ,
  https://www.steuerschroeder.de/Steuerrechner/Kirchensteuer.html
- ***Kappung*** (cap at a percentage of taxable income, roughly 2.75–4 %)
  differs by state and church, partly only on application. Sources
  conflict. **[U]**
- ***Besonderes Kirchgeld*** (special church levy in marriages where only
  one spouse is a church member) exists in some states only. **[U]**
- Paid church tax is deductible as Sonderausgaben (special expenses). **[U]**
- The software needs the state of residence and denomination to show
  plausible prepayments. It must not compute final tax.

### 13.2 Gewerbesteuer-Hebesätze (municipal)

- Set by each municipality (§ 16 GewStG). **[V]**
- Examples for 2026 **[S]** (DIHK Hebesatz survey 2026,
  https://www.dihk.de/de/newsroom/gewerbesteuer-2026-belastungsgefaelle-zwischen-den-standorten-waechst-189014 ;
  https://www.dihk.de/resource/blob/187118/ea780a075d8f0ddc85255c1ac3a560f9/recht-10-jahres-reihe-hebesaetze-stand-2026-data.pdf):
  - Berlin 410 %
  - Hamburg 470 %
  - Bremen 460 %
  - München 490 % (to confirm in the DIHK table)
  - Weighted average of municipalities with ≥ 20,000 residents: 441 %
  - NRW has the highest state average, 476 %
- In the **Stadtstaaten** (city-states Berlin, Hamburg, Bremen) the state
  itself acts as the municipality and sets the Hebesatz. Bremen and
  Bremerhaven are separate municipalities. **[U]**

### 13.3 Certificate authorities for § 4 Nr. 20 and § 4 Nr. 21 UStG

The certifying *Landesbehörde* is determined by each state's own
*Zuständigkeitsverordnung* (jurisdiction regulation). The authority is the
one responsible where the business is registered for tax. For foreign
ensembles touring, it is the authority where they first perform. **[V]**
Berlin info sheet:
https://berlin.de/sen/kultur/service/bescheinigung-zur-umsatzsteuerbefreiung/0-allgem-information_zu_4_nr_20a_ustg_2024.pdf

| State | § 4 Nr. 20 (orchestras, ensembles, choirs, soloists) | § 4 Nr. 21 (education) | Status |
|---|---|---|---|
| Baden-Württemberg | Regierungspräsidium (portal rp.baden-wuerttemberg.de; Tübingen named in secondary sources) | Regierungspräsidium (Freiburg named in a 2017 regulation per secondary source) | **[S]** https://rp.baden-wuerttemberg.de/themen/wirtschaft/seiten/ust-kuenstler/ |
| Bayern | Regierung von Niederbayern (statewide), per the FIM portal | The **Regierung of each Regierungsbezirk** (Oberbayern, Niederbayern, Oberpfalz, Oberfranken, Mittelfranken, Unterfranken, Schwaben) | Nr. 21 **[V]** https://www.regierung-unterfranken.bayern.de/mam/aufgaben/bereich2/sg22/bescheinigungsverfahren_ustg_bayern_zust_behörden.pdf ; Nr. 20 **[S]** https://fimportal.de/api/v0/xzufi-services/L100042/29401/de/pdf ; BayZustV § 33 https://www.gesetze-bayern.de/Content/Document/BayZustV-33 |
| Berlin | Senatsverwaltung für Kultur (fee €5–€292.46) | **[U]** | **[V]** (Berlin info sheet above) |
| Brandenburg | **[U]** | Regulated in ZustVBeschVUStG | **[S]** https://bravors.brandenburg.de/verordnungen/zustvbeschvustg |
| Hamburg | **[U]** | Behörde für Kultur und Medien (Merkblatt on § 4 Nr. 21a) | **[S]** https://www.ihk.de/blueprint/servlet/resource/blob/3993822/2a5b7477be308ed8dc024da579bd028f/fhh-behoerde-fuer-kultur-und-medien-merkblatt-zu-4-nr-21-a-data.pdf |
| Nordrhein-Westfalen | The **Bezirksregierung** for the district (Arnsberg, Detmold, Köln, … each publish Merkblätter) | **[U]** | **[V]** https://www.bezreg-detmold.nrw.de/system/files/media/document/file/merkblatt_zu_ss_4_nr_20_ustg.pdf , https://www.bezreg-koeln.nrw.de/system/files/media/document/file/wirtschaft_umsatzsteuerpflicht_merkblatt_ustg_20.pdf , https://www.bra.nrw.de/system/files/media/document/file/merkblatt_zu_4_nr_20a_ustg.pdf |
| Sachsen | Landesdirektion Sachsen (theatres, orchestras, chamber ensembles, choirs) | **[U]** | **[S]** https://www.revosax.sachsen.de/vorschrift_gesamt/11177/49112.pdf |
| Bremen, Hessen, Mecklenburg-Vorpommern, Niedersachsen, Rheinland-Pfalz, Saarland, Sachsen-Anhalt, Schleswig-Holstein, Thüringen | **[U]** not researched | **[U]** | – |

The software should store the certificate issuer, file number, validity
period, covered activity and ensemble name, and link it to the matching
invoices.

### 13.4 Public holidays and deadlines

- If a deadline ends on a Saturday, Sunday or **public holiday at the
  place of the competent authority**, it moves to the next working day
  (§ 108 Abs. 3 AO). **[U]** (§ 108 not re-fetched; widely applied, e.g.
  1 March 2027 above)
- Regional holidays differ: e.g. 6 January (BW, BY, ST), Frauentag 8 March
  (Berlin, MV), Fronleichnam, 15 August (Saarland, parts of Bayern),
  Weltkindertag 20 September (Thüringen), Reformationstag 31 October
  (several northern and eastern states), Allerheiligen 1 November (BW, BY,
  NW, RP, SL), Buß- und Bettag (Sachsen). **[U]** (from general knowledge)
- None of the fixed regional holidays falls on the usual "10th" or "31 July"
  dates. The practical effect is rare but non-zero, e.g. for Einspruch
  deadlines.
- The software needs a holiday calendar per state, and per municipality for
  Bayern's 15 August and Augsburg's Friedensfest **[U]**.

### 13.5 Finanzamt organisation

- Finanzämter are **state** authorities. Each state organises them
  differently: some have centralised offices for specific taxes, and the
  city-states have several district offices.
- The Steuernummer format differs by state. The nationwide 13-digit ELSTER
  format starts with a state-specific Finanzamt number. **[U]**
- The software should accept and validate per-state Steuernummer formats
  and map them to the federal 13-digit format. **[U]**
- The *Bundeseinheitliche Steuernummer* format tables are published by the
  states and ELSTER. Not fetched.

### 13.6 State arts funding

- Each state (and many municipalities) funds musicians through stipends,
  project grants and prizes, e.g. Kulturministerien and Landesmusikräte.
- Tax treatment is federal: § 3 Nr. 11 / § 3 Nr. 44 EStG versus taxable
  project income (see §11). **[V]** for the statutory tests.
- The software should classify each grant letter by: payer (public or
  private), any obligation to a counter-performance, purpose (living costs,
  training, project), and the amount and period.

### 13.7 Other observed state differences

- **Music-school employment** (Herrenberg) is handled under federal law
  (§ 127 SGB IV). Funding and practice differ by state; BW, for example,
  funds at least 10 % of music-school teaching staff costs. **[V]**
  (BW Drucksache 18/261)
- No state-specific differences in income-tax deductions, VAT rates or KSK
  rules were found. **[S]**/**[U]**

---

## 14. Summary of recent and upcoming changes

| Effective | Change | Status |
|---|---|---|
| 1 Jan 2025 | Kleinunternehmer: €25k/€100k, net figures, exemption model, immediate switch above €100k, EU scheme | Enacted (JStG 2024) **[V]**/**[S]** |
| 1 Jan 2025 | Obligation to *receive* e-invoices (all businesses) | Enacted **[S]** |
| 1 Jan 2025 | Retention of vouchers 10 → 8 years (BEG IV) | Enacted **[S]** |
| 1 Jan 2025 | USt-VA thresholds: monthly > €9,000, waiver ≤ €2,000 | Enacted **[V]** (state tax pages) |
| 1 Jan 2025 | § 4 Nr. 21 UStG reform (education); transitional rule to 31 Dec 2027; BMF letter 24 Oct 2025 | Enacted **[V]** |
| 1 Jan 2025 | Bekanntgabefiktion 3 → 4 days | Current text 4 days **[V]**; start date **[U]** |
| 1 Jul 2025 – 31 Dec 2027 | Degressive AfA up to 30 % for movable assets | Enacted **[S]** |
| 1 Jan 2026 | Übungsleiter €3,300, Ehrenamt €960, Entfernungspauschale €0.38 from km 1 (Steueränderungsgesetz 2025) | Enacted **[V]**/**[S]** |
| 1 Jan 2026 | Grundfreibetrag €12,348 | **[S]** |
| 1 Jan 2026 | Künstlersozialabgabe 4.9 % (2025: 5.0 %) | Enacted **[V]** |
| 1 Jan 2026 | New foreign per-diem rates (BMF 5 Dec 2025) | **[S]** |
| 31 Dec 2026 | Quarterly-Voranmeldung rule for new businesses (2021–2026) ends? | **[U]** |
| 1 Jan 2027 | E-invoice issuing obligation for prior-year turnover > €800k; others until end 2027 | Enacted **[S]** |
| up to 30 Jun 2027 | Non-e-invoices allowed for 2025/2026 supplies (BMF 3 Dec 2026) | Administrative **[S]** |
| 1 Jan 2027 | Gewerbesteuer minimum Hebesatz 280 % | Enacted **[V]** |
| 1 Jan 2027 | Interest on tax arrears/refunds 1.8 % → 3.6 % p.a. (JStG 2026) | Enacted Dec 2026; promulgation reported **[S]** |
| 1 Jan 2027 | § 50a Freigrenze €250 → €500 per performance | Reported by Haufe **[S]**; not confirmed in statute **[U]** |
| 1 Jan 2027 | Künstlersozialabgabe 5.0 % | Draft **[S]** |
| after 9 Jul 2027 | No deduction for cash payments > €10,000 | Enacted (JStG 2026) **[S]** |
| 31 Dec 2027 | End of § 127 SGB IV transitional period (music-school teachers) | Enacted **[V]** |
| 1 Jan 2028 | E-invoice issuing obligation for all (except § 19 and small invoices) | Enacted **[S]** |
| 2030 | Planned B2B transaction reporting system | Planned **[S]** |

---

## 15. Implications for the software

All rules below are about *preparing drafts and classifications*. The
software never files, never gives advice, and should show the tax year and
source for every rule it applies.

### 15.1 Rules that must be versioned per tax year

Store them as data, keyed by `taxYear` (and `validFrom`/`validTo` where a
rule changes mid-year), with source URLs:

- Kleinunternehmer thresholds and method: pre-2025 (€22k/€50k, expected)
  vs. 2025+ (€25k/€100k, actual, mid-year switch).
- VAT rates per supply category (19 % / 7 % / exempt) and the exemption
  references (§ 4 Nr. 20, § 4 Nr. 21 old vs. new law, with the transitional
  flag until 31 Dec 2027).
- Voranmeldung period thresholds (€2k/€9k from 2025, previously €1k/€7.5k),
  the new-business rule, the Dauerfristverlängerung and the 1/11 prepayment.
- E-invoice obligations: issuing by date and prior-year turnover, the
  30 Jun 2027 follow-up period, and exemptions (§ 19, ≤ €250, B2C).
- GWG/Sammelposten limits, the degressive AfA window, and the
  useful-life defaults for instruments (user-editable, flagged as estimates).
- Verpflegungspauschalen (domestic €14/€28) and the foreign per-diem table
  by country and year; the km rate; the Entfernungspauschale (2026: €0.38
  from km 1).
- Homeoffice €6/day, max €1,260; Arbeitszimmer flat rate €1,260.
- § 3 Nr. 26 / 26a allowances (2025: €3,000/€840; 2026: €3,300/€960).
- KSK values (income threshold, rates, ceilings) and the
  Künstlersozialabgabe rate (2025 5.0 %, 2026 4.9 %, 2027 draft 5.0 %); the
  § 24 KSVG threshold €1,000 (2025+; €450 before).
- § 50a: rate 15 % + Soli; Freigrenze €250 (to 2026), possibly €500 (2027).
- Gewerbesteuer: Freibetrag €24,500, § 35 factor 4.0, minimum Hebesatz
  (200 % / 280 % from 2027), municipal Hebesatz table.
- Kirchensteuer rate by state (8 % / 9 %).
- Filing deadlines per tax year, with and without an adviser, adjusted for
  weekends and state holidays. Prepayment dates.
- Retention periods (8 years for vouchers from 2025; 10 for books).
- Form layouts: **Anlage EÜR line/Kennzahl mapping per year** (2025 table
  in §3.2; 2026 must be checked against the 2026 form). USt-VA and USt
  Kennzahlen per year. Anlage S/G/AUS/Vorsorgeaufwand line mapping per year.

### 15.2 Document classes and fields to extract

| Document class | Key fields |
|---|---|
| **Outgoing invoice** (fee, lesson, licence) | Number, date, performance date/period, client (name, address, country, business or private, USt-IdNr.), service type (performance / teaching / composition / licence / DJ / studio / rental / merch), net, VAT rate, VAT amount, gross. Exemption note (§ 19 / § 4 Nr. 20 / § 4 Nr. 21 / reverse charge). Payment status and date (for Ist-Versteuerung and EÜR). Currency. Mandatory-content check (§ 14 / § 33 UStDV). |
| **Incoming invoice / receipt** | Supplier (name, country, USt-IdNr.), date, items, net/VAT/gross per rate. Small-invoice flag (≤ €250). **E-invoice flag and format** (XRechnung / ZUGFeRD / other). Original XML stored. Reverse-charge indicator (foreign supplier, no VAT shown). Expense category (mapped to the EÜR line). Asset vs. consumable. Private-use share. |
| **Bank statement** | Date, amount, counterparty, IBAN/BIC, purpose text. Match to invoices. Tax payments (Finanzamt: ESt/USt/GewSt prepayments), KSK contributions, GEMA/GVL payouts, BZSt § 50a payments. |
| **Contract / booking agreement** | Parties, residence of each party (domestic or foreign, for § 50a and § 13b), event date and place, fee (gross/net, who bears taxes), travel/expense reimbursements, rights transfer clauses (7 % copyright), cancellation terms, whether the client is a Verwerter (KSK). |
| **Royalty statement** (GEMA, GVL, foreign societies, labels, distributors) | Society/payer, period, gross, VAT (7 %) shown or not, commission/deductions, foreign withholding tax, net payout, currency. |
| **Insurance documents** | Insurer, policy type (instrument, liability, health, pension, KSK), business vs. private classification, annual premium, period. |
| **Administrative letters** | Tax assessments (*Steuerbescheid*: year, tax type, amounts, deadline for Einspruch = date + 4 days + 1 month). Prepayment notices (dates, amounts). Finanzamt requests. KSK letters (contribution amount, income estimate). § 4 Nr. 20/21 certificates (issuer, validity, scope). Grant/prize letters (payer, obligation, purpose). Künstlersozialabgabe notices. |
| **Foreign tax certificates** | Country, payer, gross, tax withheld, treaty reference. |

### 15.3 Classifications the software must support

- **Activity type:** freiberuflich (artistic / teaching) vs. gewerblich (merch, studio, rental, non-artistic DJ, organising). Separate EÜR per business. Partnership (GbR) flag with the Abfärbung check (3 % / €24,500 warning).
- **VAT treatment per transaction:** 19 % · 7 % (§ 12 Abs. 2 Nr. 7a performance / Nr. 7c rights / Nr. 1 printed music) · exempt § 4 Nr. 20 (certificate linked) · exempt § 4 Nr. 21 a/b/c (certificate or private teacher; old-law transitional) · § 19 exempt · not taxable in Germany (place of supply abroad) · § 13b recipient liability (incoming) · reverse charge abroad (outgoing).
- **Kleinunternehmer monitor:** running Gesamtumsatz under the § 19 Abs. 2 definition (cash basis, excluding § 4 Nr. 11–29 exempt turnover and asset sales). Warn before €100,000 and at the year-end €25,000 check.
- **Expense category → Anlage EÜR line** (versioned mapping), including the asset register (Anlage AVEÜR): AfA method (linear / degressive / GWG / pool), useful life, acquisition date, disposals.
- **Private vs. business** classification of insurance, phone, car, home office. KSK contributions go to Vorsorgeaufwand, not the EÜR.
- **Foreign links:** foreign client (§ 3a place of supply), foreign supplier (§ 13b), foreign performer paid (§ 50a withholding + § 13b + Künstlersozialabgabe), foreign income (Anlage AUS).
- **Tax-free income:** § 3 Nr. 26 / 26a with the annual cap tracking. § 3 Nr. 11 / 44 grants. Prizes (flag for review).
- **Deadlines:** calendar of USt-VA, ESt prepayments, § 50a quarterly reports, the KSK annual report (if a Verwerter), and annual returns. Adjusted per state for holidays.

### 15.4 Drafts the software can prepare (never file)

- Anlage EÜR (+ AVEÜR) draft values per line/Kennzahl for the selected tax year.
- USt-Voranmeldung and Umsatzsteuererklärung draft Kennzahlen (if not a Kleinunternehmer, or if § 13b tax is owed).
- Overview sheets for Anlage S/G, Anlage Vorsorgeaufwand (KSK contributions), Anlage AUS (foreign income and taxes), and Anlage N (if wage slips are present).
- § 50a withholding worksheet (gross, Freigrenze check, 15 % + Soli, quarter, due date).
- Künstlersozialabgabe worksheet (fees paid to self-employed artists per year × rate).
- Every draft must carry the disclaimer, the tax year, the rule versions used, and the list of items flagged **[U]**/for review.

---

## 16. Open points and verification backlog

1. Anlage EÜR **2026** line-by-line differences vs. 2025 (fetch the BMF letter of ~1 Sep 2026).
2. Anlage S, Anlage AUS and Anlage Vorsorgeaufwand line numbers for 2025/2026.
3. USt-VA / USt Kennzahlen for 2025/2026 (official Vordrucke).
4. § 50a Freigrenze €500 from 2027: confirm in BGBl. / § 52 Abs. 47 EStG.
5. BMF e-invoice FAQ (current version) and the ZUGFeRD profile rules; whether the ≤ €250 exemption is unchanged.
6. Whether the quarterly-Voranmeldung rule for new businesses (2021–2026) was extended into 2027.
7. Kirchensteuer Kappung and Kirchgeld per state.
8. § 4 Nr. 20/21 certifying authorities for the 9 states not researched.
9. Künstlersozialabgabe 2027 rate (final regulation).
10. Exact BMF guidance on useful life of musical instruments (none found).
11. Treatment of home practice rooms (Übungsraum) vs. häusliches Arbeitszimmer.
12. Exact place-of-supply rules for performances abroad (§ 3a UStG, UStAE 3a.6).
13. Prize taxation (BMF letter, 1996) and its current validity.
14. Whether JStG 2026 has been promulgated in the BGBl. (reported as BGBl. 2026 I Nr. 408, not confirmed).

*End of document. Again: this is not tax advice.*
