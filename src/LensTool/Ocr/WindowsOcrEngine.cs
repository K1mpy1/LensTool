using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using WinOcrEngine = Windows.Media.Ocr.OcrEngine;
using WinOcrResult = Windows.Media.Ocr.OcrResult;

namespace LensTool.Ocr;

/// <summary>
/// OCR using the built-in Windows engine (Windows.Media.Ocr). Works offline;
/// available languages are those with installed Windows language packs.
/// </summary>
public sealed partial class WindowsOcrEngine : IOcrEngine
{
    // Windows OCR struggles with lines below ~20 px, while UI text at 100% is 12–16 px.
    // If lines come out small, the image is upscaled and recognized again.
    private const double MinLineHeight = 24;
    private const double TargetLineHeight = 40;
    private const double MaxScale = 4;

    // After the first pass, at most this many re-recognitions with a better-suited recognizer
    // (e.g. Spanish: profile ru → en-US, whose output finally looks Spanish → es-ES). Each recognizer runs once.
    private const int MaxLanguageHops = 3;

    private readonly WinOcrEngine _engine;
    private readonly bool _auto;
    private readonly Dictionary<string, WinOcrEngine> _byLanguage = [];

    /// <param name="languageTag">BCP-47 tag (e.g. "ru", "en-US"); null = auto from Windows profile languages.</param>
    public WindowsOcrEngine(string? languageTag = null)
    {
        _auto = languageTag is null;
        var engine = languageTag is null
            ? WinOcrEngine.TryCreateFromUserProfileLanguages()
            : WinOcrEngine.IsLanguageSupported(new Language(languageTag))
                ? WinOcrEngine.TryCreateFromLanguage(new Language(languageTag))
                : null;

        _engine = engine ?? throw new OcrUnavailableException(languageTag is null
            ? "Для языков Windows не установлено распознавание текста (OCR). Добавьте языковой пакет в «Параметры → Время и язык»."
            : $"Язык OCR «{languageTag}» не установлен. Доступны: {string.Join(", ", AvailableLanguages)}.");
    }

    public string Name => _auto
        ? $"Windows OCR (авто, начиная с {_engine.RecognizerLanguage.LanguageTag})"
        : $"Windows OCR ({_engine.RecognizerLanguage.LanguageTag})";

    public static IReadOnlyList<string> AvailableLanguages =>
        WinOcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToList();

    /// <summary>
    /// In auto mode the text is read with the profile language first; then its language is detected and,
    /// if another installed recognizer fits it better (Spanish text → es-ES, Japanese → ja), it is read again.
    /// Latin text without its own recognizer goes to English, which reads accented letters best.
    /// When the first pass finds nothing, the other installed recognizers are tried.
    /// </summary>
    public async Task<OcrResult> RecognizeAsync(BitmapSource image, CancellationToken cancellationToken = default)
    {
        if (!image.IsFrozen)
            throw new ArgumentException("Картинка должна быть заморожена (Freeze), т.к. обрабатывается в фоне.", nameof(image));

        var sw = Stopwatch.StartNew();
        var result = await RecognizeWithAsync(_engine, image, cancellationToken);

        if (_auto && result.IsEmpty)
            result = await TryOtherRecognizersAsync(image, result, cancellationToken);
        else if (_auto)
            result = await RecognizeInDetectedLanguageAsync(image, result, cancellationToken);

        AppLog.Info($"OCR {result.Language}: {image.PixelWidth}x{image.PixelHeight}, строк {result.Lines.Count}, " +
                    $"символов {result.Text.Length}, {sw.ElapsedMilliseconds} мс");
        return result;
    }

    private async Task<OcrResult> RecognizeInDetectedLanguageAsync(BitmapSource image, OcrResult result, CancellationToken ct)
    {
        string? previous = null;
        var tried = new HashSet<string> { result.Language };
        for (int hop = 0; hop < MaxLanguageHops; hop++)
        {
            string language = LanguageDetector.Detect(result.Text);
            var own = EngineFor(language);
            // The re-read text looks like yet another language that has no recognizer of its own: the guess
            // is unstable (e.g. Spanish without its pack), so keep what we have rather than hop around.
            if (previous is not null && language != previous && own is null)
                break;
            var better = own ?? (LanguageDetector.IsLatin(language) ? EngineFor("en") : null);
            if (better is null || !tried.Add(better.RecognizerLanguage.LanguageTag))
            {
                previous ??= language;
                break;
            }
            previous = language;

            var again = await RecognizeWithAsync(better, image, ct);
            if (again.IsEmpty)
                break;
            AppLog.Info($"OCR: похоже на «{language}», перераспознан как {again.Language}");
            result = again;
        }

        if (previous is not null && LanguageDetector.IsLatin(previous))
            (result, previous) = await PickBestLatinAsync(image, result, previous, tried, ct);
        return result with { TextLanguage = previous };
    }

