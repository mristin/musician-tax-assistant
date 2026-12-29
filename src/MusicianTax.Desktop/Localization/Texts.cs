namespace MusicianTax.Desktop.Localization;

/// <summary>
/// Every user-visible text of the desktop application in one language, read from
/// <c>Languages/&lt;code&gt;.json</c> (see CONTRIBUTING.md, translator guide). The
/// properties name the keys; the English text is in each summary. A plain text may hold
/// <c>{0}</c> placeholders (<see cref="Localizer.Format"/>); a <see cref="PluralText"/>
/// has one form per plural category of the language (<see cref="Localizer.Plural"/>).
/// The tax draft itself (headings, positions, VAT table) stays German and is not here.
/// </summary>
public sealed class Texts
{
    // Toolbar, window and status line

    /// <summary>offline · local</summary>
    public string OfflineBadge { get; init; } = "";

    /// <summary>No archive open</summary>
    public string NoArchiveOpen { get; init; } = "";

    /// <summary>Open or create archive…</summary>
    public string OpenArchive { get; init; } = "";

    /// <summary>An archive is a folder; an empty folder becomes a new archive.</summary>
    public string OpenArchiveTip { get; init; } = "";

    /// <summary>Import documents…</summary>
    public string Import { get; init; } = "";

    /// <summary>PDF files and XML e-invoices; scans are read by OCR.</summary>
    public string ImportTip { get; init; } = "";

    /// <summary>Export list…</summary>
    public string Export { get; init; } = "";

    /// <summary>The document list as an XLSX or CSV file.</summary>
    public string ExportTip { get; init; } = "";

    /// <summary>Back up…</summary>
    public string Backup { get; init; } = "";

    /// <summary>A ZIP file with the database, the originals, the named copies and the user profile.</summary>
    public string BackupTip { get; init; } = "";

    /// <summary>Restore…</summary>
    public string Restore { get; init; } = "";

    /// <summary>Restores an archive from a backup ZIP file. The backup is checked first; an archive that is replaced is kept as a safety copy.</summary>
    public string RestoreTip { get; init; } = "";

    /// <summary>Language of the interface (the tax draft stays German)</summary>
    public string LanguageTip { get; init; } = "";

    /// <summary>Everything stays on this computer: no network, no cloud.</summary>
    public string Ready { get; init; } = "";

    /// <summary>{0} documents</summary>
    public PluralText DocumentCount { get; init; } = PluralText.Empty;

    /// <summary>{0} · {1} to review</summary>
    public string Counts { get; init; } = "";

    /// <summary>To review: {0} of {1}</summary>
    public string TabReview { get; init; } = "";

    /// <summary>Payments</summary>
    public string TabPayments { get; init; } = "";

    /// <summary>Tax draft</summary>
    public string TabTaxDraft { get; init; } = "";

    /// <summary>Audit log</summary>
    public string TabAudit { get; init; } = "";

    // Language chooser (first start)

    /// <summary>Choose your language</summary>
    public string ChooserTitle { get; init; } = "";

    /// <summary>The interface will be shown in this language. You can change it at any time with the globe in the toolbar. The tax draft is always German.</summary>
    public string ChooserText { get; init; } = "";

    /// <summary>Continue</summary>
    public string ChooserContinue { get; init; } = "";

    /// <summary>The language choice could not be saved ({0}); it applies until the application is closed.</summary>
    public string SettingsNotSaved { get; init; } = "";

    // Welcome page

    /// <summary>Your documents, your computer</summary>
    public string WelcomeTitle { get; init; } = "";

    /// <summary>Musician Tax Assistant reads invoices, receipts, bank statements, royalty statements and letters, extracts what the tax return needs, matches documents with payments and prepares a draft of the EÜR. It works offline: documents never leave this computer, and no AI service is called.</summary>
    public string WelcomeText { get; init; } = "";

    /// <summary>An archive is a folder: originals are stored unchanged, named copies are added next to them, and every change goes into an audit log.</summary>
    public string WelcomeArchive { get; init; } = "";

    /// <summary>The models were trained on synthetic documents only; check every value. Tax drafts are never for filing.</summary>
    public string WelcomeWarning { get; init; } = "";

    /// <summary>Models: {0}</summary>
    public string ModelsFound { get; init; } = "";

    /// <summary>Models: {0} (OCR off)</summary>
    public string ModelsOcrOff { get; init; } = "";

    /// <summary>No models found: start with --models &lt;dir&gt;.</summary>
    public string ModelsMissing { get; init; } = "";

    // Archive, import, export and backup

    /// <summary>Open or create an archive (an empty folder creates one)</summary>
    public string DialogOpenArchive { get; init; } = "";

    /// <summary>Import documents</summary>
    public string DialogImport { get; init; } = "";

    /// <summary>PDF and XML e-invoices</summary>
    public string DialogImportFilter { get; init; } = "";

