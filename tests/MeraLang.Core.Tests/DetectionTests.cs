using MeraLang.Core;
using Xunit;

namespace MeraLang.Core.Tests;

public sealed class Models
{
    public Dictionary<Language, LanguageModel> All { get; } =
        Enum.GetValues<Language>().ToDictionary(l => l, LanguageModel.LoadEmbedded);

    public static IReadOnlyList<LayoutMap> Installed { get; } =
        [BuiltInLayouts.Arabic, BuiltInLayouts.French, BuiltInLayouts.English];
}

public sealed class DetectionTests(Models models) : IClassFixture<Models>
{
    /// <summary>Types text on the given layout and returns what would be on screen.</summary>
    private (string Screen, Language Layout) Type(string keys, Language start, TypingSession? session = null,
        params Language[] installed)
    {
        session ??= new TypingSession(new Detector(models.All));
        var layouts = installed.Length == 0 ? Models.Installed : installed.Select(BuiltInLayouts.For).ToList();
        var layout = BuiltInLayouts.For(start);
        var screen = "";
        var english = BuiltInLayouts.English;
        foreach (var c in keys)
        {
            if (c == ' ')
            {
                var fix = session.End(Boundary.Space, layout, layouts);
                if (fix != null)
                {
                    screen = screen[..^fix.Backspaces] + fix.Text;
                    layout = BuiltInLayouts.For(fix.To);
                }
                screen += " ";
                continue;
            }
            // "keys" names physical keys by what they type on US QWERTY.
            Assert.True(english.TryGetStroke(c.ToString(), out var stroke), $"no key for {c}");
            session.Type(stroke, layout.Language);
            Assert.True(layout.TryGet(stroke, out var output));
            screen += output.Text;
        }
        return (screen, layout.Language);
    }

    [Theory]
    [InlineData("hgsghl ugd;l ", "السلام عليكم ")]
    [InlineData("lvpfh ", "مرحبا ")]
    [InlineData("hgsghl ", "السلام ")]
    public void Arabic_typed_on_QWERTY_is_corrected(string keys, string expected)
    {
        var (screen, layout) = Type(keys, Language.English);
        Assert.Equal(expected, screen);
        Assert.Equal(Language.Arabic, layout);
    }

    [Theory]
    // بسم الله الرحمن الرحيم
    [InlineData("fsl hggi hgvplk hgvpdl ", "بسم الله الرحمن الرحيم ")]
    // السلام عليكم ورحمة الله وبركاته
    [InlineData("hgsghl ugd;l ,vplm hggi ,fv;hji ", "السلام عليكم ورحمة الله وبركاته ")]
    // في المصنع اليوم
    [InlineData("td hglwku hgd,l ", "في المصنع اليوم ")]
    public void The_whole_sentence_is_fixed_from_its_first_word(string keys, string expected)
    {
        var (screen, layout) = Type(keys, Language.English);
        Assert.Equal(expected, screen);
        Assert.Equal(Language.Arabic, layout);
    }

    [Theory]
    [InlineData("hello fsl hggi hgvplk ", "hello بسم الله الرحمن ")]
    [InlineData("please check. hgsghl ugd;l ", "please check. السلام عليكم ")]
    public void Words_meant_as_typed_stay(string keys, string expected) =>
        Assert.Equal(expected, Type(keys, Language.English).Screen);

    [Theory]
    [InlineData(Language.Russian, "ghbdtn vbh ", "привет мир ")]
    [InlineData(Language.Persian, "sghl ", "سلام ")]
    public void Other_scripts_typed_on_QWERTY(Language language, string keys, string expected)
    {
        var (screen, layout) = Type(keys, Language.English, null, Language.English, language);
        Assert.Equal(expected, screen);
        Assert.Equal(language, layout);
    }

    [Fact]
    public void Arabic_wins_over_Persian_for_an_Arabic_sentence()
    {
        var (screen, layout) = Type("fsl hggi hgvplk hgvpdl ", Language.English, null, Enum.GetValues<Language>());
        Assert.Equal("بسم الله الرحمن الرحيم ", screen);
        Assert.Equal(Language.Arabic, layout);
    }

    [Theory]
    [InlineData("Merabti hgsghl ugd;l ", "Merabti السلام عليكم ")]
    [InlineData("check the PLC hgsghl ugd;l ", "check the PLC السلام عليكم ")]
    [InlineData("we are on the site hgsghl ugd;l ", "we are on the site السلام عليكم ")]
    public void Names_and_acronyms_before_a_switch_stay(string keys, string expected) =>
        Assert.Equal(expected, Type(keys, Language.English).Screen);

    [Fact]
    public void Ordinary_sentences_survive_with_every_layout_installed()
    {
        foreach (var sentence in new[]
        {
            "please check the pump and the kiln before the next shift ",
            "we have a meeting at the plant tomorrow morning ",
            "the motor is hot and the fan was stopped by the operator ",
        })
            Assert.Equal(sentence, Type(sentence, Language.English, null, Enum.GetValues<Language>()).Screen);
    }

