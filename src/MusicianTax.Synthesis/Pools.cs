namespace MusicianTax.Synthesis;

/// <summary>
/// Hand-written vocabulary for fictional identities. All randomness comes from
/// <see cref="Rng"/>; no third-party fake-data library is used, so the lists cannot change
/// under us between package versions.
/// </summary>
public static class Pools
{
    public static readonly IReadOnlyList<string> FirstNames =
    [
        "Anna",
        "Lena",
        "Marie",
        "Sophie",
        "Clara",
        "Johanna",
        "Leonie",
        "Mia",
        "Hannah",
        "Emilia",
        "Laura",
        "Julia",
        "Katharina",
        "Theresa",
        "Franziska",
        "Paula",
        "Greta",
        "Ida",
        "Luisa",
        "Nele",
        "Jonas",
        "Lukas",
        "Felix",
        "Paul",
        "Leon",
        "Maximilian",
        "Elias",
        "Jakob",
        "Moritz",
        "Tobias",
        "Florian",
        "Sebastian",
        "Matthias",
        "Johannes",
        "Niklas",
        "Philipp",
        "Simon",
        "David",
        "Benedikt",
        "Konstantin",
        "Aylin",
        "Elif",
        "Mehmet",
        "Can",
        "Zofia",
        "Marek",
        "Ivana",
        "Luca",
        "Giulia",
        "Mateo",
        "Sven",
        "Birgit",
        "Ute",
        "Rainer",
        "Dieter",
        "Heike",
        "Andrea",
        "Stefan",
        "Thomas",
        "Sabine",
    ];

    public static readonly IReadOnlyList<string> LastNames =
    [
        "Müller",
        "Schmidt",
        "Schneider",
        "Fischer",
        "Weber",
        "Meyer",
        "Wagner",
        "Becker",
        "Schulz",
        "Hoffmann",
        "Koch",
        "Richter",
        "Bauer",
        "Klein",
        "Wolf",
        "Schröder",
        "Neumann",
        "Schwarz",
        "Zimmermann",
        "Braun",
        "Krüger",
        "Hofmann",
        "Hartmann",
        "Lange",
        "Schmitt",
        "Werner",
        "Krause",
        "Meier",
        "Lehmann",
        "Schmid",
        "Schulze",
        "Maier",
        "Köhler",
        "Herrmann",
        "König",
        "Walter",
        "Mayer",
        "Huber",
        "Kaiser",
        "Fuchs",
        "Peters",
        "Lang",
        "Scholz",
        "Möller",
        "Weiß",
        "Jung",
        "Hahn",
        "Vogel",
        "Friedrich",
        "Keller",
        "Günther",
        "Frank",
        "Berger",
        "Winkler",
        "Roth",
        "Beck",
        "Lorenz",
        "Baumann",
        "Franke",
        "Albrecht",
        "Yılmaz",
        "Kowalski",
        "Novak",
        "Rossi",
        "Petrović",
        "Brandt",
        "Engel",
        "Sommer",
        "Haas",
        "Graf",
    ];

    public static readonly IReadOnlyList<string> Streets =
    [
        "Hauptstraße",
        "Schulstraße",
        "Gartenstraße",
        "Bahnhofstraße",
        "Dorfstraße",
        "Bergstraße",
        "Birkenweg",
        "Lindenstraße",
        "Kirchstraße",
        "Waldstraße",
        "Ringstraße",
        "Schillerstraße",
        "Goethestraße",
        "Mühlenweg",
        "Am Markt",
        "Rosenstraße",
        "Wiesenweg",
        "Feldstraße",
        "Mozartstraße",
        "Beethovenweg",
        "Bachstraße",
        "Händelplatz",
        "Brahmsallee",
        "Schubertring",
        "Am Konzerthaus",
        "Orgelweg",
        "Geigenbauergasse",
        "Lerchenfeld",
        "Uferstraße",
        "Industriestraße",
        "Hafenstraße",
        "Kantstraße",
        "Eichendorffweg",
    ];