    /// <summary>Export the document list</summary>
    public string DialogExport { get; init; } = "";

    /// <summary>Back up the archive</summary>
    public string DialogBackup { get; init; } = "";

    /// <summary>Save the tax draft</summary>
    public string DialogSaveDraft { get; init; } = "";

    /// <summary>documents.xlsx</summary>
    public string ExportFileName { get; init; } = "";

    /// <summary>archive-backup.zip</summary>
    public string BackupFileName { get; init; } = "";

    /// <summary>Loading the models…</summary>
    public string BusyLoadingModels { get; init; } = "";

    /// <summary>Archive {0} opened.</summary>
    public string ArchiveOpened { get; init; } = "";

    /// <summary>Importing {0} of {1}: {2} (scans are read by OCR and take longer)</summary>
    public string BusyImporting { get; init; } = "";

    /// <summary>Added: {0}, already in the archive: {1}, failed: {2}.</summary>
    public string Imported { get; init; } = "";

    /// <summary>{0} Last error: {1}</summary>
    public string ImportedLastError { get; init; } = "";

    /// <summary>Exporting…</summary>
    public string BusyExporting { get; init; } = "";

    /// <summary>Document list exported to {0}.</summary>
    public string Exported { get; init; } = "";

    /// <summary>Backing up…</summary>
    public string BusyBackingUp { get; init; } = "";

    /// <summary>Backup written to {0} (database, originals, named copies and user profile).</summary>
    public string BackedUp { get; init; } = "";

    /// <summary>Choose the backup to restore</summary>
    public string DialogRestore { get; init; } = "";

    /// <summary>Backups (ZIP)</summary>
    public string DialogRestoreFilter { get; init; } = "";

    /// <summary>Folder for the restored archive (a new or empty folder, or an archive to replace)</summary>
    public string DialogRestoreTarget { get; init; } = "";

    /// <summary>Checking the backup…</summary>
    public string BusyCheckingBackup { get; init; } = "";

    /// <summary>Restoring the backup…</summary>
    public string BusyRestoring { get; init; } = "";

    /// <summary>Replace the archive?</summary>
    public string RestoreConfirmTitle { get; init; } = "";

    /// <summary>The archive in {0} ({1}) will be replaced by the backup {2} ({3}). The current archive is not deleted: it is first moved aside, unchanged, as a safety copy in the same parent folder.</summary>
    public string RestoreConfirmText { get; init; } = "";

    /// <summary>number of documents unknown</summary>
    public string DocumentCountUnknown { get; init; } = "";

    /// <summary>Replace</summary>
    public string RestoreReplace { get; init; } = "";

    /// <summary>Cancel</summary>
    public string Cancel { get; init; } = "";

    /// <summary>Restore cancelled; nothing was changed.</summary>
    public string RestoreCancelled { get; init; } = "";

    /// <summary>Backup {0} restored and checked: {1} in {2}.</summary>
    public string Restored { get; init; } = "";

    /// <summary>{0} The previous archive is kept unchanged in {1}.</summary>
    public string RestoredSafetyCopy { get; init; } = "";

    /// <summary>Not restored, nothing was changed: {0}</summary>
    public string RestoreFailed { get; init; } = "";

    /// <summary>{0} is not a backup of an archive.</summary>
    public string BackupNotABackup { get; init; } = "";

    /// <summary>The backup was made by a newer version of this program (archive version {0}; this version supports up to {1}). Please update the program.</summary>
    public string BackupNewerVersion { get; init; } = "";

    /// <summary>The backup is damaged: its database fails the integrity check.</summary>
    public string BackupDamagedDatabase { get; init; } = "";

    /// <summary>The backup is damaged: the original of document #{0} is missing or changed.</summary>
    public string BackupDamagedOriginal { get; init; } = "";

    /// <summary>{0} is neither empty nor an archive. Choose a new or empty folder, or an archive to replace.</summary>
    public string RestoreTargetNotEmpty { get; init; } = "";

    /// <summary>Access denied.</summary>
    public string ErrorAccessDenied { get; init; } = "";

    /// <summary>Something went wrong ({0}).</summary>
    public string ErrorUnexpected { get; init; } = "";

    /// <summary>No models found. Start the application with --models &lt;dir&gt;.</summary>
    public string ErrorNoModels { get; init; } = "";

    // Review

    /// <summary>Review queue</summary>
    public string QueueTitle { get; init; } = "";

    /// <summary>Riskiest first: calibrated confidence of the values, failed checks and uncertain classes.</summary>
    public string QueueHint { get; init; } = "";

    /// <summary>Show reviewed documents</summary>
    public string ShowReviewed { get; init; } = "";

    /// <summary>reviewed</summary>
    public string QueueReviewed { get; init; } = "";

    /// <summary>risk {0}</summary>
    public string QueueRisk { get; init; } = "";

