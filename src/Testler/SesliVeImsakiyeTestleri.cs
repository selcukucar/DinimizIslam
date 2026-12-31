using System.Net;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Testler;

public class SesArsiviTestleri
{
    private static Dizin Hazir()
    {
        var d = new Dizin { Kokler = [1], Konular = { [1] = new(1, "Konu", [new(OgeTuru.Konu, 4188, "Kur’an")]), [4188] = new(4188, "Kur’an", [new(OgeTuru.Yazi, 5, "Yazı")]) } };
        SesArsivi.Ekle(d);
        return d;
    }

    [Fact]
    public void Sesli_kitaplar_uygulamayla_gelir_ve_bos_konu_yoktur()
    {
        var d = Hazir();
        Assert.Equal([1, SesArsivi.Kok], d.Kokler);
        var kitaplar = d.Konular[SesArsivi.Kitaplar].Ogeler;
        Assert.Contains(kitaplar, o => o.Baslik == "İslâm Ahlâkı");
        Assert.Equal(3, d.Konular[SesArsivi.TamIlmihal].Ogeler.Count);
        Assert.All(d.Konular.Values.Where(k => k.Id < 0), k => Assert.NotEmpty(k.Ogeler));
        var sesler = d.AltOgeler(SesArsivi.Kok).Where(o => o.Ses).ToList();
        Assert.True(sesler.Count > 6000);
        Assert.All(sesler, o => Assert.True(o.Baslik.Length > 1 && !o.Video && !o.SiteIci && Uri.TryCreate(o.Adres, UriKind.Absolute, out var u)
            && u.Scheme == "https" && u.Host is "dinimizislam.com" or "www.hakikatkitabevi.com"));
    }

    [Fact]
    public void Dizinde_olmayan_konuya_giden_satir_dusurulur()
    {
        var d = Hazir();
        var ogeler = d.Konular[SesArsivi.Kok].Ogeler;
        Assert.Contains(ogeler, o => o.Id == 4188);
        Assert.DoesNotContain(ogeler, o => o.Id == 4443);
        Assert.All(d.Konular.Values.SelectMany(k => k.Ogeler).Where(o => o.Tur == OgeTuru.Konu), o => Assert.True(d.Konular.ContainsKey(o.Id)));
    }

    [Fact]
    public void Kitaplar_ve_bolumleri_aramada_cikar()
    {
        var a = new Arama(Hazir());
        Assert.Equal("İslâm Ahlâkı", a.Bul("islam ahlaki")[0].Oge.Baslik);
        Assert.Contains(a.Bul("namazin farzlari"), s => s.Oge.Ses);
    }

    [Theory]
    [InlineData("006 1.Bab 1.Menakıb", "6. 1.Bab 1.Menakıb")]
    [InlineData("001 Mektub", "1. Mektub")]
    [InlineData("000 A Ön Kapak İçi", "Ön Kapak İçi")]
    [InlineData("00 Giriş", "Giriş")]
    [InlineData("Şeyh Şamil - 1", "Şeyh Şamil - 1")]
    public void Bolum_adi_okunur_hale_gelir(string ham, string ad) => Assert.Equal(ad, SesArsivi.BolumAdi(ham));

    [Theory]
    [InlineData("https://m.hakikatkitabevi.com/playlist.asp?id=9", -109)]
    [InlineData("https://m.hakikatkitabevi.com/listen.asp", SesArsivi.Kitaplar)]
    [InlineData("https://dinimizislam.com/hakikatkitabevi/dinle.asp", SesArsivi.Kitaplar)]
    [InlineData("https://dinimizislam.com/butunsesleralt.asp?id=193", -20193)]
    [InlineData("https://dinimizislam.com/detay.asp?Aid=13623", -13623)]
    [InlineData("https://dinimizislam.com/detay.asp?Aid=5", null)]
    [InlineData("https://kotu.com/playlist.asp?id=9", null)]
    public void Ses_sayfasi_konuya_gider(string adres, int? no) => Assert.Equal(no, SesArsivi.KonuNo(new Uri(adres)));

    [Fact]
    public void Yeni_baslayan_bolum_kalinan_yer_olur()
    {
        var k = new Kullanici();
        List<Oge> l = [new(OgeTuru.Dis, 0, "A", "https://x/a.mp3"), new(OgeTuru.Dis, 0, "B", "https://x/b.mp3")];
        Assert.Equal(-1, k.KalinanSatir(l));
        k.SesYeriYaz(l[0].Adres!, 40, 100);
        k.SesBasladi(l[1].Adres!);
        Assert.Equal(1, k.KalinanSatir(l));
        k.SesBasladi(l[0].Adres!);
        Assert.Equal((0, 40), (k.KalinanSatir(l), k.SesinYeri(l[0].Adres!)));
    }
}