    /// <summary>(postal code, city): real city names with plausible postal codes.</summary>
    public static readonly IReadOnlyList<(string PostalCode, string City)> Cities =
    [
        ("10115", "Berlin"),
        ("10997", "Berlin"),
        ("12049", "Berlin"),
        ("20095", "Hamburg"),
        ("22765", "Hamburg"),
        ("80331", "München"),
        ("81667", "München"),
        ("50667", "Köln"),
        ("50823", "Köln"),
        ("60311", "Frankfurt am Main"),
        ("70173", "Stuttgart"),
        ("40213", "Düsseldorf"),
        ("04109", "Leipzig"),
        ("01067", "Dresden"),
        ("30159", "Hannover"),
        ("90402", "Nürnberg"),
        ("28195", "Bremen"),
        ("44135", "Dortmund"),
        ("45127", "Essen"),
        ("53111", "Bonn"),
        ("48143", "Münster"),
        ("76133", "Karlsruhe"),
        ("68159", "Mannheim"),
        ("79098", "Freiburg im Breisgau"),
        ("69117", "Heidelberg"),
        ("99084", "Erfurt"),
        ("06108", "Halle (Saale)"),
        ("18055", "Rostock"),
        ("24103", "Kiel"),
        ("55116", "Mainz"),
        ("65183", "Wiesbaden"),
        ("93047", "Regensburg"),
        ("97070", "Würzburg"),
        ("37073", "Göttingen"),
        ("14467", "Potsdam"),
        ("39104", "Magdeburg"),
        ("66111", "Saarbrücken"),
    ];

    /// <summary>
    /// Phone prefixes. The Bundesnetzagentur reserves number blocks for use in film and
    /// TV; these prefixes follow that idea, but the exact ranges are still to be verified
    /// (DESIGN.md §11), so every document also carries the synthetic marker.
    /// </summary>
    public static readonly IReadOnlyList<string> PhonePrefixes =
    [
        "030 23125",
        "040 66969",
        "069 90009",
        "089 99998",
        "0221 4710",
    ];

    public static readonly IReadOnlyList<string> Instruments =
    [
        "Violine",
        "Viola",
        "Violoncello",
        "Kontrabass",
        "Klavier",
        "Gitarre",
        "E-Gitarre",
        "E-Bass",
        "Schlagzeug",
        "Saxophon",
        "Trompete",
        "Posaune",
        "Querflöte",
        "Klarinette",
        "Oboe",
        "Horn",
        "Gesang",
        "Akkordeon",
        "Harfe",
    ];

    public static readonly IReadOnlyList<string> Genres =
    [
        "Klassik",
        "Jazz",
        "Pop",
        "Rock",
        "Folk",
        "Neue Musik",
        "Weltmusik",
        "Musical",
        "Alte Musik",
        "Electronic",
    ];

    // ---- Company names ------------------------------------------------------------------

    public static readonly IReadOnlyList<string> NameStems =
    [
        "Klang",
        "Ton",
        "Saiten",
        "Noten",
        "Akkord",
        "Takt",
        "Harmonie",
        "Resonanz",
        "Bühnen",
        "Melodie",
        "Rhythmus",
        "Bogen",
        "Tasten",
        "Holz",
        "Messing",
        "Echo",
        "Oktav",
        "Quinten",
        "Dur",
        "Fermate",
        "Kadenz",
        "Tremolo",
        "Viertel",
        "Pauken",
        "Lauten",
        "Notenschlüssel",
        "Kammerton",
        "Partitur",
    ];

    public static readonly IReadOnlyList<string> NameSuffixes =
    [
        "haus",
        "werk",
        "werkstatt",
        "manufaktur",
        "zentrum",
        "laden",
        "kontor",
        "stube",
        "atelier",
        "forum",
    ];

    public static readonly IReadOnlyList<string> EnglishStems =
    [
        "Bright",
        "Silver",
        "Blue",
        "Copper",
        "North",
        "Echo",
        "Velvet",
        "Harbor",
        "Maple",
        "Lumen",
    ];

    public static readonly IReadOnlyList<string> EnglishNouns =
    [
        "Audio",
        "Sound",
        "Soft",
        "Wave",
        "Tone",
        "Labs",
        "Records",
        "Media",
        "Studio",
        "Works",
    ];

    public static readonly IReadOnlyList<string> GermanLegalForms =
    [
        "GmbH",
        "e.K.",
        "GbR",
        "UG (haftungsbeschränkt)",
        "OHG",
        "KG",
        "",
    ];

    public static readonly IReadOnlyList<string> EnglishLegalForms =
    [
        "Ltd.",
        "LLC",
        "Inc.",
        "AG",
        "Sàrl",
    ];

