using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace MeraLang.Core;

/// <summary>Word dictionary (with frequency rank) and letter-sequence statistics for one language.</summary>
public sealed class LanguageModel
{
    private readonly Dictionary<string, int> _rank;
    private readonly Dictionary<int, int> _pairs = new();
    private readonly Dictionary<char, int> _totals = new();
    private int _alphabet = 1;

    public LanguageModel(Language language, IEnumerable<string> wordsByFrequency)
    {
        Language = language;
        _rank = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var word in wordsByFrequency)
            if (word.Length > 0) _rank.TryAdd(word, _rank.Count);

        var letters = new HashSet<char>();
        // Each distinct word counts once; the rare tail is skipped because it holds most typos.
        foreach (var (word, rank) in _rank)
        {
            if (rank >= 60_000) continue;
            var previous = '^';
            foreach (var c in word)
            {
                Count(previous, c);
                letters.Add(c);
                previous = c;
            }
            Count(previous, '$');
        }
        _alphabet = letters.Count + 1;

        void Count(char a, char b)
        {
            var key = (a << 16) | b;
            _pairs[key] = _pairs.GetValueOrDefault(key) + 1;
            _totals[a] = _totals.GetValueOrDefault(a) + 1;
        }
    }

    public Language Language { get; }

    public static LanguageModel LoadEmbedded(Language language)
    {
        var code = language switch { Language.Arabic => "ar", Language.French => "fr", _ => "en" };
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"words.{code}.txt.gz")
            ?? throw new InvalidOperationException($"Missing word list '{code}'.");
        using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress), Encoding.UTF8);
        return new LanguageModel(language, ReadLines(reader));

        static IEnumerable<string> ReadLines(TextReader reader)
        {
            while (reader.ReadLine() is { } line) yield return line;
        }
    }

    /// <summary>Lower-cases and removes Arabic vowel marks and tatweel.</summary>
    public static string Normalize(string word)
    {
        var text = new StringBuilder(word.Length);
        foreach (var c in word)
        {
            if (c is (>= '\u064B' and <= '\u0652') or '\u0640') continue;
            text.Append(c == '’' ? '\'' : char.ToLowerInvariant(c));
        }
        return text.ToString();
    }

    /// <summary>Frequency rank of a normalized word (0 = most frequent), or int.MaxValue.</summary>
    public int Rank(string word)
    {
        if (_rank.TryGetValue(word, out var rank)) return rank;
        if (Language == Language.French)
        {
            // Elision: l'usine, d'accord, qu'il.
            var cut = word.IndexOf('\'');
            if (cut is 1 or 2 && cut < word.Length - 1)
            {
                var head = word[..(cut + 1)];
                if (_rank.ContainsKey(head) && _rank.TryGetValue(word[(cut + 1)..], out rank)) return rank;
            }
        }
        else if (Language == Language.Arabic && word.Length > 3 && word[0] is 'و' or 'ف')
        {
            if (_rank.TryGetValue(word[1..], out rank)) return rank;
        }
        return int.MaxValue;
    }

    /// <summary>Average log-probability of the letter pairs; higher means more word-like.</summary>
    public double Score(string word)
    {
        if (word.Length == 0) return double.NegativeInfinity;
        var sum = 0.0;
        var previous = '^';
        foreach (var c in word)
        {
            sum += Log(previous, c);
            previous = c;
        }
        sum += Log(previous, '$');
        return sum / (word.Length + 1);

        double Log(char a, char b) =>
            Math.Log((_pairs.GetValueOrDefault((a << 16) | b) + 0.1) / (_totals.GetValueOrDefault(a) + 0.1 * _alphabet));
    }
}
