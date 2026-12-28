using System.Text;

namespace MeraLang.Core;

/// <summary>A word boundary key: the character it leaves on screen.</summary>
public enum Boundary { Space, Tab, Enter }

/// <summary>Delete <paramref name="Backspaces"/> characters, type <paramref name="Text"/>, switch layout.</summary>
public sealed record Correction(int Backspaces, string Text, string Original, Language From, Language To);

/// <summary>Follows what is being typed and decides when to correct. Not thread-safe.</summary>
public sealed class TypingSession
{
    private const int MaxPending = 3;
    private const int MaxWordLength = 40;

    private sealed record Word(KeyStroke[] Strokes, string Typed, Verdict Verdict);

    private readonly Detector _detector;
    private readonly List<KeyStroke> _word = [];
    private readonly List<Word> _pending = [];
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
        _pending.Clear();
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
        if (_word.Count > 0 && !_overflow) _word.RemoveAt(_word.Count - 1);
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
            (verdict.Evidence == Evidence.Weak && _pending.Any(p => p.Verdict.Evidence == Evidence.Weak && p.Verdict.Target == verdict.Target));

        if (!confirmed)
        {
            if (verdict.Evidence == Evidence.None || boundary != Boundary.Space) _pending.Clear();
            else
            {
                _pending.Add(word);
                if (_pending.Count > MaxPending) _pending.RemoveAt(0);
            }
            return null;
        }

        var target = installed.FirstOrDefault(l => l.Language == verdict.Target);
        if (target == null) return null;

        // Take the trailing run of held words that agree with the target.
        var first = _pending.Count;
        while (first > 0 && (_pending[first - 1].Verdict.Evidence == Evidence.Neutral || _pending[first - 1].Verdict.Target == verdict.Target))
            first--;

        var original = new StringBuilder();
        var replacement = new StringBuilder();
        foreach (var held in _pending.Skip(first))
        {
            original.Append(held.Typed).Append(' ');
            replacement.Append(target.Render(held.Strokes) ?? held.Typed).Append(' ');
        }
        original.Append(typed);
        replacement.Append(target.Render(strokes) ?? typed);
        _pending.Clear();

        _last = new Correction(original.Length, replacement.ToString(), original.ToString(), current.Language, target.Language);
        _lastBoundary = boundary;
        _language = target.Language;
        return _last;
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
            Words.Never(Detector.Core(word));
        }
        _language = last.From;
        return new Correction(last.Text.Length + 1, last.Original + " ", last.Text + " ", last.To, last.From);
    }
}