    public static readonly IReadOnlyList<string> BankNameParts =
    [
        "Rheintal",
        "Hansa",
        "Elbufer",
        "Alpenland",
        "Mittelgebirgs",
        "Nordsee",
        "Spreewald",
        "Weserbergland",
    ];

    /// <summary>
    /// Fictional 8-digit German bank codes. The first digit 9 is not used by German clearing
    /// areas as far as we know; this is to be verified against the Bundesbank BLZ file
    /// during setup (DESIGN.md D14 and §11).
    /// </summary>
    public static readonly IReadOnlyList<string> FictionalBankCodes =
    [
        "90010010",
        "90020020",
        "90030030",
        "90040040",
        "90050050",
        "90060060",
        "90070070",
        "90080080",
    ];

    /// <summary>Well-known real brands and institutions that must never appear as names.</summary>
    public static readonly IReadOnlyList<string> DenyList =
    [
        "thomann",
        "just music",
        "music store",
        "musikhaus thomann",
        "session",
        "steinway",
        "yamaha",
        "roland",
        "fender",
        "gibson",
        "bechstein",
        "schott",
        "bärenreiter",
        "henle",
        "breitkopf",
        "edition peters",
        "deutsche bahn",
        "lufthansa",
        "gema",
        "gvl",
        "künstlersozialkasse",
        "sparkasse",
        "volksbank",
        "commerzbank",
        "deutsche bank",
        "postbank",
        "allianz",
        "axa",
        "ergo",
        "adobe",
        "apple",
        "steinberg",
        "ableton",
        "native instruments",
        "spotify",
        "amazon",
        "hilton",
        "marriott",
        "ibis",
        "motel one",
        "uber",
        "free now",
        "flixbus",
        "sony",
        "universal",
        "warner",
        "bmg",
        "ing",
        "dkb",
        "n26",
        "hiscox",
        "mannheimer",
        "sennheiser",
        "neumann gmbh",
        "harmonie gmbh",
    ];

    /// <summary>Whether a generated name contains a deny-listed brand (as a word or phrase).</summary>
    public static bool IsDenied(string name)
    {
        var lower = " " + name.ToLowerInvariant() + " ";
        foreach (var brand in DenyList)
        {
            var idx = lower.IndexOf(brand, StringComparison.Ordinal);
            while (idx >= 0)
            {
                var before = lower[idx - 1];
                var afterIdx = idx + brand.Length;
                var after = afterIdx < lower.Length ? lower[afterIdx] : ' ';
                if (!char.IsLetter(before) && !char.IsLetter(after))
                {
                    return true;
                }

                idx = lower.IndexOf(brand, idx + 1, StringComparison.Ordinal);
            }
        }

        return false;
    }

    // ---- Goods and services ------------------------------------------------------------

