using Godot;
using System.Collections.Generic;
using System.Linq;

namespace CoopWalk.Core;

/// <summary>
/// The language option. English is the base: the text in the code is the key, and other languages
/// are .po files in Assets/Translations. Controls and Label3Ds translate fixed text by themselves;
/// text put together from parts has to go through <see cref="T"/>.
/// </summary>
public static class Loc
{
    /// <summary>The languages offered, each named in itself. A new one is a .po file and a line here.</summary>
    public static readonly (string Locale, string Name)[] Languages =
    {
        ("en", "English"),
        ("pt_BR", "Português (Brasil)"),
    };

    private static bool _loaded;

    /// <summary>
    /// Switches to the saved language. Headless runs stay in English, whatever this machine's player
    /// chose, because the automatic tests read the messages.
    /// </summary>
    public static void Apply()
    {
        if (!_loaded)
        {
            _loaded = true;
            foreach (var (locale, _) in Languages.Skip(1))
                TranslationServer.AddTranslation(GD.Load<Translation>($"res://Assets/Translations/{locale}.po"));
        }
        TranslationServer.SetLocale(DisplayServer.GetName() == "headless" ? "en" : GameSettings.Language);
    }

    /// <summary>A text in every language, English first (to size things that hold it).</summary>
    public static IEnumerable<string> Versions(string english) => Languages.Skip(1)
        .Select(l => TranslationServer.FindTranslations(l.Locale, true).FirstOrDefault()?.GetMessage(english).ToString())
        .Where(text => !string.IsNullOrEmpty(text))
        .Prepend(english);

    /// <summary>Translates a format string and any of its arguments that are known texts (names).</summary>
    public static string T(string english, params object[] args)
    {
        var text = TranslationServer.Translate(english).ToString();
        return args.Length == 0
            ? text
            : string.Format(text, args.Select(a => a is string s && s != "" ? TranslationServer.Translate(s).ToString() : a).ToArray());
    }
}
