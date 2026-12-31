using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace IslamiBilgiler.Cekirdek;

/// <param name="Ramazan">Örneğin "1. gün".</param>
/// <param name="Tarih">Sitede yazdığı gibi, örneğin "19 Şubat Perşembe".</param>
/// <param name="Vakitler">Vaktin adı ve saati, gün içindeki sırasıyla.</param>
public sealed record ImsakiyeGunu(string Ramazan, string Tarih, List<Vakit> Vakitler, bool KadirGecesi = false)
{
    public string Baslik => $"{Ramazan}, {Tarih}{(KadirGecesi ? ", Kadir Gecesi" : "")}";
    public string Saatler => string.Join(", ", Vakitler.Select(v => $"{v.Ad} {v.Saat}"));
}

public sealed record Vakit(string Ad, string Saat);

/// <summary>Bir şehrin, sitede yayımlanan yıla ait ramazan imsakiyesi.</summary>
public sealed partial record Imsakiye(int Il, string Sehir, int Yil, List<ImsakiyeGunu> Gunler, List<string> Notlar)
{
    public const int Kok = -30;
    public const string Taban = "https://ramazan.dinimizislam.com/imsakiye.asp?il=";
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static readonly (int No, string Ad)[] Sehirler =
    [
        (16702, "Adana"), (16703, "Adapazarı (Sakarya)"), (16704, "Adıyaman"), (16705, "Afyon"), (16706, "Ağrı"),
        (16707, "Aksaray"), (16708, "Amasya"), (16709, "Ankara"), (16710, "Antakya (Hatay)"), (16711, "Antalya"),
        (16712, "Ardahan"), (16713, "Artvin"), (16714, "Aydın"), (16715, "Balıkesir"), (16716, "Bartın"),
        (16717, "Batman"), (16718, "Bayburt"), (16719, "Bilecik"), (16720, "Bingöl"), (16721, "Bitlis"),
        (16722, "Bolu"), (16723, "Burdur"), (16724, "Bursa"), (16725, "Çanakkale"), (16726, "Çankırı"),
        (16727, "Çorum"), (16728, "Denizli"), (16729, "Diyarbakır"), (18197, "Düzce"), (16730, "Edirne"),
        (16731, "Elazığ"), (16732, "Erzincan"), (16733, "Erzurum"), (16734, "Eskişehir"), (16735, "Gaziantep"),
        (16736, "Giresun"), (16737, "Gümüşhane"), (16738, "Hakkari"), (16739, "Iğdır"), (16740, "Isparta"),
        (16741, "İstanbul"), (16742, "İzmir"), (62353, "İzmit (Kocaeli)"), (16743, "Kahramanmaraş"), (16744, "Karabük"),
        (16745, "Karaman"), (16746, "Kars"), (16747, "Kastamonu"), (16748, "Kayseri"), (16750, "Kırıkkale"),
        (16751, "Kırklareli"), (16752, "Kırşehir"), (16749, "Kilis"), (16753, "Konya"), (16754, "Kütahya"),
        (16755, "Malatya"), (16756, "Manisa"), (16757, "Mardin"), (16758, "Mersin"), (16759, "Muğla"),
        (16760, "Muş"), (16761, "Nevşehir"), (16762, "Niğde"), (16763, "Ordu"), (16764, "Osmaniye"),
        (16765, "Rize"), (16766, "Samsun"), (16767, "Siirt"), (16768, "Sinop"), (16769, "Sivas"),
        (16770, "Şanlıurfa"), (16771, "Şırnak"), (16772, "Tekirdağ"), (16773, "Tokat"), (16774, "Trabzon"),
        (16775, "Tunceli"), (18138, "Uşak"), (18159, "Van"), (18161, "Yalova"), (18180, "Yozgat"),
        (18196, "Zonguldak")
    ];

    /// <summary>Şehirleri "İmsakiye" ana konusu olarak ekler. Diske kaydedilen dizine girmez.</summary>
    public static void Ekle(Dizin dizin)
    {
        dizin.Kokler.Remove(Kok);
        dizin.Kokler.Add(Kok);
        dizin.Konular[Kok] = new Konu(Kok, "İmsakiye", Sehirler.Select(s => new Oge(OgeTuru.Dis, 0, s.Ad, Taban + s.No)).ToList());
    }

    public static int SehirNo(string adres) => int.Parse(adres[Taban.Length..], CultureInfo.InvariantCulture);

