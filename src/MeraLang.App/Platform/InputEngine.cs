using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using MeraLang.Core;

namespace MeraLang.App.Platform;

/// <summary>
/// Owns the keyboard hook on a dedicated thread. Every field below is touched by that thread only;
/// other threads talk to it through <see cref="Post"/>.
/// </summary>
internal sealed class InputEngine : IDisposable
{
    private const uint WM_WORK = 0x8001;
    private static readonly string[] TerminalClasses =
        ["ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS", "mintty", "PuTTY", "VirtualConsoleClass"];

    private readonly ConcurrentQueue<Action> _work = new();
    private readonly Native.HookProc _keyboardProc, _mouseProc;
    private readonly Native.WinEventProc _eventProc;
    private readonly ManualResetEventSlim _started = new();
    private readonly Thread _thread;
    private readonly FocusGuard _guard = new();
    private readonly HashSet<uint> _swallowed = [];

    private uint _threadId;
    private Settings _settings;
    private bool _pro;
    private readonly DailyQuota _quota;
    // What the last correction did, so that revert undoes exactly that.
    private (bool Replaced, bool Switched) _applied;
    private TypingSession? _session;
    private IReadOnlyList<InstalledLayout> _layouts = [];
    // Only installed and enabled languages have their dictionary in memory.
    private readonly Dictionary<Language, LanguageModel> _models = new();
    private readonly HashSet<Language> _loading = [];
    private string _collected = "";
    private long _layoutsRead;
    private IntPtr _window;
    private bool _windowExcluded;
    private IntPtr _expectedLayout;
    private long _expectedUntil;
    private bool _caps;
    private bool _suspended;
    private volatile bool _ready;
    private (IntPtr, int, int) _focus;

    /// <summary>Raised on the hook thread after a correction, with the target language.</summary>
    public event Action<Language>? Corrected;
    /// <summary>Raised on the hook thread when the Free edition's daily count changes.</summary>
    public event Action? UsageChanged;
    public event Action? ToggleRequested;
    public event Action? ConvertRequested;

    /// <summary>Self-test only: treat synthetic input from another source as typing.</summary>
    public bool AcceptInjected { get; init; }

    public InputEngine(Settings settings, bool pro, DailyQuota quota)
    {
        _quota = quota;
        _settings = settings;
        _pro = pro;
        _keyboardProc = OnKeyboard;
        _mouseProc = OnMouse;
        _eventProc = OnWinEvent;
        _thread = new Thread(Run) { IsBackground = true, Name = "MeraLang input" };
        _thread.Start();
        _started.Wait();

        Post(() =>
        {
            _session = new TypingSession(new Detector(_models));
            ApplyWords();
            RefreshLayouts();
        });
    }

    /// <summary>True once every needed dictionary is loaded.</summary>
    public bool Ready => _ready;

#if SELFTEST
    public System.Collections.Concurrent.ConcurrentQueue<string> Log { get; } = new();
#endif

    [Conditional("SELFTEST")]
    private void Trace(string message)
    {
#if SELFTEST
        Log.Enqueue(message);
#endif
    }

    public void Update(Settings settings, bool pro) => Post(() =>
    {
        _settings = settings;
        _pro = pro;
        _window = IntPtr.Zero;
        _session?.Reset();
        ApplyWords();
        RefreshLayouts();
    });

    private bool Enabled(Language language) => !_settings.DisabledLanguages.Contains(language);

    private List<LayoutMap> ActiveMaps() => _layouts.Select(l => l.Map).Where(m => Enabled(m.Language)).ToList();

    private void RefreshLayouts()
    {
        _layouts = Layouts.Installed();
        _layoutsRead = Environment.TickCount64;

        var needed = _layouts.Select(l => l.Map.Language).Where(Enabled).ToHashSet();
        // With fewer than two languages there is nothing to compare, so load nothing.
        if (needed.Count < 2) needed.Clear();

        var unused = _models.Keys.Where(l => !needed.Contains(l)).ToList();
        foreach (var language in unused) _models.Remove(language);

        foreach (var language in needed)
        {
            if (_models.ContainsKey(language) || !_loading.Add(language)) continue;
            Task.Run(() =>
            {
                var model = LanguageModel.LoadEmbedded(language);
                Post(() =>
                {
                    _loading.Remove(language);
                    _models[language] = model;
                    RefreshLayouts();
                });
            });
        }

        _ready = needed.Count > 0 && needed.All(_models.ContainsKey);
        // Give back the memory used while reading the word lists, once per change.
        var loaded = string.Join(",", _models.Keys.Order());
        if (_loading.Count == 0 && loaded != _collected)
        {
            _collected = loaded;
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        }
    }

    private void ApplyWords()
    {
        if (_session == null) return;
        var words = new UserWords();
        if (_pro)
        {
            foreach (var word in _settings.NeverWords) words.Never(word);
            foreach (var word in _settings.AlwaysWords) words.Always(word);
        }
        _session.Words = words;
    }

    private void Post(Action action)
    {
        _work.Enqueue(action);
        Native.PostThreadMessageW(_threadId, WM_WORK, IntPtr.Zero, IntPtr.Zero);
    }

