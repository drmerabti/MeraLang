using System.Text;

namespace MeraLang.Core;

/// <summary>A word boundary key: the character it leaves on screen.</summary>
public enum Boundary { Space, Tab, Enter }

/// <summary>Delete <paramref name="Backspaces"/> characters, type <paramref name="Text"/>, switch layout.</summary>
public sealed record Correction(int Backspaces, string Text, string Original, Language From, Language To);

/// <summary>Follows what is being typed and decides when to correct. Not thread-safe.</summary>
public sealed class TypingSession
{
    // How far back a sentence is remembered.
    private const int MaxSentence = 40;
    private const int MaxWordLength = 40;

    private sealed record Word(KeyStroke[] Strokes, string Typed, Verdict Verdict);

    private readonly Detector _detector;
    private readonly List<KeyStroke> _word = [];
    // The words of the current sentence as typed, each followed by one space on screen.
    private readonly List<Word> _sentence = [];
    private Language _language;
    private bool _overflow;
    private Correction? _last;
    private Boundary _lastBoundary;

    public TypingSession(Detector detector) => _detector = detector;

    public UserWords Words { get; set; } = new();

    /// <summary>True right after a correction, until anything else is typed.</summary>
    public bool CanRevert => _last != null;

    public void Reset()
    {
        _word.Clear();
        _sentence.Clear();
        _overflow = false;
        _last = null;
    }

    public void Type(KeyStroke stroke, Language current)
    {
        _last = null;
        if (current != _language)
        {
            Reset();
            _language = current;
        }
        if (_word.Count >= MaxWordLength) _overflow = true;
        else _word.Add(stroke);
    }

    public void Backspace()
    {
        _last = null;
        if (_overflow) Reset();
        else if (_word.Count > 0) _word.RemoveAt(_word.Count - 1);
        else if (_sentence.Count > 0)
        {
            // The space is gone: the previous word is being edited again.
            _word.AddRange(_sentence[^1].Strokes);
            _sentence.RemoveAt(_sentence.Count - 1);
        }
        else Reset();
    }

    /// <summary>
    /// Call before the boundary key reaches the application. A returned correction covers the words
    /// before the boundary; the caller then sends the boundary key itself.
    /// </summary>
    public Correction? End(Boundary boundary, LayoutMap current, IReadOnlyList<LayoutMap> installed)
    {
        _last = null;
        if (_word.Count == 0 || _overflow || current.Language != _language)
        {
            Reset();
            return null;
        }

        var strokes = _word.ToArray();
        _word.Clear();
        var typed = current.Render(strokes);
        if (typed == null)
        {
            Reset();
            return null;
        }

        var verdict = _detector.Judge(strokes, current, installed, Words);
        var word = new Word(strokes, typed, verdict);
        var confirmed = verdict.Evidence == Evidence.Strong ||
            (verdict.Evidence == Evidence.Weak && _sentence.Any(p => p.Verdict.Evidence == Evidence.Weak && p.Verdict.Target == verdict.Target));

        var target = confirmed ? BestTarget(word, current, installed) : null;
        if (target == null)
        {
            if (boundary != Boundary.Space || EndsSentence(typed)) _sentence.Clear();
            else
            {
                _sentence.Add(word);
                if (_sentence.Count > MaxSentence) _sentence.RemoveAt(0);
            }
            return null;
        }

        // Go back to the start of the sentence, or to the last word that was meant as typed.
        var first = _sentence.Count;
        while (first > 0 && _detector.Belongs(_sentence[first - 1].Strokes, current, target, Words))
            first--;

        var original = new StringBuilder();
        var replacement = new StringBuilder();
        foreach (var held in _sentence.Skip(first))
        {
            original.Append(held.Typed).Append(' ');
            replacement.Append(target.Render(held.Strokes) ?? held.Typed).Append(' ');
        }
        original.Append(typed);
        replacement.Append(target.Render(strokes) ?? typed);
        _sentence.Clear();

        _last = new Correction(original.Length, replacement.ToString(), original.ToString(), current.Language, target.Language);
        _lastBoundary = boundary;
        _language = target.Language;
        return _last;
    }

    private static bool EndsSentence(string typed) => typed.Length > 0 && typed[^1] is '.' or '!' or '?' or '؟';

    /// <summary>
    /// The layout that reads the sentence best. It only differs from the word's own verdict when two
    /// installed languages share keys, such as Arabic and Persian.
    /// </summary>
    private LayoutMap? BestTarget(Word word, LayoutMap current, IReadOnlyList<LayoutMap> installed)
    {
        var chosen = installed.FirstOrDefault(l => l.Language == word.Verdict.Target);
        if (chosen == null) return null;
        var typed = current.Render(word.Strokes);
        var best = Total(chosen);
        foreach (var layout in installed)
        {
            // A rival must turn this very word into another real word.
            if (layout.Language == current.Language || layout == chosen || layout.Render(word.Strokes) == typed ||
                _detector.Weight(word.Strokes, layout) <= 0) continue;
            var total = Total(layout);
            if (total > best) (chosen, best) = (layout, total);
        }
        return chosen;

        // Only the earlier words that would be converted along with this one count.
        double Total(LayoutMap layout)
        {
            var total = _detector.Weight(word.Strokes, layout);
            for (var i = _sentence.Count - 1; i >= 0 && _detector.Belongs(_sentence[i].Strokes, current, layout, Words); i--)
                if (layout.Render(_sentence[i].Strokes) != _sentence[i].Typed)
                    total += _detector.Weight(_sentence[i].Strokes, layout);
            return total;
        }
    }

    /// <summary>
    /// Undo of the last correction, or null. Only possible immediately afterwards and after a space,
    /// because Enter and Tab may have sent the text or moved the focus. The words are then left alone.
    /// </summary>
    public Correction? Revert()
    {
        var last = _last;
        if (last == null || _lastBoundary != Boundary.Space) return null;
        _last = null;
        foreach (var word in last.Original.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            Words.Never(word);
            Words.Never(Detector.Core(word, last.From));
        }
        _language = last.From;
        return new Correction(last.Text.Length + 1, last.Original + " ", last.Text + " ", last.To, last.From);
    }
}
