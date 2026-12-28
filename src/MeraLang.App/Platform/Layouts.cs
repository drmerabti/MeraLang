using MeraLang.Core;

namespace MeraLang.App.Platform;

/// <summary>An installed Windows keyboard layout and its character table.</summary>
internal sealed record InstalledLayout(IntPtr Handle, LayoutMap Map);

internal static class Layouts
{
    private static readonly ushort[] ScanCodes =
    [
        0x29, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D,
        0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B, 0x2B,
        0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28,
        0x56, 0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35,
    ];

    public static Language? LanguageOf(IntPtr layout) => ((long)layout & 0x3FF) switch
    {
        0x01 => Language.Arabic,
        0x0C => Language.French,
        0x09 => Language.English,
        0x0A => Language.Spanish,
        0x07 => Language.German,
        0x1F => Language.Turkish,
        0x19 => Language.Russian,
        0x29 => Language.Persian,
        _ => null,
    };

    /// <summary>The first installed layout of each supported language.</summary>
    public static IReadOnlyList<InstalledLayout> Installed()
    {
        var handles = new IntPtr[Math.Max(0, Native.GetKeyboardLayoutList(0, null))];
        var count = Native.GetKeyboardLayoutList(handles.Length, handles);
        var result = new List<InstalledLayout>();
        foreach (var handle in handles.Take(count))
            if (LanguageOf(handle) is { } language && result.All(l => l.Map.Language != language))
                result.Add(new InstalledLayout(handle, Read(handle, language)));
        return result;
    }

    /// <summary>Asks Windows what every key produces in this layout.</summary>
    public static LayoutMap Read(IntPtr layout, Language language)
    {
        var keys = new Dictionary<KeyStroke, KeyOutput>();
        var state = new byte[256];
        var buffer = new char[8];
        foreach (var scan in ScanCodes)
        {
            var vk = Native.MapVirtualKeyExW(scan, 1 /* scan code to VK */, layout);
            if (vk == 0) continue;
            for (var flags = 0; flags < 8; flags++)
            {
                bool shift = (flags & 1) != 0, altGr = (flags & 2) != 0, caps = (flags & 4) != 0;
                Array.Clear(state);
                if (shift) state[Native.VK_SHIFT] = 0x80;
                if (altGr) state[Native.VK_CONTROL] = state[Native.VK_MENU] = 0x80;
                if (caps) state[Native.VK_CAPITAL] = 0x01;
                // Flag 4: do not disturb the keyboard's dead-key state.
                var length = Native.ToUnicodeEx(vk, scan, state, buffer, buffer.Length, 4, layout);
                if (length == 0) continue;
                // A negative length marks a dead key; its accent is the first character.
                var text = new string(buffer, 0, length < 0 ? 1 : length);
                if (text.Any(char.IsControl)) continue;
                keys[new KeyStroke(scan, shift, altGr, caps)] = new KeyOutput(text, length < 0);
            }
        }
        return new LayoutMap(language, keys);
    }
}
