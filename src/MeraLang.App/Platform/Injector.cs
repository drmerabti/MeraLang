using System.Runtime.InteropServices;

namespace MeraLang.App.Platform;

/// <summary>Sends keystrokes. Ours carry a marker so that the hook ignores them.</summary>
internal static class Injector
{
    public static readonly UIntPtr Marker = 0x4D4C4E47; // "MLNG"

    private const uint KEYEVENTF_KEYUP = 0x2, KEYEVENTF_UNICODE = 0x4;

    public static void Replace(int backspaces, string text, int boundaryKey = 0)
    {
        var inputs = new List<Native.INPUT>((backspaces + text.Length + 1) * 2);
        for (var i = 0; i < backspaces; i++) Key(inputs, Native.VK_BACK, 0x0E);
        foreach (var c in text)
        {
            inputs.Add(Input(0, c, KEYEVENTF_UNICODE));
            inputs.Add(Input(0, c, KEYEVENTF_UNICODE | KEYEVENTF_KEYUP));
        }
        if (boundaryKey != 0) Key(inputs, boundaryKey, ScanFor(boundaryKey));
        Send(inputs);
    }

    public static void Chord(int modifier, int key)
    {
        Send(
        [
            Input((ushort)modifier, 0, 0), Input((ushort)key, 0, 0),
            Input((ushort)key, 0, KEYEVENTF_KEYUP), Input((ushort)modifier, 0, KEYEVENTF_KEYUP),
        ]);
    }

    private static ushort ScanFor(int vk) => vk switch
    {
        Native.VK_SPACE => 0x39,
        Native.VK_RETURN => 0x1C,
        Native.VK_TAB => 0x0F,
        _ => 0,
    };

    private static void Key(List<Native.INPUT> inputs, int vk, ushort scan)
    {
        inputs.Add(Input((ushort)vk, scan, 0));
        inputs.Add(Input((ushort)vk, scan, KEYEVENTF_KEYUP));
    }

    private static Native.INPUT Input(ushort vk, ushort scan, uint flags) => new()
    {
        type = 1,
        u = new Native.InputUnion { ki = new Native.KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags, dwExtraInfo = Marker } },
    };

    private static void Send(List<Native.INPUT> inputs)
    {
        if (inputs.Count > 0) Native.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<Native.INPUT>());
    }
}