    /// <summary>Catalogue items: (description, min price, max price, VAT rate, unit).</summary>
    public static readonly IReadOnlyDictionary<
        string,
        IReadOnlyList<(string Description, double Min, double Max, decimal Rate, string Unit)>
    > Catalogue = new Dictionary<string, IReadOnlyList<(string, double, double, decimal, string)>>
    {
        ["music_shop"] =
        [
            ("Saitensatz Violine Medium", 25, 90, 0.19m, "Stk."),
            ("Kolophonium", 4, 18, 0.19m, "Stk."),
            ("Gitarrensaiten 010-046", 6, 15, 0.19m, "Satz"),
            ("Notenständer klappbar", 15, 45, 0.19m, "Stk."),
            ("Instrumentenkabel 6 m", 12, 40, 0.19m, "Stk."),
            ("Stimmgerät Clip", 9, 30, 0.19m, "Stk."),
            ("Blätter Klarinette Stärke 3", 18, 35, 0.19m, "Pkg."),
            ("Gigbag gepolstert", 40, 160, 0.19m, "Stk."),
            ("Mikrofonstativ", 25, 80, 0.19m, "Stk."),
            ("Drumsticks 5A", 8, 16, 0.19m, "Paar"),
            ("Metronom digital", 15, 50, 0.19m, "Stk."),
            ("Kopfhörer geschlossen", 60, 220, 0.19m, "Stk."),
            ("Schulterstütze", 20, 70, 0.19m, "Stk."),
            ("Ventilöl", 5, 12, 0.19m, "Fl."),
        ],
        ["instrument_dealer"] =
        [
            ("Konzertgitarre Fichte massiv", 450, 2400, 0.19m, "Stk."),
            ("Violine (Meisterinstrument)", 2500, 12000, 0.19m, "Stk."),
            ("Digitalpiano", 700, 2600, 0.19m, "Stk."),
            ("Altsaxophon", 900, 3800, 0.19m, "Stk."),
            ("Bogen Pernambuk", 600, 3200, 0.19m, "Stk."),
            ("E-Bass 5-Saiter", 650, 2100, 0.19m, "Stk."),
            ("Instrumentenkoffer", 150, 700, 0.19m, "Stk."),
        ],
        ["repair_workshop"] =
        [
            ("Neubezug Bogen", 60, 140, 0.19m, "Stk."),
            ("Stimmstock setzen", 45, 120, 0.19m, "Stk."),
            ("Generalüberholung", 180, 650, 0.19m, "pauschal"),
            ("Arbeitszeit Werkstatt", 55, 85, 0.19m, "h"),
            ("Bundierung erneuern", 160, 420, 0.19m, "pauschal"),
            ("Polster wechseln", 90, 380, 0.19m, "pauschal"),
            ("Klavierstimmung", 90, 160, 0.19m, "Stk."),
            ("Ersatzteile Kleinmaterial", 8, 60, 0.19m, "pauschal"),
        ],
        ["sheet_music_publisher"] =
        [
            ("Partitur Streichquartett", 18, 65, 0.07m, "Stk."),
            ("Klavierauszug", 15, 45, 0.07m, "Stk."),
            ("Stimmensatz Orchester", 60, 240, 0.07m, "Satz"),
            ("Etüdenband", 12, 32, 0.07m, "Stk."),
            ("Jazz Real Book", 28, 55, 0.07m, "Stk."),
            ("Leihgebühr Orchestermaterial", 80, 450, 0.19m, "pauschal"),
            ("Versandkosten", 3, 9, 0.19m, "pauschal"),
        ],
        ["software_vendor"] =
        [
            ("Notensatz-Software Jahreslizenz", 60, 300, 0.19m, "Lizenz"),
            ("DAW Upgrade", 99, 399, 0.19m, "Lizenz"),
            ("Sample Library", 49, 499, 0.19m, "Lizenz"),
            ("Cloud-Speicher 1 Jahr", 30, 120, 0.19m, "Abo"),
            ("Plugin Bundle", 79, 349, 0.19m, "Lizenz"),
        ],
        ["studio"] =
        [
            ("Studiomiete Tag", 250, 900, 0.19m, "Tag"),
            ("Tontechniker", 35, 70, 0.19m, "h"),
            ("Mischung pro Titel", 120, 450, 0.19m, "Titel"),
            ("Mastering pro Titel", 50, 150, 0.19m, "Titel"),
            ("Studiomiete Stunde", 35, 90, 0.19m, "h"),
        ],
        ["rehearsal_room"] =
        [
            ("Proberaummiete Monat", 120, 450, 0.19m, "Monat"),
            ("Proberaum Stunde", 8, 25, 0.19m, "h"),
            ("Nebenkosten", 15, 60, 0.19m, "pauschal"),
        ],
        ["travel"] =
        [
            ("Fahrkarte 2. Klasse", 19, 149, 0.07m, "Stk."),
            ("Sitzplatzreservierung", 4, 9, 0.07m, "Stk."),
            ("Fahrradmitnahme", 6, 12, 0.07m, "Stk."),
            ("Fahrkarte 1. Klasse", 49, 249, 0.07m, "Stk."),
        ],
        ["hotel"] =
        [
            ("Übernachtung Einzelzimmer", 59, 149, 0.07m, "Nacht"),
            ("Frühstück", 9, 22, 0.19m, "Stk."),
            ("Parken", 8, 25, 0.19m, "Tag"),
            ("City Tax", 2, 8, 0.0m, "Nacht"),
        ],
        ["taxi"] = [("Taxifahrt", 9, 65, 0.07m, "Fahrt")],
        ["electronics"] =
        [
            ("Audio-Interface", 120, 900, 0.19m, "Stk."),
            ("Laptop", 900, 2400, 0.19m, "Stk."),
            ("Studiomonitor", 150, 700, 0.19m, "Stk."),
            ("USB-Mikrofon", 80, 300, 0.19m, "Stk."),
            ("Festplatte extern 2 TB", 60, 140, 0.19m, "Stk."),
        ],
        ["telecom"] =
        [
            ("Mobilfunk Grundgebühr", 15, 45, 0.19m, "Monat"),
            ("Internet-Anschluss Monatspauschale", 30, 55, 0.19m, "Monat"),
            ("Datenvolumen Zusatzpaket", 5, 15, 0.19m, "Stk."),
            ("Verbindungen Ausland", 2, 20, 0.19m, "pauschal"),
        ],
        ["fuel_station"] =
        [
            ("Super E10", 45, 95, 0.19m, "Füllung"),
            ("Diesel", 45, 95, 0.19m, "Füllung"),
            ("Scheibenreiniger", 4, 9, 0.19m, "Stk."),
            ("Autowäsche", 8, 18, 0.19m, "Stk."),
        ],
        ["office_supplies"] =
        [
            ("Druckerpapier A4, 500 Blatt", 4, 9, 0.19m, "Pkg."),
            ("Tonerkartusche", 30, 95, 0.19m, "Stk."),
            ("Briefumschläge DIN lang", 3, 8, 0.19m, "Pkg."),
            ("Ordner breit", 2, 5, 0.19m, "Stk."),
            ("Notenmappe", 6, 18, 0.19m, "Stk."),
        ],
        ["print_shop"] =
        [
            ("Flyer DIN A6, 500 Stk.", 25, 90, 0.19m, "Auftrag"),
            ("Plakat DIN A2", 8, 30, 0.19m, "Stk."),
            ("Visitenkarten 250 Stk.", 20, 60, 0.19m, "Auftrag"),
            ("Pressefotos Shooting", 150, 600, 0.19m, "pauschal"),
        ],
    };