    /// <summary>Class</summary>
    public string ClassLabel { get; init; } = "";

    /// <summary>Reviewed</summary>
    public string RiskReviewed { get; init; } = "";

    /// <summary>Risk {0} (calibrated)</summary>
    public string RiskCalibrated { get; init; } = "";

    /// <summary>Risk {0} (uncalibrated)</summary>
    public string RiskUncalibrated { get; init; } = "";

    /// <summary>best guess: {0}</summary>
    public string SummaryBestGuess { get; init; } = "";

    /// <summary>e-invoice</summary>
    public string SummaryEInvoice { get; init; } = "";

    /// <summary>original: {0}</summary>
    public string SummaryOriginal { get; init; } = "";

    /// <summary>{0} line items</summary>
    public PluralText TablesLineItems { get; init; } = PluralText.Empty;

    /// <summary>{0} VAT rows</summary>
    public PluralText TablesVatRows { get; init; } = PluralText.Empty;

    /// <summary>{0} statement lines</summary>
    public PluralText TablesStatementLines { get; init; } = PluralText.Empty;

    /// <summary>An XML e-invoice: the values come from its fields; there is no page to show.</summary>
    public string NoPreviewEInvoice { get; init; } = "";

    /// <summary>No preview for this file.</summary>
    public string NoPreview { get; init; } = "";

    /// <summary>Edit a value to correct it (empty = not on the document). Confirming saves it, marks the document reviewed and teaches its layout.</summary>
    public string EditHint { get; init; } = "";

    /// <summary>Confirm and next</summary>
    public string Confirm { get; init; } = "";

    /// <summary>Skip</summary>
    public string Skip { get; init; } = "";

    /// <summary>Undo edits</summary>
    public string UndoEdits { get; init; } = "";

    /// <summary>Extracting the fields for the new class…</summary>
    public string BusyChangingClass { get; init; } = "";

    /// <summary>Document {0} is now: {1}.</summary>
    public string ClassChanged { get; init; } = "";

    /// <summary>Confirming…</summary>
    public string BusyConfirming { get; init; } = "";

    /// <summary>Saving corrections…</summary>
    public string BusySavingCorrections { get; init; } = "";

    /// <summary>Document {0} confirmed.</summary>
    public string Confirmed { get; init; } = "";

    /// <summary>Document {0}: corrections saved ({1}); its template learned them.</summary>
    public string Corrected { get; init; } = "";

    // Line items of the document under review (D43)

    /// <summary>Line items (Rechnungspositionen)</summary>
    public string LineItemsTitle { get; init; } = "";

    /// <summary>Edit, add or delete lines; confirming saves them with the other corrections. A purpose per line splits the document in the tax draft.</summary>
    public string LineItemsHint { get; init; } = "";

    /// <summary>No line items were read.</summary>
    public string LineItemsNone { get; init; } = "";

    /// <summary>Add line</summary>
    public string LineAdd { get; init; } = "";

    /// <summary>Delete</summary>
    public string LineDelete { get; init; } = "";

    /// <summary>Line {0}</summary>
    public string LineNumber { get; init; } = "";

    /// <summary>Description</summary>
    public string LineDescription { get; init; } = "";

    /// <summary>Quantity</summary>
    public string LineQuantity { get; init; } = "";

    /// <summary>Unit price</summary>
    public string LineUnitPrice { get; init; } = "";

    /// <summary>VAT rate</summary>
    public string LineVatRate { get; init; } = "";

    /// <summary>Line total</summary>
    public string LineTotal { get; init; } = "";

    /// <summary>Purpose</summary>
    public string LinePurpose { get; init; } = "";

    /// <summary>Same as the document</summary>
    public string LinePurposeDocument { get; init; } = "";

    /// <summary>none</summary>
    public string LineVatNone { get; init; } = "";

    /// <summary>Line {0}: quantity × unit price = {1}, but the line total is {2}.</summary>
    public string LineWarningProduct { get; init; } = "";

    /// <summary>The lines add up to {0}; the net total is {1}, the gross total {2}.</summary>
    public string LineWarningSum { get; init; } = "";

    /// <summary>Net + VAT of the lines do not add up to the gross total: the VAT of the lines is {0}, that of the document {1}.</summary>
    public string LineWarningVat { get; init; } = "";

    /// <summary>Line {0}: no line total.</summary>
    public string LineWarningNoTotal { get; init; } = "";

    /// <summary>{0}: not a valid value: {1}</summary>
    public string LineErrorInvalid { get; init; } = "";

    /// <summary>A line needs a line total.</summary>
    public string LineErrorNoTotal { get; init; } = "";

    /// <summary>Correct the marked lines before confirming.</summary>
    public string LineErrorsBlock { get; init; } = "";

    // Business share of an expense used privately too (D48)

