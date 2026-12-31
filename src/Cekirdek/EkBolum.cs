using System.Globalization;
using AngleSharp.Html.Parser;

namespace IslamiBilgiler.Cekirdek;

/// <summary>
/// Sitede olup konu menüsünden ulaşılamayan sayfalar: günün sohbeti, kaynak eserler, sitenin tanıtımı. Diske kaydedilen
/// dizine girmez. Adresi "detay.asp?Aid=" ile başlamayan yazıların numarası eksidir.
/// </summary>
public static class EkBolum
{
    public const int Kok = -40, Kaynaklar = -41, Tarayicida = -42;
    private const string KokAdi = "Günün Sohbeti ve site hakkında", SohbetAdresi = "https://m.dinimizislam.com/gununsohbeti.asp";
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Harfin sitedeki numarası; bazı harflerde eser yoktur.</summary>
    private static readonly (int No, string Harf)[] Harfler =
    [
        (1, "A"), (2, "B"), (3, "C"), (5, "D"), (6, "E"), (7, "F"), (8, "G"), (10, "H"), (12, "İ"), (14, "K"), (15, "L"), (16, "M"),
        (17, "N"), (19, "Ö"), (21, "R"), (22, "S"), (23, "Ş"), (24, "T"), (25, "U"), (26, "Ü"), (27, "V"), (28, "Y"), (29, "Z")
    ];

    private static readonly (string Ad, string Adres)[] Sayfalar =
    [
        ("Hesaplamalar: zekât, iskat ve devir, feraiz, hayz, sene dönüşümleri", "https://hesap.dinimizislam.com/?lang=tr"),
        ("Dünya şehirleri için namaz vakitleri", "https://www.namazvakti.com/"),
        ("Dinimiz İslam Radyo, TGRT FM canlı yayını", "https://tgrtfm.com.tr/"),
        ("Osman Ünlü'nün Türkiye Gazetesi'ndeki yazıları", "https://www.turkiyegazetesi.com.tr/yazarlar/osman-unlu"),
        ("Dini Terimler Sözlüğü, PDF", "https://dinimizislam.com/Download/Pdf/Dini_Sozluk.pdf"),
        ("Evliyalar Ansiklopedisi, PDF", "https://dinimizislam.com/Download/Pdf/Evliyalar_Ansiklopedisi.pdf"),
        ("Yeni Rehber Ansiklopedisi, PDF", "https://dinimizislam.com/Download/Pdf/Yeni_Rehber_Ansiklopedisi.pdf"),
        ("Dini e-kartlar", "https://dinimizislam.com/dini-ekart/"),
        ("Sitenin önerdiği bağlantılar", "https://dinimizislam.com/linkler.asp")
    ];

    public static void Ekle(Dizin dizin, DateOnly bugun)
    {
        // Sitede bir konunun değil, "Sünnet nedir?" yazısının altında durduğu için konu listesinde görünmez.
        if (dizin.Konular.TryGetValue(6, out var sunnet) && sunnet.Ogeler.All(o => o.Id != 2731))
            sunnet.Ogeler.Insert(sunnet.Ogeler.FindIndex(o => o is { Tur: OgeTuru.Yazi, Id: 2723 }) + 1, new(OgeTuru.Yazi, 2731, "Bid’at ehlinin ibadeti"));

        dizin.Konular[Kaynaklar] = new(Kaynaklar, "Kaynak eserler ve yazarları",
            Harfler.Select(h => new Oge(OgeTuru.Yazi, KaynakNo(h.No), $"Kaynak eserler, {h.Harf} harfi")).ToList());
        dizin.Konular[Tarayicida] = new(Tarayicida, "Tarayıcıda açılan bölümler",
            Sayfalar.Select(s => new Oge(OgeTuru.Dis, 0, s.Ad, s.Adres)).ToList());
        dizin.Konular[Kok] = new(Kok, KokAdi,
        [
            new(OgeTuru.Yazi, SohbetNo(bugun), "Günün Sohbeti"), new(OgeTuru.Yazi, 13794, "Site hakkında açıklama"),
            new(OgeTuru.Konu, Kaynaklar, dizin.Konular[Kaynaklar].Baslik), new(OgeTuru.Yazi, 13799, "Soru ve İrtibat"),
            new(OgeTuru.Yazi, 13764, "Dinimiz İslam Tanıtım Videosu"), new(OgeTuru.Yazi, 4819, "Kıble tayini"),
            new(OgeTuru.Konu, Tarayicida, dizin.Konular[Tarayicida].Baslik)
        ]);
        dizin.Kokler.Remove(Kok);
        dizin.Kokler.Add(Kok);
    }

    private static int KaynakNo(int harf) => -500 - harf;

    /// <summary>Sohbet her gün değiştiğinden numarası da gündür: -20261230.</summary>
    public static int SohbetNo(DateOnly gun) => -(gun.Year * 10000 + gun.Month * 100 + gun.Day);

    public static DateOnly? SohbetGunu(int yazi) =>
        DateOnly.TryParseExact((-(long)yazi).ToString(CultureInfo.InvariantCulture), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var g) ? g : null;

    /// <summary>Yazının sitedeki tam adresi.</summary>
    public static string Adres(int yazi) => yazi >= 0 ? $"{Ayristirici.Kok}detay.asp?Aid={yazi}"
        : SohbetGunu(yazi) is not null ? SohbetAdresi : $"{Ayristirici.Kok}kaynakeserler.asp?id={-500 - yazi}";

    public static Yazi Coz(string html, int yazi)
    {
        if (yazi >= 0) return Ayristirici.Yazi(html, yazi, Adres(yazi));
        var belge = new HtmlParser().ParseDocument(html);
        var icerik = belge.QuerySelector(SohbetGunu(yazi) is null ? "td.metin-justify" : "#konular");
        var metin = icerik is null ? "" : Ayristirici.Metin(icerik);
        if (metin.Length == 0) throw new YapiDegismisException(Adres(yazi));
        var baglantilar = Ayristirici.Baglantilar(icerik!);
        if (SohbetGunu(yazi) is { } gun)
            return new(yazi, $"Günün Sohbeti, {gun.ToString("d MMMM yyyy", Tr)}", KokAdi, metin, baglantilar);
        var harf = Harfler.FirstOrDefault(h => KaynakNo(h.No) == yazi).Harf ?? throw new SayfaYokException(Adres(yazi));
        return new(yazi, $"Kaynak eserler, {harf} harfi", $"{KokAdi} > Kaynak eserler ve yazarları", metin, baglantilar);
    }
}
