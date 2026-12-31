using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IslamiBilgiler.Cekirdek;

/// <summary>
/// "Sesli Yayınlar" ana konusu: sesli kitaplar, sohbet ve hikâye serileri, sesli soru ve cevaplar. Listeler uygulamayla
/// gelir (Konsol aracının "sesler" komutu çıkarır); ses dosyaları çalınırken siteden alınır. Diske kaydedilen dizine girmez.
/// </summary>
public static partial class SesArsivi
{
    public const int Kok = -10, Kitaplar = -11, TamIlmihal = -12, AloBilgi = -13, SualCevap = -20;
    /// <summary>Sitede sesli yayınların listelendiği konu.</summary>
    public const int SitedekiKonu = 13608;

    /// <summary>Kitabın dinleme listesi numarasından konu numarası.</summary>
    public static int KitapNo(int liste) => -100 - liste;
    public static int SualNo(int kategori) => -20000 - kategori;

    public static void Ekle(Dizin dizin)
    {
        using var s = typeof(SesArsivi).Assembly.GetManifestResourceStream("sesler.json");
        if (s is not null && JsonSerializer.Deserialize<Dizin>(s) is { } arsiv) Ekle(dizin, arsiv);
    }

    public static void Ekle(Dizin dizin, Dizin arsiv)
    {
        foreach (var (id, k) in arsiv.Konular) dizin.Konular[id] = k;
        // Sitenin yenilenen dizininde artık bulunmayan konulara giden satırlar düşer.
        foreach (int id in arsiv.Konular.Keys)
            dizin.Konular[id] = arsiv.Konular[id] with
            {
                Ogeler = arsiv.Konular[id].Ogeler.Where(o => o.Tur != OgeTuru.Konu || dizin.Konular.ContainsKey(o.Id)).ToList()
            };
        foreach (int kok in arsiv.Kokler) { dizin.Kokler.Remove(kok); dizin.Kokler.Add(kok); }
    }

    /// <summary>Kitabevi ya da site sayfasının uygulamadaki karşılığı olan konu; eklenmemiş olabilir.</summary>
    public static int? KonuNo(Uri u)
    {
        var yol = u.AbsolutePath.ToLowerInvariant();
        var no = SayfaNo().Match(u.Query) is { Success: true } m && int.TryParse(m.Groups[1].Value, out int n) ? n : (int?)null;
        if (u.Host.Equals("m.hakikatkitabevi.com", StringComparison.OrdinalIgnoreCase))
            return yol == "/listen.asp" ? Kitaplar : yol == "/playlist.asp" && no is { } l ? KitapNo(l) : null;
        if (!Ayristirici.SiteIci(u)) return null;
        return yol switch
        {
            "/hakikatkitabevi/dinle.asp" or "/hakikatkitabevi/indir.asp" => Kitaplar,
            "/butunsesler.asp" => SualCevap,
            "/kaynakeserler.asp" => EkBolum.Kaynaklar,
            "/butunsesleralt.asp" when no is { } k => SualNo(k),
            _ when Ayristirici.YerelSayfa(u) is { } y => YaziKonusu(y.Id),
            _ => null
        };
    }

    /// <summary>Yalnızca ses listesinden oluşan yazıların uygulamadaki karşılığı.</summary>
    private static int? YaziKonusu(int id) => id switch
    {
        SitedekiKonu => Kok,
        13612 => Kitaplar,
        13621 => SualCevap,
        13795 => EkBolum.Kaynaklar,
        14956 or 13609 or 13610 or 13611 or 13613 or 13618 or 13622 or 13623 or 13624 => -id,
        _ => null
    };

    /// <summary>"006 1.Bab" yerine "6. 1.Bab"; "000 A Ön Kapak İçi" yerine "Ön Kapak İçi".</summary>
    public static string BolumAdi(string ad)
    {
        ad = Ayristirici.Temizle(ad);
        if (Numara().Match(ad) is not { Success: true } m) return ad;
        int n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        return n > 0 ? $"{n}. {m.Groups[2].Value}" : BasHarf().Replace(m.Groups[2].Value, "");
    }

    [GeneratedRegex(@"^(\d{2,4})\s+(\S.*)$")]
    private static partial Regex Numara();

    [GeneratedRegex(@"^[A-Z]\s+(?=\S)")]
    private static partial Regex BasHarf();

    [GeneratedRegex(@"[?&]id=(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex SayfaNo();
}