    /// <summary>Business share (betrieblicher Anteil)</summary>
    public string BusinessShareLabel { get; init; } = "";

    /// <summary>For a purchase also used privately (a laptop, a phone): the share of business use in percent. Only this share of the net amount and the input VAT (Vorsteuer) counts in the tax draft; below 10% no input VAT counts. Empty: all of it counts. A document with the purpose “mixed” also needs a purpose for its lines.</summary>
    public string BusinessShareHint { get; init; } = "";

    /// <summary>Enter a whole number from 0 to 100.</summary>
    public string BusinessShareError { get; init; } = "";

    // User profile (S30)

    /// <summary>Profile</summary>
    public string TabProfile { get; init; } = "";

    /// <summary>Your profile</summary>
    public string ProfileTitle { get; init; } = "";

    /// <summary>Your names, IBANs, VAT IDs and tax numbers tell income from expenses: an invoice that names you as its issuer is income. The profile is kept in the archive folder (profile.json) and stays on this computer.</summary>
    public string ProfileHint { get; init; } = "";

    /// <summary>Saving decides income or expense again for the documents not yet reviewed; reviewed documents stay as you confirmed them.</summary>
    public string ProfileApplyHint { get; init; } = "";

    /// <summary>This archive has no profile yet. Enter your details and save to create one.</summary>
    public string ProfileMissing { get; init; } = "";

    /// <summary>One entry per line.</summary>
    public string ProfileOnePerLine { get; init; } = "";

    /// <summary>Names (your name, trading or band names, as printed)</summary>
    public string ProfileNames { get; init; } = "";

    /// <summary>IBANs of your accounts</summary>
    public string ProfileIbans { get; init; } = "";

    /// <summary>VAT IDs (USt‑IdNr.)</summary>
    public string ProfileVatIds { get; init; } = "";

    /// <summary>Tax numbers (Steuernummer)</summary>
    public string ProfileTaxNumbers { get; init; } = "";

    /// <summary>Save profile</summary>
    public string ProfileSave { get; init; } = "";

    /// <summary>Changes not saved yet.</summary>
    public string ProfileUnsaved { get; init; } = "";

    /// <summary>Not a name (no letter): {0}</summary>
    public string ProfileErrorName { get; init; } = "";

    /// <summary>Not a valid IBAN (check digits, length or characters): {0}</summary>
    public string ProfileErrorIban { get; init; } = "";

    /// <summary>Not a valid VAT ID (USt‑IdNr.); a German one is DE and 9 digits: {0}</summary>
    public string ProfileErrorVatId { get; init; } = "";

    /// <summary>Not a valid tax number (Steuernummer); only digits, spaces, / and -: {0}</summary>
    public string ProfileErrorTaxNumber { get; init; } = "";

    /// <summary>Correct the marked entries to save the profile.</summary>
    public string ProfileErrorsBlock { get; init; } = "";

    /// <summary>The profile is empty: invoices cannot be told apart as income or expenses.</summary>
    public string ProfileWarningEmpty { get; init; } = "";

    /// <summary>No name: an invoice is recognised as yours only by an IBAN, a VAT ID or a tax number.</summary>
    public string ProfileWarningNoName { get; init; } = "";

    /// <summary>Entered twice, saved once: {0}</summary>
    public string ProfileWarningDuplicate { get; init; } = "";

    /// <summary>A tax number (Steuernummer) usually has 10 to 13 digits: {0}</summary>
    public string ProfileWarningTaxNumberDigits { get; init; } = "";

    /// <summary>Profile saved. Unreviewed documents decided again: {0}</summary>
    public string ProfileSaved { get; init; } = "";

    /// <summary>Saving the profile…</summary>
    public string BusySavingProfile { get; init; } = "";

    // Field states

    /// <summary>ambiguous: {0}</summary>
    public string HintAmbiguous { get; init; } = "";

    /// <summary>printed but illegible</summary>
    public string HintIllegible { get; init; } = "";

    /// <summary>not found</summary>
    public string HintNotFound { get; init; } = "";

    /// <summary>confidence {0}</summary>
    public string HintConfidence { get; init; } = "";

    /// <summary>score {0}</summary>
    public string HintScore { get; init; } = "";

    /// <summary>entered by you</summary>
    public string HintEntered { get; init; } = "";

    // Field labels

    /// <summary>Document number</summary>
    public string FieldDocumentNumber { get; init; } = "";

    /// <summary>Document date</summary>
    public string FieldDocumentDate { get; init; } = "";

    /// <summary>Service period from</summary>
    public string FieldServicePeriodStart { get; init; } = "";

    /// <summary>Service period to</summary>
    public string FieldServicePeriodEnd { get; init; } = "";

    /// <summary>Due date</summary>
    public string FieldDueDate { get; init; } = "";

    /// <summary>Issuer</summary>
    public string FieldIssuerName { get; init; } = "";

