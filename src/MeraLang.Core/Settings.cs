using System.Text.Json;
using System.Text.Json.Serialization;

namespace MeraLang.Core;

public enum ThemeChoice { System, Light, Dark }

/// <summary>A key combination: virtual key plus MOD_ALT=1, MOD_CONTROL=2, MOD_SHIFT=4, MOD_WIN=8.</summary>
public sealed record Hotkey(int Key, int Modifiers = 0)
{
    public static Hotkey None { get; } = new(0);
}

public sealed class Settings
{
    public bool Enabled { get; set; } = true;
    public bool SwitchOnly { get; set; }
    /// <summary>Installed languages the user has switched off; their dictionaries are not loaded.</summary>
    public List<Language> DisabledLanguages { get; set; } = [];
    public bool SkipTerminals { get; set; } = true;
    public string UiLanguage { get; set; } = "";
    public ThemeChoice Theme { get; set; }
    public Hotkey RevertKey { get; set; } = new(0x13); // Pause

    public Hotkey ToggleKey { get; set; } = Hotkey.None;
    public Dictionary<string, int> Statistics { get; set; } = [];

    /// <summary>Start with Windows is switched on once; afterwards the user's choice stands.</summary>
    public bool StartupApplied { get; set; }
    /// <summary>Test build only: the simulated Pro purchase.</summary>
    public bool TestPro { get; set; }

    /// <summary>Free edition: today's use, and the day the limit window was last shown.</summary>
    public DailyUsage Usage { get; set; } = new();
    public string LimitNoticeDay { get; set; } = "";

    // Pro
    public List<string> ExcludedApps { get; set; } = [];
    public List<string> NeverWords { get; set; } = [];
    public List<string> AlwaysWords { get; set; } = [];
    public Hotkey ConvertKey { get; set; } = new(0x78, 2 | 4); // Ctrl+Shift+F9

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static Settings Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new Settings();
            var loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options) ?? new Settings();
            loaded.RevertKey ??= new Hotkey(0x13);
            loaded.ConvertKey ??= Hotkey.None;
            loaded.ToggleKey ??= Hotkey.None;
            loaded.Usage ??= new DailyUsage();
            loaded.LimitNoticeDay ??= "";
            loaded.DisabledLanguages ??= [];
            loaded.ExcludedApps ??= [];
            loaded.NeverWords ??= [];
            loaded.AlwaysWords ??= [];
            loaded.Statistics ??= [];
            loaded.UiLanguage ??= "";
            return loaded;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new Settings();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, Options));
        File.Move(temporary, path, overwrite: true);
    }

    public Settings Clone() => JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(this, Options), Options)!;
}
