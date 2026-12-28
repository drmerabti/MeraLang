using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace MeraLang.Core;

/// <summary>
/// Word dictionary (with frequency rank) and letter-sequence statistics for one language. Words are
/// kept as 64-bit hashes: about 12 bytes each instead of a string object per word.
/// </summary>
public sealed class LanguageModel
{
    // Each distinct word counts once; the rare tail is skipped because it holds most typos.
    private const int TrainingWords = 60_000;

    private readonly ulong[] _hashes;
    private readonly int[] _ranks;
    private readonly Dictionary<ulong, int> _grams = new();
    private int _alphabet = 1;

    public LanguageModel(Language language, IEnumerable<string> wordsByFrequency)
    {
        Language = language;
        var hashes = new List<ulong>();
        var letters = new HashSet<char>();
        foreach (var word in wordsByFrequency)
        {
            if (word.Length == 0) continue;
            if (hashes.Count < TrainingWords) Train(word, letters);
            hashes.Add(Hash(word));
        }
        _alphabet = letters.Count + 1;
        _hashes = hashes.ToArray();
        _ranks = Enumerable.Range(0, _hashes.Length).ToArray();
        Array.Sort(_hashes, _ranks);
    }

    public Language Language { get; }

    public static string CodeOf(Language language) => language switch
    {
        Language.Arabic => "ar",
        Language.French => "fr",
        Language.English => "en",
        Language.Spanish => "es",
        Language.German => "de",
        Language.Turkish => "tr",
        Language.Russian => "ru",
        _ => "fa",
    };

    public static LanguageModel LoadEmbedded(Language language) => new(language, ReadEmbedded(language));

    /// <summary>The built-in word list, most frequent first.</summary>
    public static IEnumerable<string> ReadEmbedded(Language language)
    {
        var code = CodeOf(language);
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"words.{code}.txt.gz")
            ?? throw new InvalidOperationException($"Missing word list '{code}'.");
        using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress), Encoding.UTF8);
        while (reader.ReadLine() is { } line) yield return line;
    }

    /// <summary>Lower-cases and removes Arabic vowel marks and tatweel.</summary>
    public static string Normalize(string word, Language? language = null)
    {
        var text = new StringBuilder(word.Length);
        foreach (var c in word)
        {
            if (c is (>= '\u064B' and <= '\u0652') or '\u0640') continue;
            text.Append(c switch
            {
                '’' => '\'',
                'İ' => 'i',
                'I' when language == Language.Turkish => 'ı',
                _ => char.ToLowerInvariant(c),
            });
        }
        return text.ToString();
    }

    // Letters that a language's users type interchangeably.
    private string Fold(string word) => Language switch
    {
        Language.Persian => word.Replace('\u064A', '\u06CC').Replace('\u0643', '\u06A9'),
        Language.Russian => word.Replace('ё', 'е'),
        _ => word,
    };

    private int Lookup(string word)
    {
        var index = Array.BinarySearch(_hashes, Hash(word));
        return index >= 0 ? _ranks[index] : int.MaxValue;
    }

    /// <summary>Frequency rank of a normalized word (0 = most frequent), or int.MaxValue.</summary>
    public int Rank(string word)
    {
        word = Fold(word);
        var rank = Lookup(word);
        if (rank != int.MaxValue) return rank;
        if (Language == Language.French)
        {
            // Elision: l'usine, d'accord, qu'il.
            var cut = word.IndexOf('\'');
            if (cut is 1 or 2 && cut < word.Length - 1 && Lookup(word[..(cut + 1)]) != int.MaxValue)
                return Lookup(word[(cut + 1)..]);
        }
        else if (Language == Language.Arabic && word.Length > 3 && word[0] is 'و' or 'ف')
        {
            return Lookup(word[1..]);
        }
        return int.MaxValue;
    }

    /// <summary>Average log-probability of each letter after the two before it; higher is more word-like.</summary>
    public double Score(string word)
    {
        if (word.Length == 0) return double.NegativeInfinity;
        word = Fold(word);
        var sum = 0.0;
        char a = '^', b = '^';
        for (var i = 0; i <= word.Length; i++)
        {
            var c = i < word.Length ? word[i] : '$';
            var three = (Count(a, b, c) + 0.05) / (Count('\0', a, b, context: true) + 0.05 * _alphabet);
            var two = (Count('\0', b, c) + 0.1) / (Count('\0', '\0', b, context: true) + 0.1 * _alphabet);
            sum += Math.Log(0.65 * three + 0.35 * two);
            a = b;
            b = c;
        }
        return sum / (word.Length + 1);
    }

    private void Train(string word, HashSet<char> letters)
    {
        char a = '^', b = '^';
        for (var i = 0; i <= word.Length; i++)
        {
            var c = i < word.Length ? word[i] : '$';
            if (i < word.Length) letters.Add(c);
            Add(Key(a, b, c, false));
            Add(Key('\0', b, c, false));
            Add(Key('\0', a, b, true));
            Add(Key('\0', '\0', b, true));
            a = b;
            b = c;
        }

        void Add(ulong key) => _grams[key] = _grams.GetValueOrDefault(key) + 1;
    }

    private int Count(char a, char b, char c, bool context = false) => _grams.GetValueOrDefault(Key(a, b, c, context));

    private static ulong Key(char a, char b, char c, bool context) =>
        ((ulong)a << 32) | ((ulong)b << 16) | c | (context ? 1UL << 48 : 0);

    // FNV-1a. A collision between 200,000 words is practically impossible with 64 bits.
    private static ulong Hash(string word)
    {
        var hash = 14695981039346656037UL;
        foreach (var c in word) hash = (hash ^ c) * 1099511628211UL;
        return hash;
    }
}
