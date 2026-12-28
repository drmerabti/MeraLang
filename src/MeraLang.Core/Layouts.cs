using System.Text;

namespace MeraLang.Core;

public enum Language { Arabic, French, English, Spanish, German, Turkish, Russian, Persian }

/// <summary>One physical key press, independent of the active layout.</summary>
public readonly record struct KeyStroke(ushort ScanCode, bool Shift = false, bool AltGr = false, bool Caps = false);

/// <summary>What a key produces. A dead key waits for the next character (French ^ and ¨).</summary>
public readonly record struct KeyOutput(string Text, bool Dead = false);

/// <summary>The characters that one keyboard layout produces for each physical key.</summary>
public sealed class LayoutMap
{
    private readonly Dictionary<KeyStroke, KeyOutput> _keys;
    private Dictionary<string, KeyStroke>? _reverse;

    public LayoutMap(Language language, Dictionary<KeyStroke, KeyOutput> keys)
    {
        Language = language;
        _keys = keys;
    }

    public Language Language { get; }

    public bool TryGet(KeyStroke stroke, out KeyOutput output) => _keys.TryGetValue(stroke, out output);

    /// <summary>Text the given key presses produce, or null if a key has no character in this layout.</summary>
    public string? Render(IReadOnlyList<KeyStroke> strokes)
    {
        var text = new StringBuilder(strokes.Count);
        string? dead = null;
        foreach (var stroke in strokes)
        {
            if (!_keys.TryGetValue(stroke, out var output)) return null;
            if (output.Dead)
            {
                if (dead != null) text.Append(dead);
                dead = output.Text;
                continue;
            }
            if (dead != null)
            {
                text.Append(Compose(dead, output.Text));
                dead = null;
                continue;
            }
            text.Append(output.Text);
        }
        if (dead != null) text.Append(dead);
        return text.ToString();
    }

    private static string Compose(string dead, string next)
    {
        var combining = dead switch { "^" => "\u0302", "¨" => "\u0308", "`" => "\u0300", "´" => "\u0301", "~" => "\u0303", _ => null };
        if (combining != null && next.Length == 1)
        {
            var composed = (next + combining).Normalize(NormalizationForm.FormC);
            if (composed.Length == 1) return composed;
        }
        return next == " " ? dead : dead + next;
    }

    /// <summary>Key presses that would type <paramref name="text"/>; used to convert selected text.</summary>
    public bool TryGetStroke(string text, out KeyStroke stroke)
    {
        if (_reverse == null)
        {
            var reverse = new Dictionary<string, KeyStroke>();
            // Plain keys win over Shift and AltGr when a character exists more than once.
            foreach (var pair in _keys.OrderBy(p => p.Key.Caps).ThenBy(p => p.Key.AltGr).ThenBy(p => p.Key.Shift).ThenBy(p => p.Key.ScanCode))
                if (!pair.Value.Dead) reverse.TryAdd(pair.Value.Text, pair.Key);
            _reverse = reverse;
        }
        return _reverse.TryGetValue(text, out stroke);
    }
}
