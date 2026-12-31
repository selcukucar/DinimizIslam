using System.Text.RegularExpressions;

namespace IslamiBilgiler.Cekirdek;

/// <summary>"Sual:" ile başlayan satırlar; sitedeki yazıların çoğu böyle bölünür.</summary>
public static partial class Sualler
{
    public static List<int> Yerler(string metin) => Desen().Matches(metin).Select(m => m.Groups[1].Index).ToList();

    [GeneratedRegex(@"^[ \t]*((?:\d{1,3}[ \t]*[-.)][ \t]*)?(?:S[uU][aA][lL]|S[oO][rR][uU])[ \t]*\d{0,3}[ \t]*[:;])", RegexOptions.Multiline)]
    private static partial Regex Desen();
}