    /// <summary>Supplier categories with the purpose of their sales and the default document class.</summary>
    public static readonly IReadOnlyList<(
        string Category,
        Schema.Purpose Purpose,
        bool IssuesReceipts,
        double Weight
    )> SupplierCategories =
    [
        ("music_shop", Schema.Purpose.Accessories, true, 3),
        ("instrument_dealer", Schema.Purpose.Instrument, false, 1.2),
        ("repair_workshop", Schema.Purpose.Repair, false, 1.5),
        ("sheet_music_publisher", Schema.Purpose.SheetMusic, false, 1.5),
        ("software_vendor", Schema.Purpose.Software, false, 1.2),
        ("studio", Schema.Purpose.StudioRental, false, 1),
        ("rehearsal_room", Schema.Purpose.RehearsalRental, false, 1),
        ("travel", Schema.Purpose.Travel, true, 1.5),
        ("hotel", Schema.Purpose.Accommodation, true, 1.5),
        ("taxi", Schema.Purpose.Travel, true, 1),
        ("electronics", Schema.Purpose.Mixed, true, 0.8),
        ("print_shop", Schema.Purpose.Advertising, false, 0.8),
        ("telecom", Schema.Purpose.Office, false, 1.2),
        ("fuel_station", Schema.Purpose.Travel, true, 1.2),
        ("office_supplies", Schema.Purpose.Office, true, 0.8),
    ];

    public static readonly IReadOnlyList<string> WorkTitles =
    [
        "Abendlied",
        "Nachtstück",
        "Blaue Stunde",
        "Herbstwind",
        "Lichtspiel",
        "Am Fluss",
        "Morgenrot",
        "Kleine Suite",
        "Tanz der Schatten",
        "Stadtlichter",
        "Zwischenräume",
        "Nordwärts",
        "Sommerregen",
        "Ballade in Grau",
        "Fünf Miniaturen",
        "Glasperlen",
        "Weite",
        "Ostinato",
        "Echo der Berge",
        "Rückkehr",
    ];

    public static readonly IReadOnlyList<string> Venues =
    [
        "Kulturzentrum",
        "Jazzkeller",
        "Kammermusiksaal",
        "Stadthalle",
        "Klosterkirche",
        "Kulturbahnhof",
        "Theater am Park",
        "Musikclub",
        "Bürgerhaus",
        "Festsaal",
    ];

    public static readonly IReadOnlyList<string> PrivatePurposes =
    [
        "Lebensmittel",
        "Miete Wohnung",
        "Drogerie",
        "Kleidung",
        "Restaurant",
        "Kino",
        "Strom",
        "Mobilfunk privat",
    ];
}
