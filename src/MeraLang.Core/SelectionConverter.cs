using System.Text;

namespace MeraLang.Core;

/// <summary>Re-types existing text as if the same keys had been pressed in another layout.</summary>
public static class SelectionConverter
{
    public static (string Text, Language To)? Convert(string text, IReadOnlyList<LayoutMap> installed)
    {
        if (string.IsNullOrEmpty(text) || installed.Count < 2) return null;

        // The source is the layout that can type the most of the text.
        var source = installed.OrderByDescending(l => Coverage(text, l)).First();
        var arabicSource = source.Language == Language.Arabic;
        // Latin text goes to Arabic when Arabic is installed; Arabic goes to the first Latin layout.
        var target = installed.FirstOrDefault(l => arabicSource ? l.Language != Language.Arabic : l.Language == Language.Arabic)
            ?? installed.FirstOrDefault(l => l.Language != source.Language);
        if (target == null) return null;

        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            KeyStroke stroke;
            // Lam + alef are one key on the Arabic layout.
            if (i + 1 < text.Length && source.TryGetStroke(text.Substring(i, 2), out stroke)) i++;
            else if (!source.TryGetStroke(text[i].ToString(), out stroke))
            {
                result.Append(text[i]);
                continue;
            }
            result.Append(target.TryGet(stroke, out var output) ? output.Text : "");
        }
        return (result.ToString(), target.Language);
    }

    private static int Coverage(string text, LayoutMap layout) =>
        text.Count(c => char.IsLetter(c) && layout.TryGetStroke(c.ToString(), out _));
}
