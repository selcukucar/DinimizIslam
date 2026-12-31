using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace IslamiBilgiler.Cekirdek;

/// <summary>Sitenin HTML sayfalarını düz metne ve listelere çevirir. İnternete çıkmaz.</summary>
public static partial class Ayristirici
{
    public static readonly Uri Kok = new("https://dinimizislam.com/");

    private static readonly HashSet<string> Bloklar = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "table", "tr", "ul", "ol", "li", "h1", "h2", "h3", "h4", "h5", "h6",
        "blockquote", "center", "hr", "section", "article", "pre", "dl", "dt", "dd"
    };

    private static readonly HashSet<string> Atlananlar = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "noscript", "iframe", "object", "embed", "input", "button", "select", "textarea"
    };

    /// <summary>Ana sayfadaki ana konular, sitedeki sırayla.</summary>
    public static List<Oge> AnaKonular(string html)
    {
        var belge = new HtmlParser().ParseDocument(html);
        var sonuc = new List<Oge>();
        foreach (var a in belge.QuerySelectorAll("a[href]"))
        {
            // Ana konu menüsü göreli adres kullanır; reklam ve duyuru bağlantıları tam adreslidir.
            var href = a.GetAttribute("href")!;
            if (!href.StartsWith("detay.asp?id=", StringComparison.OrdinalIgnoreCase)) continue;
            var oge = OgeYap(a);
            if (oge is { Tur: OgeTuru.Konu } && sonuc.All(o => o.Id != oge.Id)) sonuc.Add(oge);
        }
        return sonuc;
    }

    /// <summary>Ana sayfadaki "Son güncellenenler" listesi.</summary>
    public static List<Oge> SonGuncellenenler(string html) => new HtmlParser().ParseDocument(html)
        .QuerySelectorAll("a.son-eklenen[href]").Select(OgeYap).OfType<Oge>().Where(o => o.Tur == OgeTuru.Yazi).DistinctBy(o => o.Id).ToList();

    public static KonuSayfasi Konu(string html, string adres)
    {
        var belge = new HtmlParser().ParseDocument(html);
        var alan = belge.QuerySelector(".breadcrumb") ?? throw new YapiDegismisException(adres);
        var baslik = Temizle(alan.QuerySelectorAll("a.yol").LastOrDefault()?.TextContent ?? "");

        var ogeler = new List<Oge>();
        foreach (var a in alan.QuerySelectorAll("a.menu-alt[href]"))
            if (OgeYap(a) is { } oge && !ogeler.Contains(oge)) ogeler.Add(oge);

        int son = 1;
        foreach (var a in alan.QuerySelectorAll("a.link-blue[href]"))
            if (SayfaNo().Match(a.GetAttribute("href")!) is { Success: true } m)
                son = Math.Max(son, int.Parse(m.Groups[1].Value));

        return new KonuSayfasi(baslik, ogeler, son);
    }

    public static Yazi Yazi(string html, int id, string adres)
    {
        var belge = new HtmlParser().ParseDocument(html);
        var icerik = belge.QuerySelector("#content") ?? throw new YapiDegismisException(adres);
        var baslik = Temizle(belge.QuerySelector("h1.baslik")?.TextContent ?? "");
        if (baslik.Length == 0) throw new YapiDegismisException(adres);

        var yol = belge.QuerySelectorAll(".breadcrumb a.yol").Select(a => Temizle(a.TextContent))
            .Where(m => m.Length > 0).ToList();
        if (yol.Count > 0 && yol[^1] == baslik) yol.RemoveAt(yol.Count - 1);

        var (metin, baglantilar) = (Metin(icerik), Baglantilar(icerik));
        // Yalnızca açıklamasız resimden oluşan sayfa boş görünmesin.
        if (metin.Length == 0 && baglantilar.Count == 0)
        {
            baglantilar = icerik.QuerySelectorAll("img[src]").Select(r => Adres(r.GetAttribute("src")!)).OfType<Uri>()
                .Select((u, i) => new Baglanti(BaglantiTuru.Dis, $"{i + 1}. resim", u.AbsoluteUri)).ToList();
            if (baglantilar.Count > 0) metin = "Bu sayfada yazı yok, yalnızca resim var. Sitede resmin açıklaması bulunmuyor. Resmi bağlantılardan tarayıcıda açabilirsiniz.";
        }
        return VideolariBelirle(new Yazi(id, baslik, string.Join(" > ", yol), metin, baglantilar));
    }

    /// <summary>
    /// YouTube ve Vimeo bağlantılarını video olarak işaretler; adsız olanlara yazının başlığını verir.
    /// Eski sürümlerin kaydettiği yazılara da uygulanır, böylece yeniden indirmek gerekmez.
    /// </summary>
    public static Yazi VideolariBelirle(Yazi y)
    {
        var liste = y.Baglantilar.Select(b => b.Tur == BaglantiTuru.Dis && Video(new Uri(b.Adres)) is not null
            ? b with { Tur = BaglantiTuru.Video, Metin = b.Metin == "Video" ? y.Baslik : b.Metin } : b).ToList();
        return y with { Baglantilar = liste };
    }

    /// <summary>Tek bir videonun sitesi ve kodu; kanal ya da oynatma listesi için boş döner.</summary>
    public static (string Site, string Kod)? Video(Uri u)
    {
        var sunucu = u.Host.ToLowerInvariant();
        if (sunucu.StartsWith("www.") || sunucu.StartsWith("m.")) sunucu = sunucu[(sunucu.IndexOf('.') + 1)..];
        var m = sunucu switch
        {
            "youtube.com" or "youtube-nocookie.com" => YoutubeKodu().Match(u.PathAndQuery),
            "youtu.be" => KisaKod().Match(u.AbsolutePath),
            "player.vimeo.com" or "vimeo.com" => VimeoKodu().Match(u.AbsolutePath),
            _ => Match.Empty
        };
        return m.Success ? (sunucu.Contains("vimeo") ? "vimeo" : "youtube", m.Groups[1].Value) : null;
    }

    [GeneratedRegex(@"^/(?:embed/|shorts/|live/|v/|watch\?(?:.*&)?v=)(?!videoseries)([\w-]{11})(?![\w-])")]
    private static partial Regex YoutubeKodu();

    [GeneratedRegex(@"^/([\w-]{11})$")]
    private static partial Regex KisaKod();

    [GeneratedRegex(@"^/(?:video/)?(\d+)/?$")]
    private static partial Regex VimeoKodu();

    /// <summary>Bir HTML parçasını ekran okuyucuda satır satır okunacak düz metne çevirir.</summary>
    public static string Metin(INode kok)
    {
        var sb = new StringBuilder();
        Gez(kok, sb);
        var satirlar = sb.ToString().Split('\n').Select(Temizle).ToList();

        // Boş satırlar ekran okuyucuda gereksiz duraktır; paragraflar tek satır sonuyla ayrılır.
        return string.Join("\n", satirlar.Where(s => s.Length > 0));
    }

    private static void Gez(INode dugum, StringBuilder sb)
    {
        foreach (var c in dugum.ChildNodes)
        {
            if (c is IText t)
            {
                sb.Append(t.Data.Replace('\n', ' ').Replace('\r', ' '));
                continue;
            }
            if (c is not IElement e || Atlananlar.Contains(e.LocalName)) continue;

            if (e.LocalName == "br") { sb.Append('\n'); continue; }
            if (e.LocalName == "img")
            {
                var alt = Temizle(e.GetAttribute("alt") ?? "");
                if (alt.Length > 0) sb.Append($" [Resim: {alt}] ");
                continue;
            }

            bool blok = Bloklar.Contains(e.LocalName);
            if (blok) sb.Append('\n');
            if (e.LocalName == "li") sb.Append("• ");
            Gez(e, sb);
            if (blok) sb.Append('\n');
            else if (e.LocalName is "td" or "th") sb.Append(' ');
        }
    }

    internal static List<Baglanti> Baglantilar(IElement icerik)
    {
        var sonuc = new List<Baglanti>();
        foreach (var e in icerik.QuerySelectorAll("a[href], iframe[src], audio[src], source[src]"))
        {
            var ham = e.GetAttribute("href") ?? e.GetAttribute("src") ?? "";
            if (Adres(ham) is not { } uri) continue;

            var metin = Temizle(e.TextContent);
            Baglanti b;
            if (YerelSayfa(uri) is { } yerel)
                b = new Baglanti(yerel.Tur == OgeTuru.Yazi ? BaglantiTuru.Yazi : BaglantiTuru.Konu,
                    metin.Length > 0 ? metin : "Adsız bağlantı", uri.AbsoluteUri, yerel.Id);
            else if (uri.AbsolutePath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                b = new Baglanti(BaglantiTuru.Ses, metin.Length > 0 ? metin : Path.GetFileName(uri.LocalPath), uri.AbsoluteUri);
            else
                b = new Baglanti(BaglantiTuru.Dis,
                    metin.Length > 0 ? metin : e.LocalName == "iframe" ? "Video" : uri.Host, uri.AbsoluteUri);

            if (sonuc.All(x => x.Adres != b.Adres)) sonuc.Add(b);
        }
        return sonuc;
    }

    private static Oge? OgeYap(IElement a)
    {
        var baslik = Temizle(a.TextContent);
        if (baslik.Length == 0 || Adres(a.GetAttribute("href") ?? "") is not { } uri) return null;
        return YerelSayfa(uri) is { } y
            ? new Oge(y.Tur, y.Id, baslik)
            : new Oge(OgeTuru.Dis, 0, baslik, uri.AbsoluteUri);
    }

    /// <summary>Yalnızca http ve https adreslerini kabul eder.</summary>
    private static Uri? Adres(string href)
    {
        href = href.Trim();
        if (href.Length == 0 || href.StartsWith('#')) return null;
        return Uri.TryCreate(Kok, href, out var uri) && (uri.Scheme is "http" or "https") ? uri : null;
    }

    public static bool SiteIci(Uri uri) =>
        uri.Host.ToLowerInvariant() is "dinimizislam.com" or "www.dinimizislam.com";

    public static (OgeTuru Tur, int Id)? YerelSayfa(Uri uri)
    {
        if (!SiteIci(uri)) return null;
        var m = DetayAdresi().Match(uri.PathAndQuery);
        if (!m.Success || !int.TryParse(m.Groups[2].Value, out int id)) return null;
        return (m.Groups[1].Value.Length == 3 ? OgeTuru.Yazi : OgeTuru.Konu, id);
    }

    /// <summary>Görünmez karakterleri atar, boşlukları teke indirir.</summary>
    public static string Temizle(string s)
    {
        var sb = new StringBuilder(s.Length);
        bool bosluk = false;
        foreach (char c in s)
        {
            if (c is '\u00AD' or '\u200B' or '\u2060' or '\uFEFF') continue;
            if (char.IsWhiteSpace(c) || char.IsControl(c)) { bosluk = sb.Length > 0; continue; }
            if (bosluk) { sb.Append(' '); bosluk = false; }
            sb.Append(c);
        }
        return sb.ToString();
    }

    // "&v=yt" ekli adresler yazı değildir, YouTube'a yönlenir.
    [GeneratedRegex(@"^/detay\.asp\?(aid|id)=(\d+)(?!.*[?&]v=)", RegexOptions.IgnoreCase)]
    private static partial Regex DetayAdresi();

    [GeneratedRegex(@"[?&]pg=(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex SayfaNo();
}