    [Fact]
    public void Backspacing_over_a_space_keeps_the_sentence()
    {
        var session = new TypingSession(new Detector(models.All));
        var english = BuiltInLayouts.English;
        void Keys(string keys)
        {
            foreach (var c in keys)
            {
                if (c == ' ') Assert.Null(session.End(Boundary.Space, english, Models.Installed));
                else if (c == '<') session.Backspace();
                else
                {
                    Assert.True(english.TryGetStroke(c.ToString(), out var stroke));
                    session.Type(stroke, Language.English);
                }
            }
        }

        // بسم, a space, then erase the space and type it again.
        Keys("fsl <");
        Keys(" hggi");
        var fix = session.End(Boundary.Space, english, Models.Installed);
        Assert.NotNull(fix);
        Assert.Equal("بسم الله", fix.Text);
        Assert.Equal("fsl hggi".Length, fix.Backspaces);
    }

    [Fact]
    public void English_typed_on_Arabic_is_corrected()
    {
        var (screen, layout) = Type("hello everyone ", Language.Arabic);
        Assert.Equal("hello everyone ", screen);
        Assert.Equal(Language.English, layout);
    }

    [Fact]
    public void French_AZERTY_typed_on_QWERTY_is_corrected()
    {
        // The keys that type "maintenant mais" on AZERTY.
        var (screen, layout) = Type(";qintenqnt ;qis ", Language.English);
        Assert.Equal("maintenant mais ", screen);
        Assert.Equal(Language.French, layout);
    }

    [Theory]
    [InlineData("the quick brown fox jumps over the lazy dog ", Language.English)]
    [InlineData("please check the pump and the kiln before the next shift ", Language.English)]
    [InlineData("hello, world. thanks! ", Language.English)]
    [InlineData("send it to john@example.com today 2026 ", Language.English)]
    public void Correct_typing_is_left_alone(string keys, Language language)
    {
        var (screen, layout) = Type(keys, language);
        Assert.Equal(keys, screen);
        Assert.Equal(language, layout);
    }

    [Fact]
    public void A_short_word_waits_for_a_second_one()
    {
        // lk = من, td = في
        var (one, layout) = Type("lk ", Language.English);
        Assert.Equal("lk ", one);
        Assert.Equal(Language.English, layout);
        var (two, after) = Type("lk td ", Language.English);
        Assert.Equal("من في ", two);
        Assert.Equal(Language.Arabic, after);
    }

    [Theory]
    [InlineData("Merabti works at the Saoura cement plant in Bechar ", Language.English)]
    [InlineData("the VFD on the ID fan tripped, check PLC and SCADA logs ", Language.English)]
    [InlineData("git commit -m fix && npm run build ", Language.English)]
    [InlineData("kVA kWh cos phi IEC 60034 ", Language.English)]
    public void Names_and_technical_words_are_left_alone(string keys, Language language)
    {
        var (screen, layout) = Type(keys, language);
        Assert.Equal(keys, screen);
        Assert.Equal(language, layout);
    }

    [Fact]
    public void Revert_restores_the_text_and_is_not_corrected_again()
    {
        var session = new TypingSession(new Detector(models.All));
        Type("hgsghl ", Language.English, session);
        var undo = session.Revert();
        Assert.NotNull(undo);
        Assert.Equal("hgsghl ", undo.Text);
        Assert.Equal("السلام ".Length, undo.Backspaces);
        Assert.Equal(Language.English, undo.To);
        Assert.Null(session.Revert());
        Assert.Equal("hgsghl ", Type("hgsghl ", Language.English, session).Screen);
    }

    [Fact]
    public void Never_words_are_left_alone()
    {
        var session = new TypingSession(new Detector(models.All));
        session.Words.Never("hgsghl");
        Assert.Equal("hgsghl ", Type("hgsghl ", Language.English, session).Screen);
    }

    [Fact]
    public void Only_installed_layouts_are_targets()
    {
        var (screen, _) = Type("hgsghl ", Language.English, null, Language.English, Language.French);
        Assert.Equal("hgsghl ", screen);
    }

    [Fact]
    public void Dead_keys_compose()
    {
        var french = BuiltInLayouts.French;
        Assert.Equal("ê", french.Render([new KeyStroke(0x1A), new KeyStroke(0x12)]));
    }

    [Fact]
    public void Selection_converts_both_ways()
    {
        var installed = Models.Installed.Where(l => l.Language != Language.French).ToList();
        Assert.Equal(("السلام عليكم", Language.Arabic), SelectionConverter.Convert("hgsghl ugd;l", installed));
        Assert.Equal(("hello", Language.English), SelectionConverter.Convert("اثممخ", installed));
        Assert.Equal(("bj", Language.English), SelectionConverter.Convert("لات", installed));
    }

    [Fact]
    public void Settings_round_trip_and_survive_a_broken_file()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "settings.json");
        var settings = new Settings { SwitchOnly = true, UiLanguage = "ar" };
        settings.Save(path);
        Assert.True(Settings.Load(path).SwitchOnly);
        File.WriteAllText(path, "{ broken");
        Assert.False(Settings.Load(path).SwitchOnly);
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }
}
