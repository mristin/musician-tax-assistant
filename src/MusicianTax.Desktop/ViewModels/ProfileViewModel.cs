using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicianTax.Archive;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>
/// The user profile of the open archive (S30, D44): names, IBANs, VAT IDs and tax numbers,
/// one entry per line. Every edit is checked at once; an entry that is not valid blocks
/// saving, doubts are shown as warnings. Saving goes through
/// <see cref="ArchiveService.SaveProfile"/>, which also decides unreviewed documents again;
/// then every page is refreshed. Without a profile the same page creates one.
/// </summary>
public sealed partial class ProfileViewModel(IWorkspace workspace) : ViewModelBase
{
    /// <summary>The profile as stored, or null if the archive has none.</summary>
    private UserProfile? _stored;

    [ObservableProperty]
    private string _names = "";

    [ObservableProperty]
    private string _ibans = "";

    [ObservableProperty]
    private string _vatIds = "";

    [ObservableProperty]
    private string _taxNumbers = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMissing))]
    private bool _exists;

    [ObservableProperty]
    private string _namesError = "";

    [ObservableProperty]
    private string _ibansError = "";

    [ObservableProperty]
    private string _vatIdsError = "";

    [ObservableProperty]
    private string _taxNumbersError = "";

    [ObservableProperty]
    private IReadOnlyList<string> _warnings = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorText))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _hasErrors;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isChanged;

    /// <summary>Whether the archive has no profile yet (only while one is open).</summary>
    public bool IsMissing => workspace.Session is not null && !Exists;

    public string ErrorText => HasErrors ? T.ProfileErrorsBlock : "";

    /// <summary>The entries as typed, one list per field.</summary>
    public UserProfile Input =>
        new()
        {
            Names = ProfileEditing.Lines(Names),
            Ibans = ProfileEditing.Lines(Ibans),
            VatIds = ProfileEditing.Lines(VatIds),
            TaxNumbers = ProfileEditing.Lines(TaxNumbers),
        };

    /// <summary>Shows <paramref name="profile"/> (the archive's, or null for none) without edits.</summary>
    public void Load(UserProfile? profile)
    {
        _stored = profile;
        Exists = profile is not null;
        Names = Text(profile?.Names);
        Ibans = Text(profile?.Ibans);
        VatIds = Text(profile?.VatIds);
        TaxNumbers = Text(profile?.TaxNumbers);
        Check();
        OnPropertyChanged(nameof(IsMissing));
    }

    private static string Text(IReadOnlyList<string>? entries) =>
        entries is null ? "" : string.Join("\n", entries);

    /// <summary>Builds the errors and warnings again in the current language.</summary>
    public void Relocalize()
    {
        Check();
        OnPropertyChanged(nameof(ErrorText));
    }

    partial void OnNamesChanged(string value) => Check();

    partial void OnIbansChanged(string value) => Check();

    partial void OnVatIdsChanged(string value) => Check();

    partial void OnTaxNumbersChanged(string value) => Check();

    private void Check()
    {
        var input = Input;
        var check = ProfileEditing.Check(input);
        string Errors(string field) =>
            string.Join("\n", check.Errors.Where(e => e.Field == field).Select(Error));
        NamesError = Errors(ProfileFields.Names);
        IbansError = Errors(ProfileFields.Ibans);
        VatIdsError = Errors(ProfileFields.VatIds);
        TaxNumbersError = Errors(ProfileFields.TaxNumbers);
        HasErrors = check.Errors.Count > 0;
        Warnings = [.. check.Warnings.Select(Warning)];
        var stored = _stored ?? new UserProfile();
        IsChanged = ProfileFields.Values.Any(f =>
            !ProfileFields
                .Of(input, f)
                .SequenceEqual(ProfileFields.Of(stored, f), StringComparer.Ordinal)
        );
    }

    private static string Error(ProfileError e) =>
        e.Field switch
        {
            ProfileFields.Names => F(T.ProfileErrorName, e.Text),
            ProfileFields.Ibans => F(T.ProfileErrorIban, e.Text),
            ProfileFields.VatIds => F(T.ProfileErrorVatId, e.Text),
            _ => F(T.ProfileErrorTaxNumber, e.Text),
        };

    private static string Warning(ProfileWarning w) =>
        w.Code switch
        {
            "empty" => T.ProfileWarningEmpty,
            "no_name" => T.ProfileWarningNoName,
            "duplicate" => F(T.ProfileWarningDuplicate, w.Text),
            _ => F(T.ProfileWarningTaxNumberDigits, w.Text),
        };

    private bool CanSave() => IsChanged && !HasErrors;

    /// <summary>Saves the profile, shows it as saved (normalized) and refreshes every page.</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var input = Input;
        ProfileSaveResult? result = null;
        var ok = await workspace.RunAsync(T.BusySavingProfile, async s =>
            result = await s.Run(x => x.Service.SaveProfile(input))
        );
        if (!ok || result is null)
        {
            return;
        }

        Load(result.Profile);
        var count = result.Redecided.Count;
        workspace.Report(() => F(T.ProfileSaved, count));
        await workspace.ReloadAsync();
    }

    /// <summary>Shows the profile as stored again.</summary>
    [RelayCommand]
    private void Revert() => Load(_stored);
}
