using System.Runtime.InteropServices;
using System.Windows;
using MeraLang.Core;

namespace MeraLang.App.Platform;

/// <summary>Converts the selected text of the active application through the clipboard.</summary>
internal static class SelectionService
{
    public static async Task ConvertAsync(InputEngine engine, IReadOnlyList<Language> disabled)
    {
        // Wait for the hotkey to be released, or Ctrl+C would become Ctrl+Shift+C.
        for (var i = 0; i < 100 && ModifierDown(); i++) await Task.Delay(20);
        if (ModifierDown()) return;
        try
        {
            var previous = Clipboard.ContainsText() ? Clipboard.GetText() : null;
            Clipboard.Clear();
            Injector.Chord(Native.VK_CONTROL, 'C');
            var selected = "";
            for (var i = 0; i < 25 && selected.Length == 0; i++)
            {
                await Task.Delay(20);
                if (Clipboard.ContainsText()) selected = Clipboard.GetText();
            }
            var converted = selected.Length is > 0 and <= 20_000
                ? SelectionConverter.Convert(selected,
                    Layouts.Installed().Select(l => l.Map).Where(m => !disabled.Contains(m.Language)).ToList())
                : null;
            if (converted is { } result)
            {
                Clipboard.SetText(result.Text);
                Injector.Chord(Native.VK_CONTROL, 'V');
                engine.Switch(result.To);
                await Task.Delay(400);
            }
            if (previous != null) Clipboard.SetText(previous);
            else Clipboard.Clear();
        }
        catch (COMException)
        {
            // Another program holds the clipboard; nothing was changed in the document.
        }
    }

    private static bool ModifierDown() => new[] { Native.VK_SHIFT, Native.VK_CONTROL, Native.VK_MENU, Native.VK_LWIN, Native.VK_RWIN }
        .Any(k => (Native.GetAsyncKeyState(k) & 0x8000) != 0);
}
