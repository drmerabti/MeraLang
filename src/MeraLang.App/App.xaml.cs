using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MeraLang.App.Platform;
using MeraLang.App.UI;
using MeraLang.Core;

namespace MeraLang.App;

public partial class App : Application
{
    private Mutex? _instance;
    private EventWaitHandle? _show;
    private TrayIcon? _tray;
    private MainWindow? _window;
    private DispatcherTimer? _saveTimer;

    internal Settings Settings { get; private set; } = new();
    internal InputEngine? Engine { get; private set; }
    internal bool IsPro { get; private set; }
    internal DailyQuota Quota { get; private set; } = new();
    private ProWindow? _limitWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if SELFTEST
        if (e.Args is ["--selftest", var folder, ..])
        {
            Shutdown(await SelfTest.RunAsync(folder));
            return;
        }
#endif
        // Both editions share the names: two keyboard hooks would correct each other.
        _instance = new Mutex(true, "Local\\MeraLang.Instance", out var first);
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\MeraLang.Show");
        if (!first)
        {
            _show.Set();
            Shutdown();
            return;
        }
        ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => Dispatcher.BeginInvoke(ShowSettings), null, -1, false);

        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            MessageBox.Show(args.Exception.Message, AppEnvironment.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
        };

        var firstRun = !System.IO.File.Exists(AppEnvironment.SettingsPath);
        Settings = Settings.Load(AppEnvironment.SettingsPath);
        Quota = new DailyQuota(Settings.Usage);
        Loc.Instance.Use(Settings.UiLanguage);
        ApplyTheme();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _saveTimer.Tick += (_, _) => Save();

        Engine = new InputEngine(Settings.Clone(), IsPro, Quota);
        Engine.UsageChanged += () => Dispatcher.BeginInvoke(OnUsageChanged);
        Engine.Corrected += language => Dispatcher.BeginInvoke(() => Count(language));
        Engine.ToggleRequested += () => Dispatcher.BeginInvoke(() => Change(s => s.Enabled = !s.Enabled));
        Engine.ConvertRequested += () => Dispatcher.BeginInvoke(async () => await SelectionService.ConvertAsync(Engine, Settings.DisabledLanguages));

        _tray = new TrayIcon { BuildMenu = BuildTrayMenu };
        _tray.Open += ShowSettings;
        UpdateTray();

        if (firstRun) Save();
        if (!Settings.StartupApplied) await EnableStartupOnceAsync();
        var silent = e.Args.Contains("--tray") || AppEnvironment.StartedByStartupTask;
        if (firstRun || !silent) ShowSettings();

        SetPro(AppEnvironment.IsTestBuild ? Settings.TestPro : await AppEnvironment.HasProAsync());
        ProPrice = await AppEnvironment.ProPriceAsync();
    }

    internal string ProPrice { get; private set; } = AppEnvironment.DefaultProPrice;

    private async Task EnableStartupOnceAsync()
    {
        try
        {
            await AppEnvironment.SetStartsWithWindowsAsync(true);
            Change(s => s.StartupApplied = true);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or System.IO.IOException)
        {
            System.Diagnostics.Debug.WriteLine(e); // Tried again at the next start.
        }
    }

    /// <summary>The "Get Pro" button: a Store purchase, or a pretend one in the test build.</summary>
    internal async Task BuyProAsync(Window owner)
    {
        if (AppEnvironment.IsTestBuild)
        {
            var answer = MessageBox.Show(owner, Loc.Instance["test_purchase"], AppEnvironment.Name,
                MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel,
                Loc.Instance.RightToLeft ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : MessageBoxOptions.None);
            if (answer != MessageBoxResult.OK) return;
            Change(s => s.TestPro = true);
            SetPro(true);
        }
        else if (await AppEnvironment.BuyProAsync(new System.Windows.Interop.WindowInteropHelper(owner).Handle))
        {
            SetPro(true);
        }
    }

    /// <summary>Test build only: forget the pretend purchase.</summary>
    internal void BackToFree()
    {
        // Start the whole free journey again, including the daily limit.
        Quota.Reset();
        Change(s =>
        {
            s.TestPro = false;
            s.LimitNoticeDay = "";
        });
        SetPro(false);
    }

    internal void SetPro(bool value)
    {
        if (IsPro == value) return;
        IsPro = value;
        Engine?.Update(Settings.Clone(), IsPro);
        _window?.Refresh();
    }

    /// <summary>Applies one change to the settings, saves it and tells everyone.</summary>
    internal void Change(Action<Settings> change)
    {
        change(Settings);
        Save();
        Engine?.Update(Settings.Clone(), IsPro);
        UpdateTray();
        _window?.Refresh();
    }

    internal void ApplyTheme() => ThemeMode = Settings.Theme switch
    {
        ThemeChoice.Light => ThemeMode.Light,
        ThemeChoice.Dark => ThemeMode.Dark,
        _ => ThemeMode.System,
    };

    internal void ChangeLanguage(string code)
    {
        Loc.Instance.Use(code);
        Change(s => s.UiLanguage = code);
    }

    private void Count(Language language)
    {
        var key = language.ToString();
        Settings.Statistics[key] = Settings.Statistics.GetValueOrDefault(key) + 1;
        _window?.RefreshStatistics();
        // Batched: a disk write per correction would be wasteful.
        _saveTimer?.Start();
    }

    private void OnUsageChanged()
    {
        _window?.RefreshUsage();
        _saveTimer?.Start();
        if (IsPro || !Quota.LimitReached || Settings.LimitNoticeDay == Quota.Today) return;

        // Once a day, and without taking the keyboard away from what is being typed.
        Settings.LimitNoticeDay = Quota.Today;
        Save();
        if (_limitWindow != null) return;
        _limitWindow = new ProWindow(this, limitReached: true)
        {
            ShowActivated = false,
            ShowInTaskbar = true,
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        _limitWindow.Closed += (_, _) => _limitWindow = null;
        _limitWindow.Show();
    }

    private void Save()
    {
        _saveTimer?.Stop();
        Settings.Usage = Quota.Snapshot();
        try
        {
            Settings.Save(AppEnvironment.SettingsPath);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine(e);
        }
    }

    internal void ShowSettings()
    {
        if (_window == null)
        {
            _window = new MainWindow(this);
            _window.Closed += (_, _) => _window = null;
            _window.Show();
        }
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void UpdateTray() => _tray?.SetTip(
        Settings.Enabled ? AppEnvironment.Name : $"{AppEnvironment.Name} ({Loc.Instance["tray_paused"]})");

    private ContextMenu BuildTrayMenu()
    {
        var menu = new ContextMenu
        {
            FlowDirection = Loc.Instance.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        };
        Add("enabled", () => Change(s => s.Enabled = !s.Enabled), Settings.Enabled);
        Add("switch_only", () => Change(s => s.SwitchOnly = !s.SwitchOnly), Settings.SwitchOnly);
        menu.Items.Add(new Separator());
        Add("tray_settings", ShowSettings);
        Add("tray_exit", Shutdown);
        return menu;

        void Add(string key, Action action, bool isChecked = false)
        {
            var item = new MenuItem { Header = Loc.Instance[key], IsChecked = isChecked };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_saveTimer?.IsEnabled == true) Save();
        _tray?.Dispose();
        Engine?.Dispose();
        _show?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
