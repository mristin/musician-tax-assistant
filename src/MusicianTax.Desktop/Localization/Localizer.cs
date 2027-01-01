using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MusicianTax.Desktop.Localization;

/// <summary>
/// The current interface language and its texts (<see cref="T"/>). Changing
/// <see cref="Language"/> raises <c>PropertyChanged</c> for <see cref="T"/>; the views follow
/// through <see cref="TrExtension"/> and the view models rebuild their texts.
/// </summary>
/// <remarks>
/// The product runs with <c>InvariantGlobalization</c>: there is no ICU, <c>new
/// CultureInfo("de")</c> throws and satellite resource assemblies would never be chosen.
/// The texts are therefore one JSON file per language (<see cref="UiLanguages"/>) read into
/// the typed <see cref="Texts"/>, and dates and numbers are formatted by
/// <see cref="Services.Display"/> with the fixed patterns of <see cref="LanguageFormat"/>.
/// </remarks>
public sealed partial class Localizer : ObservableObject
{
    /// <summary>The application's localizer (one per process; the views bind to it).</summary>
    public static Localizer Current { get; } = new();

    /// <summary>English, the source language, until a choice is applied.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(T))]
    private UiLanguage _language = UiLanguages.English;

    /// <summary>The texts of <see cref="Language"/>.</summary>
    public Texts T => Language.Texts;

    /// <summary>
    /// The form of <paramref name="text"/> for <paramref name="count"/> in the current
    /// language, with <c>{0}</c> = <paramref name="count"/> and further placeholders from
    /// <paramref name="args"/>.
    /// </summary>
    public static string Plural(PluralText text, long count, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(text);
        var form = text.Form(PluralRules.Category(Current.Language.Code, count));
        return Format(form, [count, .. args]);
    }

    /// <summary>
    /// Fills the <c>{0}</c> placeholders of a text (numbers in invariant form). In a
    /// right-to-left language every value is a bidirectional isolate (<see cref="Isolate"/>),
    /// so that a Latin name, a path, a number or a minus sign cannot reorder the sentence
    /// around it.
    /// </summary>
    public static string Format(string text, params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (Current.Language.Format.IsRightToLeft)
        {
            args =
            [
                .. args.Select(a =>
                    (object?)Isolate(Convert.ToString(a, CultureInfo.InvariantCulture) ?? "")
                ),
            ];
        }

        return string.Format(CultureInfo.InvariantCulture, text, args);
    }

    /// <summary>U+2068 FIRST STRONG ISOLATE: the direction of the value's first letter (left-to-right if it has none).</summary>
    public const char FirstStrongIsolate = '\u2068';

    /// <summary>U+2066 LEFT-TO-RIGHT ISOLATE: numbers, amounts and dates as on the German documents.</summary>
    public const char LeftToRightIsolate = '\u2066';

    /// <summary>U+2069 POP DIRECTIONAL ISOLATE: ends an isolate.</summary>
    public const char PopDirectionalIsolate = '\u2069';

    /// <summary>
    /// <paramref name="value"/> as a first-strong isolate (Unicode bidirectional algorithm):
    /// laid out in the direction of its first letter, independent of the text around it.
    /// </summary>
    public static string Isolate(string value) =>
        FirstStrongIsolate + value + PopDirectionalIsolate;

    /// <summary>
    /// <paramref name="value"/> (a number, an amount, a date) as a left-to-right isolate in a
    /// right-to-left language, so that <c>-12.00 €</c> keeps its minus sign in front and its
    /// digits in order; unchanged in a left-to-right language.
    /// </summary>
    public static string LeftToRight(string value) =>
        Current.Language.Format.IsRightToLeft
            ? LeftToRightIsolate + value + PopDirectionalIsolate
            : value;

    /// <summary>
    /// The text of property <paramref name="key"/> of <see cref="Texts"/>, now and after every
    /// change of language.
    /// </summary>
    public IObservable<string> Observe(string key)
    {
        var property = typeof(Texts).GetProperty(key)
            ?? throw new ArgumentException($"No text named {key}.", nameof(key));
        return new TextObservable(this, () => (string)property.GetValue(T)!);
    }

    /// <summary>
    /// The text of one key for a binding. The localizer lives as long as the process, so it
    /// holds its observers weakly (a closed view is not kept alive) and notifies only those on
    /// the thread that changes the language, the UI thread (headless test sessions each have
    /// a UI thread of their own).
    /// </summary>
    private sealed class TextObservable(Localizer localizer, Func<string> read)
        : IObservable<string>
    {
        public IDisposable Subscribe(IObserver<string> observer)
        {
            var subscription = new Subscription(localizer, read, observer);
            observer.OnNext(read());
            return subscription;
        }
    }

    private sealed class Subscription : IDisposable
    {
        private readonly Localizer _localizer;
        private readonly Func<string> _read;
        private readonly WeakReference<IObserver<string>> _observer;
        private readonly int _thread = Environment.CurrentManagedThreadId;

        public Subscription(Localizer localizer, Func<string> read, IObserver<string> observer)
        {
            _localizer = localizer;
            _read = read;
            _observer = new WeakReference<IObserver<string>>(observer);
            localizer.PropertyChanged += OnChanged;
        }

        private void OnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(T))
            {
                return;
            }

            if (!_observer.TryGetTarget(out var observer))
            {
                Dispose();
                return;
            }

            if (Environment.CurrentManagedThreadId == _thread)
            {
                observer.OnNext(_read());
            }
        }

        public void Dispose() => _localizer.PropertyChanged -= OnChanged;
    }
}
