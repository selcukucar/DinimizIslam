using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace IslamiBilgiler.Cekirdek;

/// <summary>
/// "Videolar" ana konusu. Sitenin video sayfaları, TGRT FM'in tarihle açılan yayın arşivini gösterir; gün satırları
/// bu yüzden siteye sorulmadan üretilir ve videonun adresi ancak satır açılınca öğrenilir. Diske kaydedilen dizine girmez.
/// </summary>
public static partial class VideoArsivi
{
    public const int Kok = -1;
    private const string Sunucu = "https://arsiv.tgrt-fm.com.tr/";
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly DateOnly Baslangic = new(2016, 1, 1);

    /// <param name="Sayfa">dinimizislam.com sitesinde bu programı gösteren sayfa.</param>
    /// <param name="Gun">Yalnızca haftanın bir günü yayımlanıyorsa o gün.</param>
    private sealed record Program(int Id, string Ad, string Adres, string Sayfa, DayOfWeek? Gun = null);

    private static readonly Program[] Programlar =
    [
        new(-2, "Huzura Doğru", Sunucu + "yayinarsivihd.asp?b=2&d=", "/video/huzuradogru.asp"),
        new(-3, "İslam ve Toplum", Sunucu + "yayinarsiviisvt.asp?d=", "/video/islamvetoplum.asp"),
        new(-4, "Gönül Pınarı", Sunucu + "yayinarsivigp.asp?d=", "/video/gonulpinari.asp", DayOfWeek.Thursday)
    ];

    /// <summary>Sitede başka konuların içinde kalan video bölümleri.</summary>
    private static readonly int[] SitedekiBolumler = [4421, 14563];

    public static bool ArsivMi(string? adres) => adres?.StartsWith(Sunucu, StringComparison.Ordinal) == true;

    /// <summary>Yalnızca yıl, ay ve günlerden oluşan arşiv dalı mı?</summary>
    public static bool TarihDali(Konu k) => (k.Id <= -1_000_000 || Programlar.Any(p => p.Id == k.Id))
        && k.Ogeler.All(o => o.Tur == OgeTuru.Konu || ArsivMi(o.Adres));

    /// <summary>Sitedeki video sayfasının uygulamadaki karşılığı olan konu.</summary>
    public static int? KonuNo(Uri uri) => !Ayristirici.SiteIci(uri) ? null
        : uri.AbsolutePath.Equals("/video/default.asp", StringComparison.OrdinalIgnoreCase) && uri.Query == "?id=1" ? SitedekiBolumler[0]
        : Programlar.FirstOrDefault(p => p.Sayfa.Equals(uri.AbsolutePath, StringComparison.OrdinalIgnoreCase))?.Id;

    public static void Ekle(Dizin dizin, DateOnly sonGun)
    {
        dizin.Kokler.Remove(Kok);
        var secmeler = dizin.Konular.Where(k => k.Key > 0).SelectMany(k => k.Value.Ogeler)
            .Where(o => o.Video && !ArsivMi(o.Adres)).DistinctBy(o => o.Adres).ToList();
        var ana = new List<Oge>();
        foreach (var p in Programlar)
        {
            var ogeler = new List<Oge>();
            var ek = $" ({p.Ad})";
            var secme = secmeler.Where(o => o.Baslik.EndsWith(ek, StringComparison.Ordinal))
                .Select(o => o with { Baslik = o.Baslik[..^ek.Length] }).OrderBy(o => o.Baslik, StringComparer.Create(Tr, true)).ToList();
            if (secme.Count > 0) ogeler.Add(KonuEkle(dizin, p.Id * 1_000_000, "Konularına göre seçme sohbetler", secme));

            for (int yil = sonGun.Year; yil >= Baslangic.Year; yil--)
            {
                var aylar = new List<Oge>();
                for (int ay = yil == sonGun.Year ? sonGun.Month : 12; ay >= 1; ay--)
                {
                    var gunler = Enumerable.Range(1, DateTime.DaysInMonth(yil, ay)).Reverse().Select(g => new DateOnly(yil, ay, g))
                        .Where(g => g <= sonGun && (p.Gun is null || g.DayOfWeek == p.Gun))
                        .Select(g => new Oge(OgeTuru.Dis, 0, g.ToString("d MMMM yyyy dddd", Tr), p.Adres + g.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture))).ToList();
                    if (gunler.Count > 0)
                        aylar.Add(KonuEkle(dizin, p.Id * 1_000_000 - yil * 100 - ay, new DateOnly(yil, ay, 1).ToString("MMMM yyyy", Tr), gunler));
                }
                if (aylar.Count > 0) ogeler.Add(KonuEkle(dizin, p.Id * 1_000_000 - yil * 100, $"{yil}", aylar));
            }
            ana.Add(KonuEkle(dizin, p.Id, p.Ad, ogeler));
        }
        ana.AddRange(SitedekiBolumler.Where(dizin.Konular.ContainsKey).Select(b => new Oge(OgeTuru.Konu, b, dizin.Konular[b].Baslik)));
        KonuEkle(dizin, Kok, "Videolar", ana);
        dizin.Kokler.Add(Kok);
    }

    private static Oge KonuEkle(Dizin dizin, int id, string baslik, List<Oge> ogeler)
    {
        dizin.Konular[id] = new Konu(id, baslik, ogeler);
        return new Oge(OgeTuru.Konu, id, baslik);
    }

    /// <summary>Arşiv sayfasındaki video. O gün yayın yoksa arşiv en son bölümü gösterir; o zaman boş döner.</summary>
    public static Baglanti? Video(string html, string adres)
    {
        var belge = new HtmlParser().ParseDocument(html);
        var baslik = Ayristirici.Temizle(belge.QuerySelector(".playitem span")?.TextContent ?? "");
        var kaynak = belge.QuerySelector(".video-container iframe[src]")?.GetAttribute("src");
        if (baslik.Length == 0) throw new YapiDegismisException(adres);
        if (Tarih().Match(baslik) is not { Success: true } m || !adres.EndsWith("d=" + m.Groups[1].Value, StringComparison.Ordinal)) return null;
        if (kaynak is null || !Uri.TryCreate(kaynak, UriKind.Absolute, out var u) || Ayristirici.Video(u) is null) return null;
        var gun = DateOnly.ParseExact(m.Groups[1].Value, "dd.MM.yyyy", CultureInfo.InvariantCulture).ToString("d MMMM yyyy", Tr);
        var ad = baslik[..m.Index].Trim();
        return new Baglanti(BaglantiTuru.Video, ad.EndsWith(gun, StringComparison.Ordinal) ? ad : $"{ad}, {gun}", u.AbsoluteUri);
    }

    [GeneratedRegex(@"\((\d\d\.\d\d\.\d{4})\)$")]
    private static partial Regex Tarih();
}