    public static Imsakiye Coz(string html, int il)
    {
        var belge = new HtmlParser().ParseDocument(html);
        var sehir = Sehirler.FirstOrDefault(s => s.No == il).Ad ?? "";
        List<string>? adlar = null;
        var gunler = new List<ImsakiyeGunu>();
        foreach (var tr in belge.QuerySelectorAll("tr"))
        {
            var h = tr.Children.Where(c => c.LocalName is "td" or "th").Select(c => Ayristirici.Temizle(c.TextContent)).ToList();
            if (h.Count < 4) continue;
            // Vakitlerin sırası ve adı tablonun başlığından alınır; site sütun eklerse yanlış ad okunmasın.
            if (h[0] == "Ramazan" && h[1] == "Tarih") { adlar = h[2..]; continue; }
            if (!Gun().IsMatch(h[0]) || !h.Skip(2).All(x => Saat().IsMatch(x))) continue;
            if (adlar is null || adlar.Count != h.Count - 2) throw new YapiDegismisException(Taban + il);
            gunler.Add(new(h[0], h[1], adlar.Zip(h.Skip(2), (a, s) => new Vakit(a == "Akşam" ? "Akşam (iftar)" : a, s)).ToList(),
                tr.ClassList.Contains("kadir-gecesi")));
        }
        // İstenen şehrin gerçekten geldiği başlıktan denetlenir; yanlış şehrin saatini göstermek, göstermemekten kötüdür.
        var baslik = Ayristirici.Temizle(belge.Title ?? "");
        if (gunler.Count is < 29 or > 30 || sehir.Length == 0 || !baslik.StartsWith(sehir + " için", StringComparison.Ordinal)
            || YilAdi().Match(baslik) is not { Success: true } y) throw new YapiDegismisException(Taban + il);
        var notlar = belge.QuerySelectorAll("p").Select(p => Ayristirici.Temizle(p.TextContent))
            .Where(p => p.StartsWith("Kadir Gecesi") || p.StartsWith("Tehbih") || p.StartsWith("Tenbih") || p.Contains("Bayram Namazı Vakti"))
            .Select(p => p.Replace("Tehbih", "Tenbih").Replace(" :", ":")).Distinct().ToList();
        return new(il, sehir, int.Parse(y.Groups[1].Value, CultureInfo.InvariantCulture), gunler, notlar);
    }

    private DateOnly? Gunu(ImsakiyeGunu g) => TarihBasi().Match(g.Tarih) is { Success: true } m
        && DateOnly.TryParseExact($"{m.Value} {Yil}", "d MMMM yyyy", Tr, DateTimeStyles.None, out var t) ? t : null;

    /// <summary>Verilen günün sırası; o gün ramazanda değilse eksi bir.</summary>
    public int GunSirasi(DateOnly gun) => Gunler.FindIndex(g => Gunu(g) == gun);

    public bool Gecmis(DateOnly gun) => Gunu(Gunler[^1]) is { } son && son < gun;

    public string Ad => $"{Sehir} için {Yil} ramazan imsakiyesi";

    /// <summary>Kopyalamak ve dosyaya yazmak için; her gün tek satırdadır.</summary>
    public string Metin()
    {
        var sb = new StringBuilder(Ad).AppendLine();
        foreach (var g in Gunler) sb.AppendLine($"{g.Baslik}: {g.Saatler}");
        foreach (var n in Notlar) sb.AppendLine(n);
        return sb.Append("Kaynak: ").Append(Taban).Append(Il).ToString();
    }

    [GeneratedRegex(@"^\d{1,2}\. gün$")]
    private static partial Regex Gun();

    [GeneratedRegex(@"^\d{1,2}:\d\d$")]
    private static partial Regex Saat();

    [GeneratedRegex(@"\b(20\d\d) Yılı Ramazan İmsakiyesi")]
    private static partial Regex YilAdi();

    [GeneratedRegex(@"^\d{1,2} \p{L}+")]
    private static partial Regex TarihBasi();
}

/// <summary>İmsakiyeleri siteden alır; siteye ulaşılamazsa daha önce açılmış olanı verir.</summary>
public sealed class ImsakiyeDeposu(SiteIstemcisi istemci, string klasor)
{
    private string Dosya(int il) => Path.Combine(klasor, $"{il}.json");

    /// <returns>İmsakiye ve onun internetsiz, diskten gelip gelmediği.</returns>
    public async Task<(Imsakiye Imsakiye, bool Kayitli)> Al(int il, CancellationToken iptal)
    {
        try
        {
            var i = Cekirdek.Imsakiye.Coz(await istemci.SayfaAl(Cekirdek.Imsakiye.Taban + il, TimeSpan.FromSeconds(10), iptal), il);
            try { YaziDeposu.GuvenliYaz(Dosya(il), JsonSerializer.Serialize(i)); }
            catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
            return (i, false);
        }
        catch (Exception h) when (!iptal.IsCancellationRequested
            && h is HttpRequestException or TaskCanceledException or YapiDegismisException or SayfaYokException or DisAdresException)
        {
            if (Kayitli(il) is { } k) return (k, true);
            throw;
        }
    }

    private Imsakiye? Kayitli(int il)
    {
        try
        {
            return File.Exists(Dosya(il)) && JsonSerializer.Deserialize<Imsakiye>(File.ReadAllText(Dosya(il))) is { Gunler.Count: > 0, Notlar: not null } i ? i : null;
        }
        catch (Exception h) when (h is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }
}