    /// <summary>Issuer VAT ID</summary>
    public string FieldIssuerVatId { get; init; } = "";

    /// <summary>Issuer tax number</summary>
    public string FieldIssuerTaxNumber { get; init; } = "";

    /// <summary>Issuer IBAN</summary>
    public string FieldIssuerIban { get; init; } = "";

    /// <summary>Recipient</summary>
    public string FieldRecipientName { get; init; } = "";

    /// <summary>Currency</summary>
    public string FieldCurrency { get; init; } = "";

    /// <summary>Net total</summary>
    public string FieldNetTotal { get; init; } = "";

    /// <summary>VAT total</summary>
    public string FieldVatTotal { get; init; } = "";

    /// <summary>Gross total</summary>
    public string FieldGrossTotal { get; init; } = "";

    /// <summary>Printed VAT statement</summary>
    public string FieldPrintedVatTreatment { get; init; } = "";

    /// <summary>Payment reference</summary>
    public string FieldPaymentReference { get; init; } = "";

    /// <summary>Account IBAN</summary>
    public string FieldAccountIban { get; init; } = "";

    /// <summary>Opening balance</summary>
    public string FieldOpeningBalance { get; init; } = "";

    /// <summary>Closing balance</summary>
    public string FieldClosingBalance { get; init; } = "";

    // Document classes

    /// <summary>Invoice</summary>
    public string ClassInvoice { get; init; } = "";

    /// <summary>Receipt</summary>
    public string ClassReceipt { get; init; } = "";

    /// <summary>Bank statement</summary>
    public string ClassBankStatement { get; init; } = "";

    /// <summary>Contract</summary>
    public string ClassContract { get; init; } = "";

    /// <summary>Royalty statement</summary>
    public string ClassRoyaltyStatement { get; init; } = "";

    /// <summary>Insurance</summary>
    public string ClassInsurance { get; init; } = "";

    /// <summary>Official letter</summary>
    public string ClassAdministrative { get; init; } = "";

    /// <summary>Out of scope</summary>
    public string ClassUnknown { get; init; } = "";

    // Document subtypes

    /// <summary>incoming invoice</summary>
    public string SubtypeInvoiceIncoming { get; init; } = "";

    /// <summary>outgoing invoice</summary>
    public string SubtypeInvoiceOutgoing { get; init; } = "";

    /// <summary>supplier credit note</summary>
    public string SubtypeCreditNoteIncoming { get; init; } = "";

    /// <summary>cancellation</summary>
    public string SubtypeCancellation { get; init; } = "";

    /// <summary>self-billing statement (Gutschrift)</summary>
    /// <remarks>Issued by the customer (agency, platform) under § 14 Abs. 2 UStG; not a correction.</remarks>
    public string SubtypeCreditNote { get; init; } = "";

    /// <summary>till receipt</summary>
    public string SubtypeTillReceipt { get; init; } = "";

    /// <summary>hotel bill</summary>
    public string SubtypeHotelFolio { get; init; } = "";

    /// <summary>taxi receipt</summary>
    public string SubtypeTaxiReceipt { get; init; } = "";

    /// <summary>travel ticket</summary>
    public string SubtypeTravelTicket { get; init; } = "";

    /// <summary>performance contract</summary>
    public string SubtypePerformanceContract { get; init; } = "";

    /// <summary>teaching agreement</summary>
    public string SubtypeTeachingAgreement { get; init; } = "";

    /// <summary>account statement</summary>
    public string SubtypeAccountStatement { get; init; } = "";

    /// <summary>contribution notice</summary>
    public string SubtypeContributionNotice { get; init; } = "";

    /// <summary>distribution statement</summary>
    public string SubtypeDistributionStatement { get; init; } = "";

    /// <summary>premium notice</summary>
    public string SubtypePremiumNotice { get; init; } = "";

    /// <summary>policy schedule</summary>
    public string SubtypePolicySchedule { get; init; } = "";

    /// <summary>instruments</summary>
    public string PurposeInstrument { get; init; } = "";

    /// <summary>accessories</summary>
    public string PurposeAccessories { get; init; } = "";

    /// <summary>repairs and maintenance</summary>
    public string PurposeRepair { get; init; } = "";

    /// <summary>sheet music</summary>
    public string PurposeSheetMusic { get; init; } = "";

    /// <summary>studio rent</summary>
    public string PurposeStudioRental { get; init; } = "";

    /// <summary>rehearsal room rent</summary>
    public string PurposeRehearsalRental { get; init; } = "";

    /// <summary>travel costs</summary>
    public string PurposeTravel { get; init; } = "";

    /// <summary>accommodation</summary>
    public string PurposeAccommodation { get; init; } = "";

    /// <summary>teaching fees</summary>
    public string PurposeTeachingIncome { get; init; } = "";

    /// <summary>performance fees</summary>
    public string PurposePerformanceFee { get; init; } = "";

