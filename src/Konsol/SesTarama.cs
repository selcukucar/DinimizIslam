using System.Collections.Concurrent;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using IslamiBilgiler.Cekirdek;

/// <summary>Uygulamayla gelen ses listelerini (sesler.json) siteden çıkarır. Eksik ya da boş sayfa bulursa dosya yazmaz.</summary>
internal static class SesTarama
{
    private const string Kitabevi = "https://m.hakikatkitabevi.com/playlist.asp?id=";

    private static readonly (int No, string Ad)[] TamIlmihal =
        [(2, "Tam İlmihâl, Birinci Kısım"), (3, "Tam İlmihâl, İkinci Kısım"), (4, "Tam İlmihâl, Üçüncü Kısım")];

    private static readonly (int No, string Ad)[] Kitaplar =
    [
        (5, "Mektûbât Tercemesi"), (9, "İslâm Ahlâkı"), (8, "Herkese Lâzım Olan Îmân"), (16, "Namâz Kitâbı"), (6, "Fâideli Bilgiler"),
        (7, "Hak Sözün Vesîkaları"), (10, "Eshâb-ı Kirâm"), (11, "Kıyâmet ve Âhıret"), (13, "Cevâb Veremedi"),
        (14, "İngiliz Câsûsunun İ’tirâfları"), (15, "Kıymetsiz Yazılar"), (17, "Şevâhid-ün Nübüvve, Peygamberlik Müjdeleri"),
        (18, "Menâkıb-ı Çihâr Yâr-i Güzîn")
    ];

    public static async Task<Dizin> Tara(SiteIstemcisi site)
    {
        using var sinir = new SemaphoreSlim(2);
        async Task<IDocument> Al(string adres)
        {
            await sinir.WaitAsync();
            try { await Task.Delay(250); return new HtmlParser().ParseDocument(await site.SayfaAl(adres)); }
            finally { sinir.Release(); }
        }
        var d = new Dizin { Tarih = DateTime.UtcNow, Kokler = [SesArsivi.Kok] };
        Oge Koy(int id, string ad, IEnumerable<Oge> ogeler)
        {
            var l = ogeler.DistinctBy(o => (o.Tur, o.Id, o.Adres)).ToList();
            if (l.Count == 0) throw new YapiDegismisException(ad);
            d.Konular[id] = new Konu(id, ad, l);
            return new Oge(OgeTuru.Konu, id, ad);
        }
        static Oge Ses(string ad, string adres) => new(OgeTuru.Dis, 0, ad, new Uri(Ayristirici.Kok, adres).AbsoluteUri);

        // Kitaplar
        async Task<Oge[]> KitaplariAl((int No, string Ad)[] l)
        {
            var sayfalar = await Task.WhenAll(l.Select(k => Al(Kitabevi + k.No)));
            return l.Zip(sayfalar, (k, s) => Koy(SesArsivi.KitapNo(k.No), k.Ad, s.QuerySelectorAll("ul.dinle a[href]")
                .Select(a => Ses(SesArsivi.BolumAdi(a.TextContent), a.GetAttribute("href")!)).Where(o => o.Ses))).ToArray();
        }
        var tam = Koy(SesArsivi.TamIlmihal, "Tam İlmihâl, Seâdet-i Ebediyye", await KitaplariAl(TamIlmihal));
        var kitaplar = Koy(SesArsivi.Kitaplar, "Sesli kitaplar", [tam, .. await KitaplariAl(Kitaplar)]);

        // Sesli soru ve cevaplar
        static List<(int No, string Ad)> Kategoriler(IDocument s) => s.QuerySelectorAll("a.menu[href*='butunsesleralt.asp?id=']")
            .Select(a => (int.Parse(a.GetAttribute("href")!.Split("id=")[1]), Ayristirici.Temizle(a.TextContent))).Where(k => k.Item2.Length > 0).DistinctBy(k => k.Item1).ToList();
        static IEnumerable<Oge> Sesler(IDocument s)
        {
            string? ad = null;
            foreach (var e in s.QuerySelectorAll("span.menu, a[href]"))
                if (e.LocalName == "span") ad = Ayristirici.Temizle(e.TextContent);
                else if (ad is { Length: > 0 } && Ses(ad, e.GetAttribute("href") is { } h && h.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ? h : "x") is { Ses: true } o)
                {
                    yield return o;
                    ad = null;
                }
        }
        var ana = await Task.WhenAll(Enumerable.Range(1, 4).Select(i => Al("butunsesler.asp" + (i > 1 ? $"?s={i}" : ""))));
        var gorulen = new ConcurrentDictionary<int, bool>();
        async Task<Oge> Kategori((int No, string Ad) k)
        {
            var s = await Al($"butunsesleralt.asp?id={k.No}");
            var altlar = Kategoriler(s).Where(a => gorulen.TryAdd(a.No, true)).ToList();
            var alt = await Task.WhenAll(altlar.Select(Kategori));
            lock (d) return Koy(SesArsivi.SualNo(k.No), k.Ad, [.. alt, .. Sesler(s)]);
        }
        var ustler = ana.SelectMany(Kategoriler).Where(k => gorulen.TryAdd(k.No, true)).ToList();
        var sual = Koy(SesArsivi.SualCevap, "Sesli dini konular, soru ve cevaplar", [.. await Task.WhenAll(ustler.Select(Kategori)), .. ana.SelectMany(Sesler)]);

        // Seriler
        var kok = new List<Oge> { kitaplar, sual, new(OgeTuru.Konu, 4188, "Kur’an-ı kerim (Sesli ve Yazılı)"),
            new(OgeTuru.Konu, 4443, "Kur’an-ı kerim tefsiri"), new(OgeTuru.Konu, 15016, "Elifba dersleri") };
        var liste = Ayristirici.Konu((await Al($"detay.asp?id={SesArsivi.SitedekiKonu}")).Source.Text, "sesli yayınlar");
        var kaset = await Al("https://www.hakikatkitabevi.com/turkce/kaset.htm");
        List<Oge> Kasetler(string parca) => kaset.QuerySelectorAll("a[href]").Where(a => a.GetAttribute("href")!.Contains(parca, StringComparison.OrdinalIgnoreCase))
            .Select(a => new Oge(OgeTuru.Dis, 0, Ayristirici.Temizle(a.TextContent), new Uri(new Uri("https://www.hakikatkitabevi.com/turkce/"), a.GetAttribute("href")!).AbsoluteUri))
            .Where(o => o.Ses && o.Baslik.Length > 0).ToList();
        kok.Add(Koy(SesArsivi.AloBilgi, "Alo Bilgi", Kasetler("/AloBilgi")));
        foreach (var o in liste.Ogeler.Where(o => o.Tur == OgeTuru.Yazi && o.Id is not (13612 or 13621 or 13617)))
        {
            var y = Ayristirici.Yazi((await Al($"detay.asp?Aid={o.Id}")).Source.Text, o.Id, o.Baslik);
            var sesler = y.Baglantilar.Where(b => b.Tur == BaglantiTuru.Ses).ToList();
            kok.Add(sesler.Count > 1 ? Koy(-o.Id, o.Baslik, [.. sesler.Select(b => Ses(b.Metin, b.Adres)), .. o.Id == 13609 ? Kasetler("/AhGurbet") : []]) : o);
        }
        Koy(SesArsivi.Kok, "Sesli Yayınlar", kok);
        return d;
    }
}
