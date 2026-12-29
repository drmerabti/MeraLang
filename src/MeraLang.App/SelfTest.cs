#if SELFTEST
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MeraLang.App.Platform;
using MeraLang.App.UI;
using MeraLang.Core;

namespace MeraLang.App;

/// <summary>CI check on real Windows: installed layouts, screenshots, and typing through the hook.</summary>
internal static class SelfTest
{
    [DllImport("user32.dll")] private static extern IntPtr ActivateKeyboardLayout(IntPtr layout, uint flags);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);

    public static async Task<int> RunAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        var log = new StringBuilder();
        var failures = 0;

        void Check(bool ok, string what)
        {
            log.AppendLine($"{(ok ? "PASS" : "FAIL")} {what}");
            if (!ok) failures++;
            File.WriteAllText(Path.Combine(folder, "selftest.log"), log.ToString());
        }

        try
        {
            var handles = new Dictionary<Language, IntPtr>
            {
                [Language.Arabic] = Native.LoadKeyboardLayoutW("00000401", 0),
                [Language.French] = Native.LoadKeyboardLayoutW("0000040C", 0),
                [Language.English] = Native.LoadKeyboardLayoutW("00000409", 0),
                [Language.Spanish] = Native.LoadKeyboardLayoutW("0000040A", 0),
                [Language.German] = Native.LoadKeyboardLayoutW("00000407", 0),
                [Language.Turkish] = Native.LoadKeyboardLayoutW("0000041F", 0),
                [Language.Russian] = Native.LoadKeyboardLayoutW("00000419", 0),
                [Language.Persian] = Native.LoadKeyboardLayoutW("00000429", 0),
            };
            foreach (var (language, handle) in handles)
            {
                var real = Layouts.Read(handle, language);
                var expected = BuiltInLayouts.For(language);
                var differences = new List<string>();
                for (ushort scan = 0x10; scan <= 0x35; scan++)
                {
                    var stroke = new KeyStroke(scan);
                    if (!expected.TryGet(stroke, out var want)) continue;
                    var got = real.TryGet(stroke, out var output) ? output.Text : "";
                    if (got != want.Text) differences.Add($"{scan:X2}:{want.Text}/{got}");
                }
                Check(differences.Count == 0, $"{language} layout matches the reference {string.Join(" ", differences)}");
            }

            foreach (var code in new[] { "en", "ar" })
            foreach (var theme in new[] { ThemeMode.Light, ThemeMode.Dark })
            {
                Loc.Instance.Use(code);
                Application.Current.ThemeMode = theme;
                var window = new MainWindow();
                window.Show();
                for (var page = 0; page < 4; page++)
                {
                    window.ShowPage(page);
                    await Task.Delay(400);
                    Capture(window, Path.Combine(folder, $"{code}-{theme.Value}-{page}.png"));
                }
                window.Close();
                var pro = new ProWindow();
                pro.Show();
                await Task.Delay(400);
                Capture(pro, Path.Combine(folder, $"{code}-{theme.Value}-pro.png"));
                pro.Close();
            }
            Loc.Instance.Use("en");
            await TypingAsync(handles[Language.English], Check);
        }
        catch (Exception e)
        {
            Check(false, e.ToString());
        }
        return failures == 0 ? 0 : 1;
    }

    private static async Task TypingAsync(IntPtr english, Action<bool, string> check)
    {
        var box = new TextBox();
        var window = new Window { Width = 400, Height = 120, Content = box, Topmost = true };
        window.Show();
        window.Activate();
        SetForegroundWindow(new WindowInteropHelper(window).Handle);
        box.Focus();

        using var engine = new InputEngine(new Settings(), pro: false, new DailyQuota()) { AcceptInjected = true };
        for (var i = 0; i < 100 && !engine.Ready; i++) await Task.Delay(100);
        check(engine.Ready, "dictionaries load");

        // Scan codes of "hgsghl ugd;l " on a US keyboard.
        ushort[] sentence = [0x23, 0x22, 0x1F, 0x22, 0x23, 0x26, 0x39, 0x16, 0x22, 0x20, 0x27, 0x26, 0x39];
        ActivateKeyboardLayout(english, 0);
        await Task.Delay(1000);
        await Press(sentence);
        var corrected = box.Text == "السلام عليكم ";
        check(corrected, $"wrong-layout Arabic is corrected (got '{box.Text}')");
        if (!corrected) check(false, "trace: " + string.Join(" | ", engine.Log));

        // "fsl hggi hgvplk hgvpdl " — the whole sentence must be fixed from its first word.
        box.Clear();
        ActivateKeyboardLayout(english, 0);
        await Task.Delay(1000);
        await Press([0x21, 0x1F, 0x26, 0x39, 0x23, 0x22, 0x22, 0x17, 0x39, 0x23, 0x22, 0x2F, 0x19, 0x26, 0x25, 0x39,
            0x23, 0x22, 0x2F, 0x19, 0x20, 0x26, 0x39]);
        check(box.Text == "بسم الله الرحمن الرحيم ", $"the whole sentence is corrected (got '{box.Text}')");

        box.Clear();
        ActivateKeyboardLayout(english, 0);
        await Task.Delay(1000);
        await Press(sentence[..7]);
        var before = box.Text;
        await Press([0x45], Native.VK_PAUSE);
        check(before == "السلام " && box.Text == "hgsghl ", $"Pause reverts (got '{before}' then '{box.Text}')");

        // Free edition with today's uses spent: nothing is corrected.
        var spent = new DailyQuota();
        for (var i = 0; i < DailyQuota.Limit; i++) spent.Use(true, true);
        engine.Dispose();
        using var limited = new InputEngine(new Settings(), pro: false, spent) { AcceptInjected = true };
        for (var i = 0; i < 100 && !limited.Ready; i++) await Task.Delay(100);
        box.Clear();
        ActivateKeyboardLayout(english, 0);
        await Task.Delay(1000);
        await Press(sentence);
        check(box.Text == "hgsghl ugd;l ", $"the daily limit stops correction (got '{box.Text}')");
        window.Close();
    }

    private static async Task Press(ushort[] scans, int virtualKey = 0)
    {
        foreach (var scan in scans)
        {
            var down = new Native.INPUT
            {
                type = 1,
                u = new Native.InputUnion
                {
                    ki = new Native.KEYBDINPUT { wVk = (ushort)virtualKey, wScan = scan, dwFlags = virtualKey == 0 ? 0x8u : 0u },
                },
            };
            var up = down;
            up.u.ki.dwFlags |= 0x2;
            Native.SendInput(1, [down], Marshal.SizeOf<Native.INPUT>());
            Native.SendInput(1, [up], Marshal.SizeOf<Native.INPUT>());
            await Task.Delay(60);
        }
        await Task.Delay(500);
    }

    private static void Capture(Window window, string path)
    {
        var content = (FrameworkElement)window.Content;
        var size = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            // The Mica backdrop is drawn by Windows and cannot be captured; use a flat stand-in.
            var dark = path.Contains("Dark");
            context.DrawRectangle(new SolidColorBrush(dark ? Color.FromRgb(32, 32, 32) : Color.FromRgb(243, 243, 243)), null, size);
            context.DrawRectangle(new VisualBrush(content), null, size);
        }
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
#endif
