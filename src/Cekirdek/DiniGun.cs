using System.Globalization;
using System.Text.RegularExpressions;

namespace IslamiBilgiler.Cekirdek;

/// <param name="Tarih">Gün; iki günü bağlayan gecede ilk gün.</param>
/// <param name="Gece">Sitede iki günle yazılan, birinci günü ikinciye bağlayan gece.</param>
/// <param name="Yazi">O günü anlatan yazının numarası; bulunamazsa takvimin kendisi.</param>
public sealed partial record DiniGun(string Ad, DateOnly Tarih, bool Gece, string Hicri, int Yazi)
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public string Aciklama(DateOnly bugun) =>
        $"{Tarih.ToString("d MMMM yyyy dddd", Tr)}{(Gece ? " gününü ertesi güne bağlayan gece" : "")}, {Kalan(bugun)}, {Hicri}";

    public string Kalan(DateOnly bugun) => (Tarih.DayNumber - bugun.DayNumber) switch
    {
        < 0 => "geride kaldı",
        0 => "bugün",
        1 => "yarın",
        var n => $"{n} gün kaldı"
    };

    /// <summary>Sitede o yılın takvimini gösteren yazı.</summary>
    public static int? Takvim(Dizin dizin, int yil) => dizin.Konular.Values.SelectMany(k => k.Ogeler)
        .FirstOrDefault(o => o.Tur == OgeTuru.Yazi && o.Baslik.StartsWith($"{yil} yılı dini gün", StringComparison.OrdinalIgnoreCase))?.Id;

    /// <summary>Takvim yazısındaki günler: her biri ad, miladi tarih ve hicri tarih olmak üzere üç satırdır.</summary>
    public static List<DiniGun> Coz(Yazi y)
    {
        var (sonuc, s) = (new List<DiniGun>(), y.Metin.Split('\n'));
        for (int i = 1; i < s.Length - 1; i++)
        {
            if (Miladi().Match(s[i]) is not { Success: true } m || !HicriTarih().IsMatch(s[i + 1])) continue;
            var (ay, yil) = (m.Groups["ay1"].Success ? m.Groups["ay1"].Value : m.Groups["ay"].Value, m.Groups["yil1"].Success ? m.Groups["yil1"].Value : m.Groups["yil"].Value);
            if (!DateOnly.TryParseExact($"{m.Groups["gun"].Value} {ay} {yil}", "d MMMM yyyy", Tr, DateTimeStyles.None, out var t)) continue;
            sonuc.Add(new(s[i - 1], t, m.Groups["gun2"].Success, s[i + 1].Replace(" / ", " - "), YaziNo(y, s[i - 1])));
        }
        if (sonuc.Count == 0) throw new YapiDegismisException(y.Baslik);
        return sonuc;
    }

    /// <summary>Site aynı yazıya giden satırların yalnız ilkine kendi adını verir; ötekiler adın başından eşlenir.</summary>
    private static int YaziNo(Yazi y, string ad)
    {
        if (ad.StartsWith("Arefe", StringComparison.Ordinal)) ad = "Terviye Günü"; // İkisi tek yazıda anlatılır.
        static int Ortak(string a, string b) => a.Split(' ').Zip(b.Split(' ')).TakeWhile(c => c.First == c.Second).Count();
        return y.Baglantilar.Where(b => b.Tur == BaglantiTuru.Yazi && Ortak(b.Metin, ad) > 0).MaxBy(b => Ortak(b.Metin, ad))?.Id ?? y.Id;
    }

    [GeneratedRegex(@"^(?<gun>\d{1,2})(\s+(?<ay1>\p{L}+))?(\s+(?<yil1>20\d\d))?(\s*/\s*(?<gun2>\d{1,2}))?\s+(?<ay>\p{L}+)\s+(?<yil>20\d\d)\b", RegexOptions.ExplicitCapture)]
    private static partial Regex Miladi();

    [GeneratedRegex(@"^\d{1,2}\s.*\b14\d\d$")]
    private static partial Regex HicriTarih();
}