    /// <summary>royalties and licence fees</summary>
    public string PurposeRoyalties { get; init; } = "";

    /// <summary>agency commission</summary>
    public string PurposeBookingCommission { get; init; } = "";

    /// <summary>software and licences</summary>
    public string PurposeSoftware { get; init; } = "";

    /// <summary>advertising</summary>
    public string PurposeAdvertising { get; init; } = "";

    /// <summary>telecommunications and office supplies</summary>
    public string PurposeOffice { get; init; } = "";

    /// <summary>third-party services</summary>
    public string PurposeSubcontractor { get; init; } = "";

    /// <summary>insurance</summary>
    public string PurposeInsurance { get; init; } = "";

    /// <summary>social insurance</summary>
    public string PurposeSocialInsurance { get; init; } = "";

    /// <summary>payment to the tax office</summary>
    public string PurposeTaxOffice { get; init; } = "";

    /// <summary>private</summary>
    public string PurposePrivate { get; init; } = "";

    /// <summary>mixed</summary>
    public string PurposeMixed { get; init; } = "";

    /// <summary>unknown</summary>
    public string PurposeUnknown { get; init; } = "";

    /// <summary>income</summary>
    public string DirectionIncome { get; init; } = "";

    /// <summary>expense</summary>
    public string DirectionExpense { get; init; } = "";

    // Printed VAT statements

    /// <summary>VAT shown</summary>
    public string VatStandard { get; init; } = "";

    /// <summary>small business, no VAT (§ 19 UStG)</summary>
    public string VatSmallBusinessNoVat { get; init; } = "";

    /// <summary>exempt teaching (§ 4 Nr. 21 UStG)</summary>
    public string VatExemptTeaching { get; init; } = "";

    /// <summary>exempt cultural service (§ 4 Nr. 20 UStG)</summary>
    public string VatExemptCultural { get; init; } = "";

    /// <summary>exempt letting of rooms (§ 4 Nr. 12 UStG)</summary>
    public string VatExemptRent { get; init; } = "";

    /// <summary>reverse charge</summary>
    public string VatReverseCharge { get; init; } = "";

    /// <summary>nothing stated</summary>
    public string VatNotStated { get; init; } = "";

    /// <summary>insurance tax instead of VAT</summary>
    public string VatInsuranceTax { get; init; } = "";

    // Review reasons and checks

    /// <summary>No user profile: income or expense is guessed</summary>
    public string ReasonNoProfile { get; init; } = "";

    /// <summary>Looks like no tax document (out of scope)</summary>
    public string ReasonOutOfScope { get; init; } = "";

    /// <summary>Uncertain class</summary>
    public string ReasonUncertainClass { get; init; } = "";

    /// <summary>Uncertain subtype</summary>
    public string ReasonUncertainSubtype { get; init; } = "";

    /// <summary>Uncertain purpose</summary>
    public string ReasonUncertainPurpose { get; init; } = "";

    /// <summary>Uncertain: {0}</summary>
    /// <remarks><c>{0}</c> is a field name of unknown grammatical gender.</remarks>
    public string ReasonUncertain { get; init; } = "";

    /// <summary>Printed VAT statement: {0}</summary>
    public string ReasonVatStatement { get; init; } = "";

    /// <summary>PDF and embedded e-invoice disagree</summary>
    public string ReasonEInvoiceDiscrepancies { get; init; } = "";

    /// <summary>{0}: from the XML, not found in the PDF</summary>
    public string ReasonEInvoiceNotLocated { get; init; } = "";

    /// <summary>{0}: found although no value is expected</summary>
    public string ReasonNotApplicableFound { get; init; } = "";

    /// <summary>{0}: low score</summary>
    public string ReasonLowScore { get; init; } = "";

    /// <summary>{0}: several readings</summary>
    public string ReasonAmbiguous { get; init; } = "";

    /// <summary>{0}: illegible</summary>
    public string ReasonIllegible { get; init; } = "";

    /// <summary>Check failed: {0}</summary>
    public string ReasonCheckFailed { get; init; } = "";

    /// <summary>VAT row: rate found in the row by matching net and VAT</summary>
    public string ReasonRateFromRow { get; init; } = "";

    /// <summary>Statement lines: amounts worked out from the running balance</summary>
    public string ReasonAmountFromBalance { get; init; } = "";

    /// <summary>Possibly used privately too (gemischte Nutzung): enter the business share and a purpose for the lines</summary>
    public string ReasonMixedUse { get; init; } = "";

    /// <summary>net + VAT ≠ gross</summary>
    public string CheckNetVatGross { get; init; } = "";

    /// <summary>line items do not add up to the net total</summary>
    public string CheckLinesSum { get; init; } = "";

    /// <summary>quantity × unit price ≠ line total</summary>
    public string CheckLineProduct { get; init; } = "";