public class ImsakiyeTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_klasor)) Directory.Delete(_klasor, true); }

    private static string Html => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Veri", "imsakiye.html"));
    private const int Istanbul = 16741;

    [Fact]
    public void Gercek_sayfa_gun_gun_okunur()
    {
        var i = Imsakiye.Coz(Html, Istanbul);
        Assert.Equal(("İstanbul", 2026, 29), (i.Sehir, i.Yil, i.Gunler.Count));
        Assert.Equal("1. gün, 19 Şubat Perşembe", i.Gunler[0].Baslik);
        Assert.Equal("İmsak 06:05, Sabah 06:22, Güneş 07:45, Öğle 13:29, İkindi 16:27, Akşam (iftar) 18:52, Yatsı 20:21", i.Gunler[0].Saatler);
        Assert.Equal("26. gün, 16 Mart Pazartesi, Kadir Gecesi", i.Gunler.Single(g => g.KadirGecesi).Baslik);
        Assert.Equal(3, i.Notlar.Count);
        Assert.Contains("20 Mart 2026 Cuma Ramazan Bayram Namazı Vakti: 07:49", i.Notlar);
        Assert.Contains("26. gün, 16 Mart Pazartesi, Kadir Gecesi: İmsak 05:26", i.Metin());
    }

    [Fact]
    public void Bugun_bulunur_ve_gecen_ramazan_bilinir()
    {
        var i = Imsakiye.Coz(Html, Istanbul);
        Assert.Equal((0, 28, -1), (i.GunSirasi(new(2026, 2, 19)), i.GunSirasi(new(2026, 3, 19)), i.GunSirasi(new(2027, 2, 19))));
        Assert.Equal((false, true), (i.Gecmis(new(2026, 3, 19)), i.Gecmis(new(2026, 3, 20))));
    }

    [Fact]
    public void Baska_sehrin_ya_da_eksik_tablonun_saati_gosterilmez()
    {
        Assert.Throws<YapiDegismisException>(() => Imsakiye.Coz(Html, 16709));
        Assert.Throws<YapiDegismisException>(() => Imsakiye.Coz(Html.Replace("5. gün", "beş"), Istanbul));
        Assert.Throws<YapiDegismisException>(() => Imsakiye.Coz(Html.Replace("Güneş</td>", "Güneş</td><td>Kerahat</td>"), Istanbul));
    }

    [Fact]
    public void Sehirler_tekrarsizdir_ve_yalniz_kok_konuda_durur()
    {
        var d = new Dizin();
        Imsakiye.Ekle(d);
        Imsakiye.Ekle(d);
        Assert.Equal([Imsakiye.Kok], d.Kokler);
        var o = d.Konular[Imsakiye.Kok].Ogeler;
        Assert.Equal((81, 81, true), (o.Count, o.Select(x => x.Adres).Distinct().Count(), o.All(x => x.Sehir && !x.SiteIci)));
        Assert.Equal(Istanbul, Imsakiye.SehirNo(o.Single(x => x.Baslik == "İstanbul").Adres!));
    }

    private sealed class Site(Func<HttpResponseMessage> yanit) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage i, CancellationToken c) => Task.FromResult(yanit());
    }

    [Fact]
    public async Task Internet_yokken_kayitli_imsakiye_acilir()
    {
        await new ImsakiyeDeposu(new(new Site(() => new(HttpStatusCode.OK) { Content = new StringContent(Html) })), _klasor).Al(Istanbul, default);
        var kopuk = new ImsakiyeDeposu(new(new Site(() => new(HttpStatusCode.NotFound))), _klasor);
        var (i, kayitli) = await kopuk.Al(Istanbul, default);
        Assert.Equal((true, 29, 2026), (kayitli, i.Gunler.Count, i.Yil));
        await Assert.ThrowsAsync<SayfaYokException>(() => kopuk.Al(16709, default));
    }

    [Fact]
    public async Task Olu_ses_dosyasi_kitabin_geri_kalanini_durdurmaz()
    {
        int n = 0;
        var d = new SesDeposu(new(new Site(() =>
        {
            if (++n == 1) return new(HttpStatusCode.NotFound);
            var c = new ByteArrayContent([1, 2]);
            c.Headers.ContentType = new("audio/mpeg");
            return new(HttpStatusCode.OK) { Content = c };
        })), _klasor);
        List<Baglanti> l = [new(BaglantiTuru.Ses, "A", "https://dinimizislam.com/a.mp3"), new(BaglantiTuru.Ses, "B", "https://dinimizislam.com/b.mp3")];
        Assert.Equal(1, await d.Indir(-109, l, Path.Combine(_klasor, "K"), null, default));
        Assert.Null(d.Yerel(-109, l[0]));
        Assert.NotNull(d.Yerel(-109, l[1]));
        Assert.Equal([-109], d.Yazilar());
    }
}
