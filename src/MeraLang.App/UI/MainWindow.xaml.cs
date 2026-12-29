using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MeraLang.App.Platform;
using MeraLang.Core;

namespace MeraLang.App.UI;

public partial class MainWindow : Window
{
    private readonly App? _app;
    private readonly Settings _preview = new();
    private Button? _capturing;
    private bool _refreshing;

    private Settings Settings => _app?.Settings ?? _preview;

    public MainWindow() : this(null)
    {
    }

    internal MainWindow(App? app)
    {
        _app = app;
        InitializeComponent();
        Title = AppEnvironment.Name;
        VersionText.Text = $"{AppEnvironment.Name} {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}";
        Nav.SelectedIndex = 0;
        PreviewKeyDown += OnCapture;
        Deactivated += (_, _) => StopCapture();
        Closing += (_, _) =>
        {
            StopCapture();
            SaveLists();
        };
        Refresh();
        _ = LoadStartupAsync();
    }

    internal void ShowPage(int index) => Nav.SelectedIndex = index;

    private async Task LoadStartupAsync() => StartupSwitch.IsChecked = await AppEnvironment.StartsWithWindowsAsync();

    /// <summary>Copies the current settings into the controls.</summary>
    internal void Refresh()
    {
        _refreshing = true;
        var settings = Settings;
        var pro = _app?.IsPro ?? false;
        FlowDirection = Loc.Instance.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        EnabledSwitch.IsChecked = settings.Enabled;
        SwitchOnlySwitch.IsChecked = settings.SwitchOnly;
        TerminalSwitch.IsChecked = settings.SkipTerminals;
        // The closed ComboBox keeps a copy of the old text unless it is reselected.
        ThemeBox.SelectedIndex = -1;
        ThemeBox.SelectedIndex = (int)settings.Theme;
        RevertButton.Content = Describe(settings.RevertKey);
        ConvertButton.Content = Describe(settings.ConvertKey);
        ToggleButton.Content = Describe(settings.ToggleKey);
        Upsell.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        ProOptions.IsEnabled = pro;
        // The lock glyph shown before each Pro feature title.
        ProOptions.Tag = pro ? "" : "\uE72E  ";
        LockOverlay.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        NavLock.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        ProButtonText.Text = Loc.Instance[pro ? "pro_active" : "pro_buy"];
        UpsellButton.Content = ProWindow.BuyLabel(_app);
        BackToFreeButton.Visibility = AppEnvironment.IsTestBuild && pro ? Visibility.Visible : Visibility.Collapsed;
        ExcludedBox.Text = string.Join(Environment.NewLine, settings.ExcludedApps);
        NeverBox.Text = string.Join(Environment.NewLine, settings.NeverWords);
        AlwaysBox.Text = string.Join(Environment.NewLine, settings.AlwaysWords);

        var installed = Layouts.Installed().Select(l => l.Map.Language).Order().ToList();
        LanguageList.Children.Clear();
        foreach (var language in installed) LanguageList.Children.Add(LanguageRow(language));
        LayoutWarning.Visibility = installed.Count(l => !settings.DisabledLanguages.Contains(l)) < 2
            ? Visibility.Visible : Visibility.Collapsed;
        RefreshStatistics();
        RefreshUsage();
        _refreshing = false;
    }

    private DockPanel LanguageRow(Language language)
    {
        var name = Loc.Instance["lang_" + language];
        var toggle = new CheckBox
        {
            Style = (Style)FindResource("Switch"),
            IsChecked = !Settings.DisabledLanguages.Contains(language),
        };
        System.Windows.Automation.AutomationProperties.SetName(toggle, name);
        toggle.Click += (_, _) => _app?.Change(s =>
        {
            s.DisabledLanguages.Remove(language);
            if (toggle.IsChecked != true) s.DisabledLanguages.Add(language);
        });
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
        DockPanel.SetDock(toggle, Dock.Right);
        row.Children.Add(toggle);
        row.Children.Add(new TextBlock { Style = (Style)FindResource("Label"), Text = name });
        return row;
    }

    internal void RefreshUsage()
    {
        var usage = (_app?.Quota ?? new DailyQuota()).Snapshot();
        UsageCard.Visibility = _app?.IsPro == true ? Visibility.Collapsed : Visibility.Visible;
        UsageText.Text = string.Format(Loc.Instance["today_usage"],
            $"\u200E{Math.Min(usage.Corrections, DailyQuota.Limit)}/{DailyQuota.Limit}",
            $"\u200E{Math.Min(usage.Switches, DailyQuota.Limit)}/{DailyQuota.Limit}");
        RefreshStatistics();
    }