    /// <summary>VAT charged although the document says none is</summary>
    public string CheckVatStatement { get; init; } = "";

    /// <summary>VAT rows do not add up to the totals</summary>
    public string CheckVatGroupsSum { get; init; } = "";

    /// <summary>VAT row: rate × net ≠ VAT</summary>
    public string CheckGroupRate { get; init; } = "";

    /// <summary>VAT row: net + VAT ≠ gross</summary>
    public string CheckGroupSum { get; init; } = "";

    /// <summary>dates in the wrong order</summary>
    public string CheckPeriodOrder { get; init; } = "";

    /// <summary>amounts in more than one currency</summary>
    public string CheckCurrency { get; init; } = "";

    /// <summary>VAT matches neither 7% nor 19%</summary>
    public string CheckVatRate { get; init; } = "";

    /// <summary>opening balance + statement lines ≠ closing balance</summary>
    public string CheckStatementBalance { get; init; } = "";

    // Payments

    /// <summary>Documents and payments</summary>
    public string PaymentsTitle { get; init; } = "";

    /// <summary>Match again</summary>
    public string MatchAgain { get; init; } = "";

    /// <summary>Documents</summary>
    public string PaymentsDocuments { get; init; } = "";

    /// <summary>Payment on the bank statement</summary>
    public string PaymentsPaidBy { get; init; } = "";

    /// <summary>Match</summary>
    public string PaymentsMatch { get; init; } = "";

    /// <summary>score {0}</summary>
    public string PaymentsScore { get; init; } = "";

    /// <summary>No payment found</summary>
    public string PaymentsNoPayment { get; init; } = "";

    /// <summary>Unpaid, paid in cash or from another account, or the statement is missing.</summary>
    public string PaymentsNoPaymentHint { get; init; } = "";

    /// <summary>Statement lines without a document</summary>
    public string PaymentsUnmatched { get; init; } = "";

    /// <summary>Import the invoice or receipt, if there is one.</summary>
    public string PaymentsUnmatchedHint { get; init; } = "";

    /// <summary>Open an archive to match documents with payments.</summary>
    public string PaymentsOpenArchive { get; init; } = "";

    /// <summary>The reconciler model is missing (models/reconciler).</summary>
    public string PaymentsNoReconciler { get; init; } = "";

    /// <summary>Matching documents with payments…</summary>
    public string BusyMatching { get; init; } = "";

    /// <summary>No bank statement in the archive: import one to find payments.</summary>
    public string PaymentsNoStatement { get; init; } = "";

    /// <summary>{0} documents matched to payments</summary>
    /// <remarks>Counts documents, not statement lines.</remarks>
    public PluralText PaymentsMatched { get; init; } = PluralText.Empty;

    /// <summary>{0} documents without a payment</summary>
    public PluralText PaymentsUnpaid { get; init; } = PluralText.Empty;

    /// <summary>{0} statement lines without a document</summary>
    public PluralText PaymentsUnmatchedLines { get; init; } = PluralText.Empty;

    /// <summary>from {0} bank statements</summary>
    public PluralText PaymentsFromStatements { get; init; } = PluralText.Empty;

    /// <summary>{0}, {1}, {2} ({3}). Matches are suggestions; check them.</summary>
    public string PaymentsSummary { get; init; } = "";

    /// <summary>one payment</summary>
    public string MatchOneToOne { get; init; } = "";

    /// <summary>partial payments</summary>
    public string MatchPartial { get; init; } = "";

    /// <summary>combined transfer</summary>
    public string MatchCombined { get; init; } = "";

    // Tax draft (the draft itself stays German)

    /// <summary>Draft only – not for filing with the tax office.</summary>
    public string DraftNotForFiling { get; init; } = "";

    /// <summary>Mapping {0} version {1}, status {2}. Amounts in EUR, from models trained on synthetic data; a tax adviser must check every figure.</summary>
    public string DraftMapping { get; init; } = "";

    /// <summary>reviewed (the status of the tax mapping in <see cref="DraftMapping"/>)</summary>
    public string DraftMappingReviewed { get; init; } = "";

    /// <summary>unreviewed (the status of the tax mapping in <see cref="DraftMapping"/>)</summary>
    public string DraftMappingUnreviewed { get; init; } = "";

    /// <summary>mixed (a VAT rate in the tax draft's VAT table: the amounts fit no single rate)</summary>
    public string DraftRateMixed { get; init; } = "";

    /// <summary>unknown (a VAT rate in the tax draft's VAT table: the document's VAT is unknown)</summary>
    public string DraftRateUnknown { get; init; } = "";

    /// <summary>No tax mapping found (mappings/de/euer-2026.json).</summary>
    public string DraftNoMapping { get; init; } = "";

    /// <summary>Preparing the tax draft…</summary>
    public string BusyDraft { get; init; } = "";

