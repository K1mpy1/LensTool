using System.Text.RegularExpressions;

namespace LensTool;

/// <summary>Guesses the language of a short text; shared by OCR (to pick a recognizer) and offline translation.</summary>
public static partial class LanguageDetector
{
    /// <summary>Base codes the detector can return.</summary>
    public static IReadOnlyList<string> Languages { get; } = ["en", "ru", "es", "fr", "de", "uk", "ja"];

    /// <summary>Languages written in Latin script.</summary>
    public static bool IsLatin(string language) => language is "en" or "es" or "fr" or "de";

    /// <summary>
    /// Base language code of the text: Japanese by kana/kanji, Ukrainian vs Russian by letters only one of them has,
    /// Spanish/French/German vs English by their special letters and most common words. Defaults to English.
    /// </summary>
    public static string Detect(string text)
    {
        int japanese = 0, cyrillic = 0, latin = 0, ukrainian = 0, russian = 0;
        foreach (char c in text)
        {
            if (c is >= '぀' and <= 'ヿ' or >= '一' and <= '鿿')
                japanese++;
            else if (c is >= 'Ѐ' and <= 'ӿ')
            {
                cyrillic++;
                if ("іїєґІЇЄҐ".Contains(c)) ukrainian++;
                else if ("ыэъёЫЭЪЁ".Contains(c)) russian++;
            }
            else if (char.IsLetter(c))
                latin++;
        }

        if (japanese > 0 && japanese >= (cyrillic + latin) / 2)
            return "ja";
        if (cyrillic > latin)
            return ukrainian > russian ? "uk" : "ru";
        return DetectLatinLanguage(text);
    }

    private static string DetectLatinLanguage(string text)
    {
        var scores = LatinScores(text);
        var best = scores.MaxBy(s => s.Value);
        return best.Value > scores["en"] ? best.Key : "en";
    }

    /// <summary>How strongly the text looks like a Latin-script language (0 when it is not one).</summary>
    public static int LatinScore(string text, string language) =>
        LatinScores(text).GetValueOrDefault(language);

    private static Dictionary<string, int> LatinScores(string text)
    {
        var scores = new Dictionary<string, int> { ["en"] = 0, ["es"] = 0, ["fr"] = 0, ["de"] = 0 };

        // Letters that English does not use count double: they are strong evidence.
        foreach (char c in text.ToLowerInvariant())
        {
            if ("ñ¿¡".Contains(c)) scores["es"] += 2;
            else if ("äöüß".Contains(c)) scores["de"] += 2;
            else if ("çèêëàâîïôùûœ".Contains(c)) scores["fr"] += 2;
            else if ("áíóú".Contains(c)) scores["es"] += 1;
            else if (c == 'é') { scores["fr"] += 1; scores["es"] += 1; }
        }

        foreach (Match word in Word().Matches(text.ToLowerInvariant()))
        {
            foreach (var (language, words) in CommonWords)
                if (words.Contains(word.Value))
                    scores[language]++;
        }
        return scores;
    }

    // Frequent words that are distinctive for one language (shared ones like "la", "de", "en" are left out).
    private static readonly (string Language, HashSet<string> Words)[] CommonWords =
    [
        ("en", ["the", "and", "is", "are", "of", "to", "you", "that", "it", "with", "for", "this", "was", "have", "not"]),
        ("es", ["el", "los", "las", "y", "es", "por", "para", "con", "una", "pero", "muy", "está", "como", "del", "lo", "hoy", "hace", "dónde", "qué", "más", "bien", "buen", "tiene"]),
        ("fr", ["le", "les", "et", "est", "des", "une", "pas", "pour", "dans", "vous", "du", "ce", "sur", "au", "avec"]),
        ("de", ["der", "die", "das", "und", "ist", "nicht", "mit", "ein", "eine", "ich", "sie", "zu", "auf", "für", "den"]),
    ];

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