    internal void RefreshStatistics() => StatisticsText.Text = string.Join("  •  ",
        Enum.GetValues<Language>().Where(l => Settings.Statistics.ContainsKey(l.ToString()))
            .Select(l => $"{Loc.Instance["lang_" + l]}: {Settings.Statistics[l.ToString()]}"));

    private void OnNavigate(object sender, SelectionChangedEventArgs e)
    {
        StackPanel[] pages = [PageGeneral, PageCorrection, PagePro, PageAbout];
        for (var i = 0; i < pages.Length; i++)
            pages[i].Visibility = i == Nav.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
        Scroller.ScrollToTop();
    }

    private void OnGlobe(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = Globe, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var (code, name) in Loc.Languages)
        {
            var item = new MenuItem { Header = name, IsChecked = code == Loc.Instance.Code };
            item.Click += (_, _) => _app?.ChangeLanguage(code);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    private void OnOption(object sender, RoutedEventArgs e) => _app?.Change(s =>
    {
        s.Enabled = EnabledSwitch.IsChecked == true;
        s.SwitchOnly = SwitchOnlySwitch.IsChecked == true;
        s.SkipTerminals = TerminalSwitch.IsChecked == true;
    });

    private async void OnStartupClick(object sender, RoutedEventArgs e)
    {
        await AppEnvironment.SetStartsWithWindowsAsync(StartupSwitch.IsChecked == true);
        // Windows may refuse (the user can disable it in Task Manager), so show the real state.
        await LoadStartupAsync();
    }

    private void OnTheme(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing || ThemeBox.SelectedIndex < 0 || _app == null) return;
        _app.Change(s => s.Theme = (ThemeChoice)ThemeBox.SelectedIndex);
        _app.ApplyTheme();
    }

    private void OnShowPro(object sender, RoutedEventArgs e) => new ProWindow(_app) { Owner = this }.ShowDialog();

    private void OnBackToFree(object sender, RoutedEventArgs e) => _app?.BackToFree();

    private static List<string> Lines(TextBox box) =>
        box.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();

    private void SaveLists()
    {
        List<string> excluded = Lines(ExcludedBox), never = Lines(NeverBox), always = Lines(AlwaysBox);
        if (excluded.SequenceEqual(Settings.ExcludedApps) && never.SequenceEqual(Settings.NeverWords) &&
            always.SequenceEqual(Settings.AlwaysWords)) return;
        _app?.Change(s =>
        {
            s.ExcludedApps = excluded;
            s.NeverWords = never;
            s.AlwaysWords = always;
        });
    }

    private void OnLists(object sender, RoutedEventArgs e)
    {
        if (!_refreshing) SaveLists();
    }

    private void OnResetStatistics(object sender, RoutedEventArgs e) => _app?.Change(s => s.Statistics.Clear());

    private void OnHotkey(object sender, RoutedEventArgs e)
    {
        StopCapture();
        _capturing = (Button)sender;
        _capturing.Content = Loc.Instance["press_key"];
        _app?.Engine?.Suspend(true);
    }

    private void OnCapture(object sender, KeyEventArgs e)
    {
        if (_capturing == null) return;
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LWin or Key.RWin) return;

        var button = _capturing;
        if (key != Key.Escape)
        {
            var modifiers = (int)Keyboard.Modifiers;
            Hotkey? chosen = key == Key.Delete && modifiers == 0 ? Hotkey.None
                // A letter or digit alone would swallow normal typing.
                : modifiers is 0 or 4 && !(key is >= Key.F1 and <= Key.F24 or Key.Pause or Key.Scroll or Key.Insert) ? null
                : new Hotkey(KeyInterop.VirtualKeyFromKey(key), modifiers);
            if (chosen == null) return;
            _app?.Change(s =>
            {
                if (button == RevertButton) s.RevertKey = chosen;
                else if (button == ConvertButton) s.ConvertKey = chosen;
                else s.ToggleKey = chosen;
            });
        }
        StopCapture();
    }

    private void StopCapture()
    {
        if (_capturing == null) return;
        _capturing = null;
        _app?.Engine?.Suspend(false);
        Refresh();
    }

    private static string Describe(Hotkey hotkey)
    {
        if (hotkey.Key == 0) return Loc.Instance["none"];
        var parts = new List<string>();
        if ((hotkey.Modifiers & 2) != 0) parts.Add("Ctrl");
        if ((hotkey.Modifiers & 8) != 0) parts.Add("Win");
        if ((hotkey.Modifiers & 1) != 0) parts.Add("Alt");
        if ((hotkey.Modifiers & 4) != 0) parts.Add("Shift");
        parts.Add(KeyInterop.KeyFromVirtualKey(hotkey.Key).ToString());
        // Keep the combination readable inside a right-to-left window.
        return "\u200E" + string.Join("+", parts);
    }
}
