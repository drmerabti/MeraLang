namespace MeraLang.Core;

/// <summary>
/// Standard US QWERTY, French AZERTY and Arabic (101) tables. The app reads the real layouts
/// from Windows; these are used by the tests and as a cross-check.
/// </summary>
public static class BuiltInLayouts
{
    // Scan codes of the four character rows, left to right.
    private static readonly ushort[][] Rows =
    [
        [0x29, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D],
        [0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B, 0x2B],
        [0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28],
        [0x56, 0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35],
    ];

    public static LayoutMap English { get; } = Build(Language.English,
        ["`1234567890-=", "qwertyuiop[]\\", "asdfghjkl;'", "\0zxcvbnm,./"],
        ["~!@#$%^&*()_+", "QWERTYUIOP{}|", "ASDFGHJKL:\"", "\0ZXCVBNM<>?"]);

    public static LayoutMap French { get; } = Build(Language.French,
        ["²&é\"'(-è_çà)=", "azertyuiop^$*", "qsdfghjklmù", "<wxcvbn,;:!"],
        ["\01234567890°+", "AZERTYUIOP¨£µ", "QSDFGHJKLM%", ">WXCVBN?./§"],
        deadPlain: "^", deadShift: "¨");

    // Keys that type the two letters lam + alef are written as the ligature placeholders below.
    public static LayoutMap Arabic { get; } = Build(Language.Arabic,
        ["ذ1234567890-=", "ضصثقفغعهخحجد\\", "شسيبلاتنمكط", "\0ئءؤر\uFEFBىةوزظ"],
        ["\u0651!@#$%^&*)(_+", "\u064E\u064B\u064F\u064C\uFEF9إ‘÷×؛<>|", "\u0650\u064D][\uFEF7أـ،/:\"", "\0~\u0652}{\uFEF5آ’,.؟"]);

    public static LayoutMap Spanish { get; } = Build(Language.Spanish,
        ["º1234567890'¡", "qwertyuiop`+ç", "asdfghjklñ´", "<zxcvbnm,.-"],
        ["ª!\"·$%&/()=?¿", "QWERTYUIOP^*Ç", "ASDFGHJKLÑ¨", ">ZXCVBNM;:_"],
        deadPlain: "`´", deadShift: "^¨");

    public static LayoutMap German { get; } = Build(Language.German,
        ["^1234567890ß´", "qwertzuiopü+#", "asdfghjklöä", "<yxcvbnm,.-"],
        ["°!\"§$%&/()=?`", "QWERTZUIOPÜ*'", "ASDFGHJKLÖÄ", ">YXCVBNM;:_"],
        deadPlain: "^´", deadShift: "`");

    public static LayoutMap Turkish { get; } = Build(Language.Turkish,
        ["\"1234567890*-", "qwertyuıopğü,", "asdfghjklşi", "<zxcvbnmöç."],
        ["é!'^+%&/()=?_", "QWERTYUIOPĞÜ;", "ASDFGHJKLŞİ", ">ZXCVBNMÖÇ:"]);

    public static LayoutMap Russian { get; } = Build(Language.Russian,
        ["ё1234567890-=", "йцукенгшщзхъ\\", "фывапролджэ", "\\ячсмитьбю."],
        ["Ё!\"№;%:?*()_+", "ЙЦУКЕНГШЩЗХЪ/", "ФЫВАПРОЛДЖЭ", "/ЯЧСМИТЬБЮ,"]);

    public static LayoutMap Persian { get; } = Build(Language.Persian,
        ["÷1234567890-=", "ضصثقفغعهخحجچپ", "شسیبلاتنمکگ", "\0ظطزرذدئو./"],
        ["×!@#$%^&*)(_+", "\u064B\u064C\u064D\uFEFB،؛,][\\}{|", "\u064E\u064F\u0650\u0651ۀآـ«»:\"", "\0ةيژؤإأء<>؟"]);

    public static LayoutMap For(Language language) => language switch
    {
        Language.Arabic => Arabic,
        Language.French => French,
        Language.Spanish => Spanish,
        Language.German => German,
        Language.Turkish => Turkish,
        Language.Russian => Russian,
        Language.Persian => Persian,
        _ => English,
    };

    private static LayoutMap Build(Language language, string[] plain, string[] shifted, string deadPlain = "", string deadShift = "")
    {
        var keys = new Dictionary<KeyStroke, KeyOutput>();
        for (var row = 0; row < Rows.Length; row++)
        {
            for (var i = 0; i < Rows[row].Length; i++)
            {
                Add(Rows[row][i], false, i < plain[row].Length ? plain[row][i] : '\0', deadPlain);
                Add(Rows[row][i], true, i < shifted[row].Length ? shifted[row][i] : '\0', deadShift);
            }
        }
        return new LayoutMap(language, keys);

        void Add(ushort scan, bool shift, char c, string dead)
        {
            if (c == '\0') return;
            var text = c switch
            {
                '\uFEFB' => "لا",
                '\uFEF9' => "لإ",
                '\uFEF7' => "لأ",
                '\uFEF5' => "لآ",
                _ => c.ToString(),
            };
            var output = new KeyOutput(text, dead.Contains(c));
            keys[new KeyStroke(scan, shift)] = output;
            // Caps Lock affects letters only in these tables.
            var upper = char.IsLetter(c) && char.ToUpperInvariant(c) != char.ToLowerInvariant(c);
            var capsShift = upper ? !shift : shift;
            keys[new KeyStroke(scan, capsShift, Caps: true)] = output;
        }
    }
}
