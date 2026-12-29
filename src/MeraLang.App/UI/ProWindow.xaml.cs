using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MeraLang.App.Platform;
using MeraLang.Core;

namespace MeraLang.App.UI;

/// <summary>What Free and Pro include, and the purchase button.</summary>
public partial class ProWindow : Window
{
    // Limited: counted per day in Free, unlimited in Pro.
    private enum Free { Yes, No, Limited }

    private static readonly (string Key, Free Free)[] Features =
    [
        ("f_correction", Free.Limited), ("f_autoswitch", Free.Limited),
        ("revert_key", Free.Yes), ("switch_only", Free.Yes), ("f_languages", Free.Yes),
        ("toggle_key", Free.Yes), ("statistics", Free.Yes), ("f_interface", Free.Yes),
        ("excluded_apps", Free.No), ("f_dictionary", Free.No), ("convert_key", Free.No),
    ];

    private readonly App? _app;

    public ProWindow() : this(null)
    {
    }

    internal ProWindow(App? app, bool limitReached = false)
    {
        _app = app;
        InitializeComponent();
        Title = $"{AppEnvironment.Name} Pro";
        FlowDirection = Loc.Instance.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        if (limitReached) LimitText.Visibility = Visibility.Visible;
        BuildTable();
        Refresh();
    }

    internal static string BuyLabel(App? app) =>
        // The mark keeps the price in reading order inside a right-to-left window.
        $"{Loc.Instance["pro_buy"]} - \u200E{app?.ProPrice ?? AppEnvironment.DefaultProPrice}";

    private void Refresh()
    {
        var pro = _app?.IsPro ?? false;
        BuyButton.Content = BuyLabel(_app);
        BuyButton.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        Note.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        Active.Visibility = pro ? Visibility.Visible : Visibility.Collapsed;
        if (pro) LimitText.Visibility = Visibility.Collapsed;
    }

    private void BuildTable()
    {
        AddRow(Header(""), Header(Loc.Instance["col_free"]), Header("Pro"));
        foreach (var (key, free) in Features)
        {
            var name = new TextBlock { Text = Loc.Instance[key], TextWrapping = TextWrapping.Wrap };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
            if (free == Free.Limited)
                AddRow(name, Cell(string.Format(Loc.Instance["per_day"], DailyQuota.Limit)), Cell(Loc.Instance["unlimited"]));
            else
                AddRow(name, Mark(free == Free.Yes), Mark(true));
        }
    }

    private void AddRow(params FrameworkElement[] cells)
    {
        var row = Table.RowDefinitions.Count;
        Table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var column = 0; column < cells.Length; column++)
        {
            cells[column].Margin = new Thickness(0, 5, 0, 5);
            cells[column].VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(cells[column], row);
            Grid.SetColumn(cells[column], column);
            Table.Children.Add(cells[column]);
        }
    }

    private static TextBlock Header(string text)
    {
        var block = Cell(text);
        block.FontWeight = FontWeights.SemiBold;
        return block;
    }

    private static TextBlock Cell(string text)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        return block;
    }

    private static TextBlock Mark(bool included)
    {
        var block = new TextBlock
        {
            Text = included ? "\uE73E" : "\uE711",
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            Foreground = new SolidColorBrush(included ? Color.FromRgb(0x2E, 0x9E, 0x44) : Color.FromRgb(0xD1, 0x34, 0x38)),
            HorizontalAlignment = HorizontalAlignment.Center,
            // Cross and check must not be mirrored in Arabic.
            FlowDirection = FlowDirection.LeftToRight,
        };
        System.Windows.Automation.AutomationProperties.SetName(block, Loc.Instance[included ? "yes" : "no"]);
        return block;
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private async void OnBuy(object sender, RoutedEventArgs e)
    {
        if (_app == null) return;
        BuyButton.IsEnabled = false;
        await _app.BuyProAsync(this);
        BuyButton.IsEnabled = true;
        Refresh();
    }
}
