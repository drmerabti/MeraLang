namespace MeraLang.Core;

public enum Evidence
{
    /// <summary>Nothing suggests a wrong layout.</summary>
    None,
    /// <summary>Too little to judge (a single character).</summary>
    Neutral,
    /// <summary>Probably wrong layout; a second word is needed to confirm.</summary>
    Weak,
    /// <summary>Certainly wrong layout.</summary>
    Strong,
}

public readonly record struct Verdict(Evidence Evidence, Language Target, double Score = double.NegativeInfinity);

/// <summary>Words the user wants left alone or always recognised.</summary>
public sealed class UserWords
{
    private readonly HashSet<string> _never = new(StringComparer.Ordinal);
    private readonly HashSet<string> _always = new(StringComparer.Ordinal);

    public void Never(string word) => _never.Add(LanguageModel.Normalize(word.Trim()));
    public void Always(string word) => _always.Add(LanguageModel.Normalize(word.Trim()));
    public bool IsNever(string word) => _never.Contains(word);
    public bool IsAlways(string word) => _always.Contains(word);
}

/// <summary>Judges one typed word: does it make more sense in another installed layout?</summary>
public sealed class Detector
{
    // Short words are only trusted when they are common; the long tail of the lists is noisy.
    private const int ShortKnownRank = 12_000;
    private const int ShortTargetRank = 4_000;
    private const int TwoLetterRank = 400;
    private const int CommonRank = 30_000;
    // A very common word outweighs a much rarer one that happens to use the same keys.
    private const int VeryCommonRank = 300;
    private const int DominanceRatio = 40;
    private const int RareRank = 80_000;

    private readonly IReadOnlyDictionary<Language, LanguageModel> _models;

    public Detector(IReadOnlyDictionary<Language, LanguageModel> models) => _models = models;

    public Verdict Judge(IReadOnlyList<KeyStroke> strokes, LayoutMap current,
        IReadOnlyList<LayoutMap> installed, UserWords words)
    {
        var none = new Verdict(Evidence.None, current.Language);
        var typed = current.Render(strokes);
        if (typed == null || LooksLikeAddress(typed)) return none;
        var typedCore = Core(typed);
        if (words.IsNever(typedCore) || words.IsNever(LanguageModel.Normalize(typed))) return none;

        var best = none;
        var neutral = false;
        foreach (var layout in installed)
        {
            if (layout.Language == current.Language || !_models.TryGetValue(layout.Language, out var target)) continue;
            var converted = layout.Render(strokes);
            if (converted == null || converted == typed) continue;
            var core = Core(converted);
            if (core.Length == 0 || words.IsNever(core)) continue;
            if (core.Length == 1) { neutral = true; continue; }
            var verdict = Compare(typedCore, _models[current.Language], core, target, words);
            if (verdict.Evidence > best.Evidence || (verdict.Evidence == best.Evidence && verdict.Score > best.Score))
                best = verdict;
        }
        if (best.Evidence == Evidence.None && neutral && typedCore.Length <= 1)
            return new Verdict(Evidence.Neutral, current.Language);
        return best;
    }

    private static Verdict Compare(string typed, LanguageModel current, string other, LanguageModel target, UserWords words)
    {
        var none = new Verdict(Evidence.None, current.Language);
        var length = other.Length;

        var typedRank = current.Rank(typed);
        // No Arabic word starts with teh marbuta or alef maksura; the lists contain such typos.
        var impossible = current.Language == Language.Arabic && typed.Length > 0 && typed[0] is 'ة' or 'ى';
        var typedKnown = words.IsAlways(typed) || !impossible && (typed.Length switch
        {
            0 => false,
            1 => IsOneLetterWord(typed[0], current.Language),
            <= 3 => typedRank < ShortKnownRank,
            _ => typedRank != int.MaxValue,
        });

        var otherRank = target.Rank(other);
        if (typedKnown)
        {
            var dominated = !words.IsAlways(typed) && typed.Length > 1 && typedRank > (long)(otherRank + 1) * DominanceRatio &&
                (typed.Length <= 4 && otherRank < VeryCommonRank || typedRank > RareRank && otherRank < CommonRank / 6);
            // Only ever weak: it takes a second word to act on an ambiguous one.
            return dominated ? new Verdict(Evidence.Weak, target.Language, target.Score(other)) : none;
        }

        var otherAlways = words.IsAlways(other);
        var otherKnown = otherAlways || length switch
        {
            2 => otherRank < TwoLetterRank,
            3 => otherRank < ShortTargetRank,
            _ => otherRank != int.MaxValue,
        };

        var letters = typed.Length > 0 && typed.All(c => char.IsLetter(c) || c == '\'' || c == '-');
        // Punctuation where the other layout has letters means the typed form is not a word.
        var typedScore = letters && typed.Length >= other.Length ? current.Score(typed) : -12.0;
        var otherScore = target.Score(other);

        if (otherKnown)
        {
            if (length <= 3) return new Verdict(Evidence.Weak, target.Language, otherScore);
            var implausible = typedScore < otherScore - 0.6;
            var strong = otherAlways || (implausible && (otherRank < CommonRank || length >= 6));
            // A rare target word that looks no better than what was typed proves nothing.
            if (!strong && !implausible && otherRank >= CommonRank) return none;
            return new Verdict(strong ? Evidence.Strong : Evidence.Weak, target.Language, otherScore);
        }

        // Unknown in both dictionaries (names, rare forms): rely on letter sequences only.
        if (length >= 5 && other.All(char.IsLetter) && otherScore > -2.6 && typedScore < -4.2 && otherScore - typedScore > 2.0)
            return new Verdict(Evidence.Weak, target.Language, otherScore);
        return none;
    }

    private static bool IsOneLetterWord(char letter, Language language) => language switch
    {
        Language.English => letter is 'a' or 'i',
        Language.French => letter is 'a' or 'à' or 'y' or 'ô',
        _ => letter == 'و',
    };

    /// <summary>Normalized word without surrounding punctuation or digits.</summary>
    public static string Core(string word)
    {
        var text = LanguageModel.Normalize(word);
        int start = 0, end = text.Length;
        while (start < end && !char.IsLetter(text[start])) start++;
        while (end > start && !char.IsLetter(text[end - 1]) && text[end - 1] != '\'') end--;
        return text[start..end];
    }

    private static bool LooksLikeAddress(string word) =>
        word.Contains('@') || word.Contains("://") || word.Contains('\\') ||
        word.StartsWith("www.", StringComparison.OrdinalIgnoreCase);
}