    /// <summary>
    /// A wrong recognizer garbles accented letters so much that short Latin text may pass for another language
    /// (Spanish read as English gets "ö" and looks German). So unless the text is plainly English, it is also
    /// read with each installed Latin-language recognizer, and the reading that looks most like its own
    /// recognizer's language wins.
    /// </summary>
    private async Task<(OcrResult, string)> PickBestLatinAsync(BitmapSource image, OcrResult result, string language,
        HashSet<string> tried, CancellationToken ct)
    {
        int best = LanguageDetector.LatinScore(result.Text, language);
        if (language == "en" && best >= ClearlyEnglish)
            return (result, language);

        foreach (string candidate in LanguageDetector.Languages.Where(l => l != "en" && LanguageDetector.IsLatin(l)))
        {
            if (EngineFor(candidate) is not { } engine || !tried.Add(engine.RecognizerLanguage.LanguageTag))
                continue;
            var again = await RecognizeWithAsync(engine, image, ct);
            int score = LanguageDetector.LatinScore(again.Text, candidate);
            if (score > best && LanguageDetector.Detect(again.Text) == candidate)
            {
                AppLog.Info($"OCR: распознаватель {again.Language} дал текст, больше похожий на «{candidate}»");
                (result, language, best) = (again, candidate, score);
            }
        }
        return (result, language);
    }

    // Two or more common English words: no need to try other Latin recognizers.
    private const int ClearlyEnglish = 2;

    private async Task<OcrResult> TryOtherRecognizersAsync(BitmapSource image, OcrResult empty, CancellationToken ct)
    {
        foreach (var language in WinOcrEngine.AvailableRecognizerLanguages)
        {
            if (language.LanguageTag == _engine.RecognizerLanguage.LanguageTag
                || WinOcrEngine.TryCreateFromLanguage(language) is not { } engine)
                continue;
            var result = await RecognizeWithAsync(engine, image, ct);
            if (!result.IsEmpty)
            {
                AppLog.Info($"OCR: текст найден только распознавателем {language.LanguageTag}");
                return await RecognizeInDetectedLanguageAsync(image, result, ct);
            }
        }
        return empty;
    }

    /// <summary>An installed recognizer for a base language ("es" → es-ES, "ja" → ja), or null.</summary>
    private WinOcrEngine? EngineFor(string language)
    {
        if (_byLanguage.TryGetValue(language, out var cached))
            return cached;
        var tag = WinOcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l =>
            string.Equals(l.LanguageTag.Split('-')[0], language, StringComparison.OrdinalIgnoreCase));
        if (tag is null || WinOcrEngine.TryCreateFromLanguage(tag) is not { } engine)
            return null;
        _byLanguage[language] = engine;
        return engine;
    }

    private static async Task<OcrResult> RecognizeWithAsync(WinOcrEngine engine, BitmapSource image, CancellationToken ct)
    {
        var result = await RecognizeScaledAsync(engine, image, 1, ct);

        double lineHeight = MedianLineHeight(result);
        double scale = lineHeight > 0
            ? Math.Ceiling(TargetLineHeight / lineHeight)
            : 2; // nothing found: the text may be too small
        scale = Math.Min(scale, Math.Min(MaxScale, MaxScaleFor(image)));

        if ((lineHeight == 0 || lineHeight < MinLineHeight) && scale >= 2)
        {
            var scaled = await RecognizeScaledAsync(engine, image, scale, ct);
            if (!scaled.IsEmpty || result.IsEmpty)
                result = scaled;
            AppLog.Info($"OCR: строки ~{lineHeight:0} px, повтор с увеличением x{scale}");
        }
        return result;
    }

    private static async Task<OcrResult> RecognizeScaledAsync(WinOcrEngine engine, BitmapSource image, double scale, CancellationToken ct)
    {
        using var bitmap = await Task.Run(() => ToSoftwareBitmap(image, scale), ct);
        WinOcrResult raw = await engine.RecognizeAsync(bitmap).AsTask(ct);

        var lines = new List<OcrLine>(raw.Lines.Count);
        foreach (var line in raw.Lines)
        {
            var bounds = Rect.Empty;
            foreach (var word in line.Words)
            {
                var r = word.BoundingRect;
                bounds.Union(new Rect(r.X / scale, r.Y / scale, r.Width / scale, r.Height / scale));
            }
            lines.Add(new OcrLine(JoinCjk(line.Text), bounds));
        }
        return new OcrResult(lines, engine.RecognizerLanguage.LanguageTag);
    }

    private static SoftwareBitmap ToSoftwareBitmap(BitmapSource image, double scale)
    {
        BitmapSource source = image;
        if (scale > 1)
        {
            var transformed = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            transformed.Freeze();
            source = transformed;
        }
        if (source.Format != PixelFormats.Bgra32)
        {
            var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            converted.Freeze();
            source = converted;
        }

        int width = source.PixelWidth, height = source.PixelHeight, stride = width * 4;
        var pixels = new byte[stride * height];
        source.CopyPixels(pixels, stride, 0);
        return SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
    }

    /// <summary>Windows OCR puts a space between every Japanese/Chinese character; the script uses none.</summary>
    internal static string JoinCjk(string text) => CjkGap().Replace(text, "");

    private const string Cjk = @"\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}\p{IsCJKSymbolsandPunctuation}\p{IsHalfwidthandFullwidthForms}";

    [GeneratedRegex($@"(?<=[{Cjk}])\s+(?=[{Cjk}])")]
    private static partial Regex CjkGap();

    private static double MaxScaleFor(BitmapSource image) =>
        Math.Floor(WinOcrEngine.MaxImageDimension / (double)Math.Max(image.PixelWidth, image.PixelHeight));

    private static double MedianLineHeight(OcrResult result)
    {
        if (result.IsEmpty)
            return 0;
        var heights = result.Lines.Select(l => l.Bounds.Height).Order().ToList();
        return heights[heights.Count / 2];
    }
}