    /// <summary>{0} documents counted</summary>
    public PluralText DraftCounted { get; init; } = PluralText.Empty;

    /// <summary>{0}, left out: {1} (reviewed documents only)</summary>
    public string DraftCountsReviewed { get; init; } = "";

    /// <summary>{0}, left out: {1} (unreviewed documents included)</summary>
    public string DraftCountsUnreviewed { get; init; } = "";

    /// <summary>{0}; dated by the payments found.</summary>
    public string DraftDatedByPayments { get; init; } = "";

    /// <summary>{0}; dated by the document date.</summary>
    public string DraftDatedByDocument { get; init; } = "";

    /// <summary>Include unreviewed documents</summary>
    public string DraftIncludeUnreviewed { get; init; } = "";

    /// <summary>Date by payments found</summary>
    public string DraftDateByPayments { get; init; } = "";

    /// <summary>Save draft…</summary>
    public string DraftSave { get; init; } = "";

    /// <summary>Saving the draft…</summary>
    public string BusySavingDraft { get; init; } = "";

    /// <summary>Draft saved to {0}.</summary>
    public string DraftSaved { get; init; } = "";

    /// <summary>Warnings</summary>
    public string DraftWarnings { get; init; } = "";

    /// <summary>Left out of the totals</summary>
    public string DraftExcluded { get; init; } = "";

    /// <summary>VAT unknown for #{0}</summary>
    public string WarningVatUnknown { get; init; } = "";

    /// <summary>The tax mapping is unreviewed: the totals must not be used until a qualified person has reviewed it.</summary>
    public string WarningMappingUnreviewed { get; init; } = "";

    /// <summary>The corrected line items of #{0} do not add up to its totals; the document was split in proportion to the lines.</summary>
    public string WarningLinesMismatch { get; init; } = "";

    /// <summary>#{0}: lines left out, no EÜR line for this purpose: {1}</summary>
    public string WarningLineNoPosition { get; init; } = "";

    /// <summary>#{0} counts only with its business share (betrieblicher Anteil) of {1}.</summary>
    public string WarningBusinessShare { get; init; } = "";

    /// <summary>#{0}: business share (betrieblicher Anteil) {1}, below 10%: no input VAT (Vorsteuer, § 15 Abs. 1 Satz 2 UStG); this share of the gross amount counts as the expense.</summary>
    public string WarningBusinessShareNoInputVat { get; init; } = "";

    /// <summary>same transaction as #{0}</summary>
    public string ExcludedSameTransaction { get; init; } = "";

    /// <summary>neither income nor expense</summary>
    public string ExcludedNeither { get; init; } = "";

    /// <summary>not reviewed</summary>
    public string ExcludedNotReviewed { get; init; } = "";

    /// <summary>no payment found on the bank statements (unpaid, or paid from another account)</summary>
    public string ExcludedNoPayment { get; init; } = "";

    /// <summary>no date</summary>
    public string ExcludedNoDate { get; init; } = "";

    /// <summary>paid or dated in {0}</summary>
    public string ExcludedOtherYear { get; init; } = "";

    /// <summary>no amount</summary>
    public string ExcludedNoAmount { get; init; } = "";

    /// <summary>amount in {0} without an exchange rate (run mtax fx fetch)</summary>
    public string ExcludedNoRate { get; init; } = "";

    /// <summary>mixed or unknown purpose (split by hand)</summary>
    public string ExcludedMixedPurpose { get; init; } = "";

    /// <summary>no business share (betrieblicher Anteil): private</summary>
    public string ExcludedPrivateShare { get; init; } = "";

    /// <summary>no EÜR line for this purpose: {0}</summary>
    public string ExcludedNoPosition { get; init; } = "";

    // Audit log

    /// <summary>Audit log</summary>
    public string AuditTitle { get; init; } = "";

    /// <summary>Every addition, correction, export and duplicate, newest first. Originals are never changed.</summary>
    public string AuditHint { get; init; } = "";

    /// <summary>added</summary>
    public string ActionAdded { get; init; } = "";

    /// <summary>corrected</summary>
    public string ActionCorrected { get; init; } = "";

    /// <summary>duplicate ignored</summary>
    public string ActionDuplicateIgnored { get; init; } = "";

    /// <summary>class changed</summary>
    public string ActionClassChanged { get; init; } = "";

    /// <summary>exported</summary>
    public string ActionExported { get; init; } = "";

    /// <summary>backed up</summary>
    public string ActionBackup { get; init; } = "";

    /// <summary>restored</summary>
    public string ActionRestored { get; init; } = "";

    /// <summary>database updated</summary>
    public string ActionMigrated { get; init; } = "";

    /// <summary>profile saved</summary>
    public string ActionProfileSaved { get; init; } = "";

    /// <summary>decided again with the profile</summary>
    public string ActionProfileApplied { get; init; } = "";
}
