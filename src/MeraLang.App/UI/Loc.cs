using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Windows.Data;
using System.Windows.Markup;

namespace MeraLang.App.UI;

/// <summary>Interface strings in ten languages; changing the language updates open windows.</summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static readonly (string Code, string Name)[] Languages =
    [
        ("ar", "العربية"), ("en", "English"), ("fr", "Français"), ("es", "Español"), ("pt", "Português"),
        ("de", "Deutsch"), ("zh", "简体中文"), ("ru", "Русский"), ("tr", "Türkçe"), ("ja", "日本語"),
    ];

    public static Loc Instance { get; } = new();

    private Dictionary<string, string> _strings = Load("en");

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Code { get; private set; } = "en";

    public bool RightToLeft => Code == "ar";

    public string this[string key] => _strings.GetValueOrDefault(key, key);

    /// <summary>Selects a language; an empty code follows Windows.</summary>
    public void Use(string code)
    {
        if (code.Length == 0) code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (Languages.All(l => l.Code != code)) code = "en";
        Code = code;
        _strings = Load(code);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Code)));
    }

    internal static Dictionary<string, string> Load(string code)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"strings.{code}.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}

/// <summary>XAML: {ui:T key}.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
