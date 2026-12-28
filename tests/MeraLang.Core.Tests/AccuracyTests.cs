using MeraLang.Core;
using Xunit;
using Xunit.Abstractions;

namespace MeraLang.Core.Tests;

/// <summary>Measures false corrections and hit rate over the most frequent words of each language.</summary>
public sealed class AccuracyTests(Models models, ITestOutputHelper log) : IClassFixture<Models>
{
    private static string[] Top(Language language, int count)
    {
        var code = language switch { Language.Arabic => "ar", Language.French => "fr", _ => "en" };
        using var stream = typeof(LanguageModel).Assembly.GetManifestResourceStream($"words.{code}.txt.gz")!;
        using var reader = new StreamReader(new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress));
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(count).ToArray();
    }

    private static List<KeyStroke>? Strokes(string word, LayoutMap layout)
    {
        var strokes = new List<KeyStroke>();
        for (var i = 0; i < word.Length; i++)
        {
            if (i + 1 < word.Length && layout.TryGetStroke(word.Substring(i, 2), out var pair)) { strokes.Add(pair); i++; }
            else if (layout.TryGetStroke(word[i].ToString(), out var stroke)) strokes.Add(stroke);
            else return null;
        }
        return strokes;
    }

    private (double Strong, double Any) Rate(Language written, Language active)
    {
        var detector = new Detector(models.All);
        var words = new UserWords();
        int total = 0, strong = 0, any = 0;
        var examples = new List<string>();
        foreach (var word in Top(written, 5000).Where(w => w.Length >= 2 && !w.EndsWith('\'')))
        {
            var strokes = Strokes(word, BuiltInLayouts.For(written));
            if (strokes == null) continue;
            var current = BuiltInLayouts.For(active);
            var typed = current.Render(strokes);
            // Words that come out identical on both layouts need no correction.
            if (typed == null || (written != active && typed == word)) continue;
            total++;
            var verdict = detector.Judge(strokes, current, Models.Installed, words);
            if (verdict.Evidence == Evidence.Strong) strong++;
            if (verdict.Evidence >= Evidence.Weak && (written == active || verdict.Target == written)) any++;
            var bad = written == active ? verdict.Evidence == Evidence.Strong : verdict.Evidence < Evidence.Weak;
            if (bad && examples.Count < 15) examples.Add($"{word}->{typed}");
        }
        var result = ((double)strong / total, (double)any / total);
        log.WriteLine($"{written} typed on {active}: {total} words, strong {result.Item1:P2}, weak+strong {result.Item2:P2}  {string.Join(" ", examples)}");
        return result;
    }

    [Theory]
    [InlineData(Language.Arabic)]
    [InlineData(Language.French)]
    [InlineData(Language.English)]
    public void Correctly_typed_words_are_almost_never_flagged(Language language)
    {
        var (strong, any) = Rate(language, language);
        Assert.True(strong < 0.001, $"strong {strong:P3}");
        Assert.True(any < 0.01, $"any {any:P3}");
    }

    [Theory]
    [InlineData(Language.Arabic, Language.English, 0.90)]
    [InlineData(Language.Arabic, Language.French, 0.90)]
    [InlineData(Language.English, Language.Arabic, 0.88)]
    [InlineData(Language.French, Language.Arabic, 0.90)]
    [InlineData(Language.French, Language.English, 0.90)]
    [InlineData(Language.English, Language.French, 0.90)]
    public void Wrong_layout_words_are_detected(Language written, Language active, double minimum)
    {
        var (_, any) = Rate(written, active);
        Assert.True(any >= minimum, $"detected {any:P2}");
    }
}