    private void Run()
    {
        _threadId = Native.GetCurrentThreadId();
        _caps = (Native.GetKeyState(Native.VK_CAPITAL) & 1) != 0;
        var module = Native.GetModuleHandleW(null);
        var keyboard = Native.SetWindowsHookExW(Native.WH_KEYBOARD_LL, _keyboardProc, module, 0);
        var mouse = Native.SetWindowsHookExW(Native.WH_MOUSE_LL, _mouseProc, module, 0);
        var foreground = Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _eventProc, 0, 0, 0);
        var focus = Native.SetWinEventHook(Native.EVENT_OBJECT_FOCUS, Native.EVENT_OBJECT_FOCUS, IntPtr.Zero, _eventProc, 0, 0, 0);
        _started.Set();

        while (Native.GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            if (message.message == WM_WORK)
                while (_work.TryDequeue(out var action)) action();
            else
            {
                Native.TranslateMessage(ref message);
                Native.DispatchMessageW(ref message);
            }
        }

        Native.UnhookWindowsHookEx(keyboard);
        Native.UnhookWindowsHookEx(mouse);
        Native.UnhookWinEvent(foreground);
        Native.UnhookWinEvent(focus);
    }

    /// <summary>While the user is choosing a hotkey, every key goes through untouched.</summary>
    public void Suspend(bool suspended) => Post(() =>
    {
        _suspended = suspended;
        _session?.Reset();
    });

    public void Switch(Language language) => Post(() => SwitchTo(language));

    private void OnWinEvent(IntPtr hook, uint type, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        // Some applications repeat the focus event for the same control while the user types.
        if (type == Native.EVENT_OBJECT_FOCUS && _focus == (hwnd, idObject, idChild)) return;
        _focus = (hwnd, idObject, idChild);
        Trace($"event {type:X} {hwnd:X} {idObject} {idChild}");
        _guard.FocusChanged();
        _session?.Reset();
    }

    private IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        var message = (int)wParam;
        if (code >= 0 && message is Native.WM_LBUTTONDOWN or Native.WM_RBUTTONDOWN or Native.WM_MBUTTONDOWN)
        {
            _session?.Reset();
            // A click can move to another box without a focus event.
            _guard.FocusChanged();
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private IntPtr OnKeyboard(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                var key = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                var message = (int)wParam;
                if (key.dwExtraInfo != Injector.Marker && Handle(key, message is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN))
                    return 1;
            }
            catch (Exception e)
            {
                // An exception must never escape a hook: it would take the process down.
                Debug.WriteLine(e);
                _session?.Reset();
            }
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private static bool Down(int vk) => (Native.GetAsyncKeyState(vk) & 0x8000) != 0;

    /// <summary>Returns true when the key must not reach the application.</summary>
    private bool Handle(Native.KBDLLHOOKSTRUCT key, bool down)
    {
        var vk = (int)key.vkCode;
        // Swallow the release of any key whose press we swallowed.
        if (!down) return _swallowed.Remove(key.vkCode);
        if (_suspended) return false;

        if (vk == Native.VK_CAPITAL) _caps = !_caps;
        if (vk is Native.VK_SHIFT or Native.VK_CONTROL or Native.VK_MENU or Native.VK_CAPITAL or Native.VK_LWIN or Native.VK_RWIN
            or (>= Native.VK_LSHIFT and <= Native.VK_RMENU))
            return false;

        if ((key.flags & Native.LLKHF_INJECTED) != 0 && !AcceptInjected)
        {
            // Other programs typing (password managers, remote tools): stay out of the way.
            _session?.Reset();
            return false;
        }

        bool shift = Down(Native.VK_SHIFT), control = Down(Native.VK_CONTROL), alt = Down(Native.VK_MENU);
        var win = Down(Native.VK_LWIN) || Down(Native.VK_RWIN);
        var modifiers = (alt ? 1 : 0) | (control ? 2 : 0) | (shift ? 4 : 0) | (win ? 8 : 0);

        if (Matches(_settings.ToggleKey, vk, modifiers))
        {
            _session?.Reset();
            ToggleRequested?.Invoke();
            return Swallow(key);
        }
        if (_pro && Matches(_settings.ConvertKey, vk, modifiers))
        {
            _session?.Reset();
            ConvertRequested?.Invoke();
            return Swallow(key);
        }

        var session = _session;
        if (session == null || !_settings.Enabled) return false;

        if (session.CanRevert && Matches(_settings.RevertKey, vk, modifiers))
        {
            var undo = session.Revert();
            if (undo != null)
            {
                Apply(undo, 0, _applied.Replaced, _applied.Switched);
                if (!_pro)
                {
                    _quota.Refund(_applied.Replaced, _applied.Switched);
                    UsageChanged?.Invoke();
                }
                return Swallow(key);
            }
        }

        var altGr = Down(Native.VK_RMENU) && control;
        if (win || (!altGr && (control || alt)) || vk == Native.VK_PACKET)
        {
            session.Reset();
            return false;
        }

        if (vk == Native.VK_BACK)
        {
            session.Backspace();
            return false;
        }

        var layout = Focused(out var excluded);
        Trace($"key vk={vk:X2} scan={key.scanCode:X2} flags={key.flags:X} layout={layout?.Map.Language.ToString() ?? "none"} excluded={excluded} safe={_guard.IsSafe}");
        if (layout == null || excluded || !_guard.IsSafe || !Enabled(layout.Map.Language))
        {
            session.Reset();
            return false;
        }

        if (vk is Native.VK_SPACE or Native.VK_RETURN or Native.VK_TAB)
        {
            var boundary = vk == Native.VK_SPACE ? Boundary.Space : vk == Native.VK_TAB ? Boundary.Tab : Boundary.Enter;
            var allowed = _pro ? (Replace: !_settings.SwitchOnly, Switch: true) : _quota.Allowance(_settings.SwitchOnly);
            if (!allowed.Replace && !allowed.Switch)
            {
                // Today's free uses are spent.
                session.Reset();
                return false;
            }
            var correction = session.End(boundary, layout.Map, ActiveMaps());
            Trace(correction == null ? "no correction" : $"correction -{correction.Backspaces} '{correction.Text}'");
            if (correction == null) return false;
            _applied = allowed;
            Apply(correction, vk, allowed.Replace, allowed.Switch);
            if (!_pro)
            {
                _quota.Use(allowed.Replace, allowed.Switch);
                UsageChanged?.Invoke();
            }
            Corrected?.Invoke(correction.To);
            // When the text stays, the boundary key goes through untouched.
            return allowed.Replace && Swallow(key);
        }

        var extended = (key.flags & Native.LLKHF_EXTENDED) != 0;
        var stroke = new KeyStroke((ushort)key.scanCode, shift, altGr, _caps);
        if (!extended && layout.Map.TryGet(stroke, out _)) session.Type(stroke, layout.Map.Language);
        else session.Reset();
        return false;
    }

    private static bool Matches(Hotkey hotkey, int vk, int modifiers) =>
        hotkey.Key != 0 && hotkey.Key == vk && hotkey.Modifiers == modifiers;

    private bool Swallow(Native.KBDLLHOOKSTRUCT key)
    {
        _swallowed.Add(key.vkCode);
        return true;
    }

    private void Apply(Correction correction, int boundaryKey, bool replace, bool switchLayout)
    {
        if (replace) Injector.Replace(correction.Backspaces, correction.Text, boundaryKey);
        if (switchLayout) SwitchTo(correction.To);
    }

    private void SwitchTo(Language language)
    {
        // Selection conversion can ask for a switch before anything has been typed.
        if (_layouts.Count == 0) _layouts = Layouts.Installed();
        var layout = _layouts.FirstOrDefault(l => l.Map.Language == language);
        if (layout == null) return;
        var window = Native.GetForegroundWindow();
        var thread = Native.GetWindowThreadProcessId(window, out _);
        var info = new Native.GUITHREADINFO { cbSize = Marshal.SizeOf<Native.GUITHREADINFO>() };
        var target = Native.GetGUIThreadInfo(thread, ref info) && info.hwndFocus != IntPtr.Zero ? info.hwndFocus : window;
        Native.PostMessageW(target, Native.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, layout.Handle);
        // The application applies the change a little later.
        _expectedLayout = layout.Handle;
        _expectedUntil = Environment.TickCount64 + 500;
    }

    /// <summary>The layout of the focused window and whether that window is excluded.</summary>
    private InstalledLayout? Focused(out bool excluded)
    {
        var now = Environment.TickCount64;
        if (_layouts.Count == 0 || now - _layoutsRead > 5000) RefreshLayouts();

        var window = Native.GetForegroundWindow();
        var thread = Native.GetWindowThreadProcessId(window, out var process);
        if (window != _window)
        {
            _window = window;
            _windowExcluded = IsExcluded(window, process);
            _expectedUntil = 0;
        }
        excluded = _windowExcluded;

        var handle = Native.GetKeyboardLayout(thread);
        if (now < _expectedUntil)
        {
            if (handle == _expectedLayout) _expectedUntil = 0;
            else handle = _expectedLayout;
        }
        return _layouts.FirstOrDefault(l => l.Handle == handle)
            ?? _layouts.FirstOrDefault(l => l.Map.Language == Layouts.LanguageOf(handle));
    }

    private bool IsExcluded(IntPtr window, uint process)
    {
        if (window == IntPtr.Zero || process == Environment.ProcessId && !AcceptInjected) return true;
        var name = new StringBuilder(128);
        Native.GetClassNameW(window, name, name.Capacity);
        if (_settings.SkipTerminals && TerminalClasses.Contains(name.ToString())) return true;
        if (!_pro || _settings.ExcludedApps.Count == 0) return false;
        try
        {
            using var running = Process.GetProcessById((int)process);
            var executable = running.ProcessName;
            return _settings.ExcludedApps.Any(a =>
                string.Equals(Path.GetFileNameWithoutExtension(a.Trim()), executable, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Native.PostThreadMessageW(_threadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(2000);
        _guard.Dispose();
    }
}
