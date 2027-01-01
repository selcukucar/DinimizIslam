using System.Net;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Testler;

public class AyristiriciTestleri
{
    private static string YaziHtml(string icerik) => $"""
        <div class="breadcrumb"><a href='detay.asp?id=26' class='yol'>Üst konu</a> &gt; <a href='detay.asp?Aid=5' class='yol'>Örnek yazı</a></div>
        <h1 class="baslik">Örnek yazı</h1><div class="metin" id="content">{icerik}</div>
        """;

    private static Yazi Coz(string icerik) => Ayristirici.Yazi(YaziHtml(icerik), 5, "x");

    [Fact]
    public void Yazi_baslik_yol_ve_metni_ayrilir()
    {
        var y = Coz("<style>.a{color:red}</style><p>Bir&nbsp; <b>iki</b><br>\r\nüç</p><script>x()</script><p>d&ouml;rt</p>");
        Assert.Equal("Örnek yazı", y.Baslik);
        Assert.Equal("Üst konu", y.KonuYolu);
        Assert.Equal("Bir iki\nüç\ndört", y.Metin);
    }

    [Fact]
    public void Gorunmez_karakterler_atilir() => Assert.Equal("namaz", Coz("na\u00ADm\u200Baz").Metin);

    [Fact]
    public void Liste_ve_tablo_okunur_kalir() =>
        Assert.Equal("• a\n• b\n1 2\n3 4", Coz("<ul><li>a</li><li>b</li></ul><table><tr><td>1</td><td>2</td></tr><tr><td>3</td><td>4</td></tr></table>").Metin);

    [Fact]
    public void Baglantilar_turune_ayrilir()
    {
        var b = Coz("""
            <a href="detay.asp?Aid=7">yazı</a><a href="https://dinimizislam.com/detay.asp?id=8">konu</a>
            <a href="Download/a.mp3">ses</a><iframe src="//www.youtube.com/embed/x"></iframe>
            <a href="javascript:kotu()">js</a><a href="file:///c:/x.exe">dosya</a><a href="#ust">üst</a><a href="https://baska.com/detay.asp?Aid=9">dış</a>
            """).Baglantilar;
        Assert.Equal([BaglantiTuru.Yazi, BaglantiTuru.Konu, BaglantiTuru.Ses, BaglantiTuru.Dis, BaglantiTuru.Dis], b.Select(x => x.Tur));
        Assert.Equal((7, 8), (b[0].Id, b[1].Id));
    }

    [Fact]
    public void Youtube_yonlendirmesi_konu_sayilmaz()
    {
        var k = Ayristirici.Konu("<div class='breadcrumb'><a class='menu-alt' href='https://dinimizislam.com/detay.asp?id=14981&v=yt'>Video</a></div>", "x");
        Assert.Equal(new Oge(OgeTuru.Dis, 0, "Video", "https://dinimizislam.com/detay.asp?id=14981&v=yt"), Assert.Single(k.Ogeler));
    }

    [Theory]
    [InlineData("https://www.youtube.com/embed/wUsTl3QQVX8?rel=0&autoplay=1", "youtube", "wUsTl3QQVX8")]
    [InlineData("https://www.youtube.com/watch?t=5&v=wUsTl3QQVX8", "youtube", "wUsTl3QQVX8")]
    [InlineData("https://youtu.be/wUsTl3QQVX8?t=3", "youtube", "wUsTl3QQVX8")]
    [InlineData("https://player.vimeo.com/video/123?title=0", "vimeo", "123")]
    [InlineData("https://www.youtube.com/embed/videoseries?list=PL1", null, null)]
    [InlineData("https://www.youtube.com/@dinimizislamtv", null, null)]
    [InlineData("https://kotu.com/embed/wUsTl3QQVX8", null, null)]
    public void Video_adresi_taninir(string adres, string? site, string? kod)
    {
        var v = Ayristirici.Video(new Uri(adres));
        Assert.Equal((site, kod), (v?.Site, v?.Kod));
    }

    [Fact]
    public void Gomulu_video_ses_sayilir_ve_basligi_alir()
    {
        var y = Coz("""<iframe src="https://www.youtube.com/embed/wUsTl3QQVX8?rel=0"></iframe><audio><source src="Download/a.mp3"></audio>""");
        Assert.Equal([(BaglantiTuru.Video, "Örnek yazı"), (BaglantiTuru.Ses, "a.mp3")], y.Sesler.Select(s => (s.Tur, s.Metin)));
    }

    [Fact]
    public void Eski_surumun_kaydi_da_video_olarak_okunur()
    {
        var klasor = Directory.CreateTempSubdirectory("di-test").FullName;
        File.WriteAllText(Path.Combine(klasor, "3.json"), """
            {"Id":3,"Baslik":"5. Cüz","KonuYolu":"","Metin":"m","Baglantilar":[{"Tur":3,"Metin":"Video","Adres":"https://www.youtube.com/embed/wUsTl3QQVX8","Id":0}]}
            """);
        var y = new YaziDeposu(new SiteIstemcisi(), klasor).Kayitli(3);
        Directory.Delete(klasor, true);
        Assert.Equal((BaglantiTuru.Video, "5. Cüz"), (y!.Sesler[0].Tur, y.Sesler[0].Metin));
    }

    [Fact]
    public void Yapi_taninmazsa_hata_verilir() =>
        Assert.Throws<YapiDegismisException>(() => Ayristirici.Yazi("<p>bambaşka</p>", 1, "x"));
}

public class DizinTestleri
{
    private static string KonuHtml(string ogeler, string sayfalar = "") =>
        $"<div class='breadcrumb'><a class='yol' href='#'>K</a>{ogeler}{sayfalar}</div>";

    private static string Bag(string q, string ad) => $"<a href='https://dinimizislam.com/detay.asp?{q}' class='menu-alt'>{ad}</a>";

    [Fact]
    public async Task Sayfalama_alt_konu_ve_dongu_dogru_islenir()
    {
        var site = new Dictionary<string, string>
        {
            [""] = "<a href='detay.asp?id=1'>Bir</a><a href='https://dinimizislam.com/detay.asp?id=99'>Reklam</a>",
            ["detay.asp?id=1"] = KonuHtml(Bag("id=2", "İki") + Bag("Aid=10", "On") + Bag("id=404", "Yok"), "<a class='link-blue' href='detay.asp?id=1&pg=2'>2</a>"),
            ["detay.asp?id=1&pg=2"] = KonuHtml(Bag("Aid=11", "On bir")),
            ["detay.asp?id=2"] = KonuHtml(Bag("id=1", "Geri"))
        };
        var d = await DizinServisi.SitedenOlustur((a, _) => site.TryGetValue(a, out var h)
            ? Task.FromResult(h) : throw new SayfaYokException(a), beklemeMs: 0);
        Assert.Equal([1], d.Kokler);
        Assert.Equal([1, 2], d.Konular.Keys.Order());
        Assert.Equal(["İki", "On", "On bir"], d.Konular[1].Ogeler.Select(o => o.Baslik));
        Assert.Equal(2, d.YaziSayisi);
    }

    [Fact]
    public async Task Konu_indirilemezse_yarim_dizin_donmez() =>
        await Assert.ThrowsAsync<HttpRequestException>(() => DizinServisi.SitedenOlustur(
            (a, _) => a == "" ? Task.FromResult("<a href='detay.asp?id=1'>Bir</a>") : throw new HttpRequestException(), beklemeMs: 0));

    [Fact]
    public void Konunun_alt_yazilari_dongude_takilmadan_toplanir()
    {
        Oge Y(int i) => new(OgeTuru.Yazi, i, ""); Oge K(int i) => new(OgeTuru.Konu, i, "");
        var d = new Dizin { Konular = { [1] = new(1, "", [Y(10), K(2)]), [2] = new(2, "", [Y(11), Y(10), K(1)]), [3] = new(3, "", [Y(12)]) } };
        Assert.Equal([10, 11], d.AltYazilar(1));
    }

    [Fact]
    public void Kok_cikarilinca_yalniz_ona_bagli_konular_gider()
    {
        Konu K(int id, params int[] alt) => new(id, "K" + id, alt.Select(a => new Oge(OgeTuru.Konu, a, "K" + a)).ToList());
        var d = new Dizin { Kokler = [1, 2], Konular = { [1] = K(1, 3), [2] = K(2, 3, 4), [3] = K(3), [4] = K(4, 2) } };
        DizinServisi.KokuCikar(d, 2);
        Assert.Equal([1], d.Kokler);
        Assert.Equal([1, 3], d.Konular.Keys.Order());
    }

    [Fact]
    public void Uygulamayla_gelen_dizin_dolu()
    {
        var d = new DizinServisi(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json")).Yukle();
        Assert.True(d.Kokler.Count >= 30);
        Assert.DoesNotContain(5544, d.Kokler);
        Assert.True(d.YaziSayisi > 5000);
    }
}

public class AramaTestleri
{
    private static readonly Arama A = new(new Dizin
    {
        Kokler = [1],
        Konular = { [1] = new Konu(1, "Kur’an-ı kerim", [new(OgeTuru.Yazi, 1, "Zekâtın Önemi"), new(OgeTuru.Yazi, 2, "İmanın şartı"), new(OgeTuru.Yazi, 3, "Önemi olan zekât")]) }
    });

    [Theory]
    [InlineData("zekat onemi", 2)]
    [InlineData("IMANIN SARTI", 1)]
    [InlineData("İMAN", 1)]
    [InlineData("kuranı kerim", 1)]
    [InlineData("kuran", 1)]
    [InlineData("  ", 0)]
    [InlineData("yokki", 0)]
    public void Turkce_farklari_onemsenmez(string sorgu, int adet) => Assert.Equal(adet, A.Bul(sorgu).Count);

    [Fact]
    public void Basta_gecen_once_gelir() => Assert.Equal(1, A.Bul("zekat")[0].Oge.Id);
}

public class DepoTestleri
{
    private sealed class Sahte(Func<HttpResponseMessage> yanit) : HttpMessageHandler
    {
        public int Sayac;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) { Sayac++; return Task.FromResult(yanit()); }
    }

    [Fact]
    public async Task Acilan_yazi_internetsiz_de_okunur()
    {
        var klasor = Directory.CreateTempSubdirectory("di-test").FullName;
        try
        {
            var iyi = new Sahte(() => new(HttpStatusCode.OK) { Content = new StringContent("<h1 class='baslik'>B</h1><div id='content'>metin</div>") });
            Assert.Equal("metin", (await new YaziDeposu(new SiteIstemcisi(iyi), klasor).YaziAl(1)).Metin);

            File.SetLastWriteTimeUtc(Path.Combine(klasor, "1.json"), DateTime.UtcNow.AddDays(-30));
            var kopuk = new Sahte(() => throw new HttpRequestException());
            var depo = new YaziDeposu(new SiteIstemcisi(kopuk), klasor);
            var acilis = depo.YaziAl(1);
            Assert.True(acilis.IsCompletedSuccessfully); // İnternet beklenmez.
            Assert.Equal("metin", (await acilis).Metin);
            await depo.SonTazeleme;
            Assert.Equal(3, kopuk.Sayac);
        }
        finally { Directory.Delete(klasor, true); }
    }

    [Fact]
    public async Task Site_disina_yonlendirme_izlenmez()
    {
        var s = new Sahte(() => new(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://www.youtube.com/watch?v=1") } });
        await Assert.ThrowsAsync<DisAdresException>(() => new SiteIstemcisi(s).SayfaAl("detay.asp?Aid=1"));
        Assert.Equal(1, s.Sayac);
    }

    [Fact]
    public async Task Olmayan_sayfa_tekrar_denenmez()
    {
        var yok = new Sahte(() => new(HttpStatusCode.NotFound));
        await Assert.ThrowsAsync<SayfaYokException>(() => new SiteIstemcisi(yok).SayfaAl("detay.asp?Aid=1"));
        Assert.Equal(1, yok.Sayac);
    }
}

public class IcerikTestleri : IDisposable
{
    private readonly string _klasor = Directory.CreateTempSubdirectory("di-test").FullName;
    public void Dispose() => Directory.Delete(_klasor, true);

    private sealed class Site : HttpMessageHandler
    {
        public readonly List<string> Istekler = [];
        public bool Kopuk, HepsiHatali;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
        {
            lock (Istekler) Istekler.Add(r.RequestUri!.Query);
            if (Kopuk) throw new HttpRequestException();
            var no = r.RequestUri!.Query.Split('=')[1];
            if (no == "500" || HepsiHatali) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
            return Task.FromResult(no == "404" ? new HttpResponseMessage(HttpStatusCode.NotFound) : new(HttpStatusCode.OK)
            { Content = new StringContent($"<h1 class='baslik'>Yazı {no}</h1><div id='content'>{(no == "1" ? "Malın zekâtı kırkta birdir" : "Birdirbir oyunu ve zekâtı")}</div>") });
        }
    }

    [Fact]
    public async Task Toplu_indirme_eksikleri_tamamlar_ve_icerik_aranir()
    {
        var site = new Site();
        var depo = new YaziDeposu(new SiteIstemcisi(site), _klasor);
        Assert.Equal((2, 1), await depo.TumunuIndir([1, 2, 404], null, 0));
        site.Istekler.Clear();
        await depo.TumunuIndir([1, 2], null, 0);
        Assert.Empty(site.Istekler);

        var arama = new IcerikArama(depo);
        Assert.Equal([1], arama.Bul("KIRKTA zekati").Bulunan.Select(o => o.Id));
        Assert.Equal((2, 2), (arama.Bul("zekat").Bulunan.Count, arama.Bul("zekat").Taranan));
        Assert.Empty(arama.Bul("katı").Bulunan); // Kelime ortasından eşleşmez.
        Assert.Empty(arama.Bul(" ").Bulunan);

        var yabanci = Path.Combine(_klasor, "notlarim.json");
        File.WriteAllText(yabanci, "x");
        Assert.Equal(2, depo.KayitlilariSil());
        Assert.True(File.Exists(yabanci));
        Assert.Equal(0, arama.Bul("zekat").Taranan);
    }

    [Fact]
    public async Task Sitede_hata_veren_tek_yazi_toplu_indirmeyi_durdurmaz()
    {
        var depo = new YaziDeposu(new SiteIstemcisi(new Site(), 1), _klasor);
        Assert.Equal((2, 1), await depo.TumunuIndir([1, 500, 2], null, 0));
        await Assert.ThrowsAsync<HttpRequestException>(() => new YaziDeposu(new SiteIstemcisi(new Site { HepsiHatali = true }, 1), _klasor)
            .TumunuIndir(Enumerable.Range(10, 40), null, 0));
    }

    [Fact]
    public async Task Toplu_indirme_baglanti_kopunca_durur() => await Assert.ThrowsAsync<HttpRequestException>(() =>
        new YaziDeposu(new SiteIstemcisi(new Site { Kopuk = true }, 1), _klasor).TumunuIndir([1], null, 0));

    [Theory]
    [InlineData("Kur’an-ı kerim ve ZEKÂT. Zekât.", "zekat", new[] { 18, 25 })]
    [InlineData("a - İman şartı", "iman sarti", new[] { 4 })]
    [InlineData("şart ve iman", "iman sart", new[] { 0, 8 })]
    [InlineData("abc", "x", new int[0])]
    public void Eslesme_asil_metindeki_yeri_verir(string metin, string sorgu, int[] yerler) => Assert.Equal(yerler, Sade.Yerler(metin, sorgu));

    [Fact]
    public void Kullanici_bilgisi_saklanir_ve_gecmis_sinirlidir()
    {
        var dosya = Path.Combine(_klasor, "kullanici.json");
        var k = new Kullanici { YaziBoyutu = 24 };
        for (int i = 0; i < 150; i++) k.Okundu(i, "b", i);
        k.Okundu(120, "b", 7);
        Assert.True(k.SikDegistir(5, "Beş"));
        Assert.True(k.Kaydet(dosya));
        var y = Kullanici.Yukle(dosya);
        Assert.Equal((Kullanici.EnCokGecmis, 120, 7), (y.Gecmis.Count, y.Gecmis[0].Id, y.KalinanYer(120)));
        Assert.True(y.SikMi(5));
        Assert.Equal(24, y.YaziBoyutu);
        Assert.False(y.SikDegistir(5, "Beş"));
    }

    [Fact]
    public void Bozuk_kullanici_dosyasi_silinmez()
    {
        var dosya = Path.Combine(_klasor, "kullanici.json");
        File.WriteAllText(dosya, "{bozuk");
        Assert.Empty(Kullanici.Yukle(dosya).Gecmis);
        Assert.Equal("{bozuk", File.ReadAllText(dosya + ".bozuk"));

        var k = new Kullanici();
        k.SikDegistir(5, "Beş");
        k.Kaydet(dosya);
        Kullanici.Yukle(dosya);
        File.WriteAllText(dosya, ""); // Elektrik kesilince boş kalan dosya.
        Assert.True(Kullanici.Yukle(dosya).SikMi(5));
    }

    [Fact]
    public void Okunamayan_kullanici_dosyasi_bos_sayilmaz()
    {
        var dosya = Path.Combine(_klasor, "kullanici.json");
        new Kullanici().Kaydet(dosya);
        using var tutan = File.Open(dosya, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Throws<IOException>(() => Kullanici.Yukle(dosya));
    }
}

public class AyarTestleri : IDisposable
{
    private readonly string _dosya = Path.GetTempFileName();
    public void Dispose() { foreach (var ek in new[] { "", ".bozuk", ".yedek" }) File.Delete(_dosya + ek); }

    private static readonly Dictionary<string, string[]> V = new() { ["Ara"] = ["Ctrl+F"], ["Oynat"] = ["F8"], ["Buyut"] = ["Ctrl+Add", "Ctrl+OemPlus"] };

    [Fact]
    public void Kullanicinin_kisayolu_onceliklidir_ve_cakisma_olmaz()
    {
        var g = KisayolCozucu.Coz(V, new Dictionary<string, string> { ["Oynat"] = "Ctrl+F", ["Buyut"] = "", ["Eski"] = "F2" });
        Assert.Equal(["Ctrl+F"], g["Oynat"]);
        Assert.Empty(g["Ara"]);
        Assert.Empty(g["Buyut"]);
        Assert.Equal(3, g.Count);
        Assert.Equal("Oynat", KisayolCozucu.Kullanan(g, "Ctrl+F"));
        Assert.Equal(V["Buyut"], KisayolCozucu.Coz(V, new Dictionary<string, string>())["Buyut"]);
    }

    [Fact]
    public void Eski_surumun_dosyasi_varsayilan_ayarlarla_acilir()
    {
        File.WriteAllText(_dosya, """{"SikKullanilanlar":[],"Gecmis":[],"YaziBoyutu":18,"SesDuzeyi":0.5}""");
        var k = Kullanici.Yukle(_dosya);
        Assert.True(k is { SesHaberi: true, KonuSayisiHaberi: true, SonrakineGec: true, AtlamaSuresi: 10, AcilistaDevam: false, Tema: Tema.Sistem });
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("merhaba")]
    [InlineData("""{"SikKullanilanlar":null,"Gecmis":[]}""")]
    public void Yedek_olmayan_dosya_kabul_edilmez(string icerik)
    {
        File.WriteAllText(_dosya, icerik);
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => Kullanici.YedektenOku(_dosya));
    }

    [Fact]
    public void Yedek_kisayollarla_birlikte_geri_gelir()
    {
        var k = new Kullanici { Tema = Tema.Koyu, Kisayollar = { ["Oynat"] = "Ctrl+Shift+P" } };
        k.SikDegistir(4, "Dört");
        k.Kaydet(_dosya);
        var y = Kullanici.YedektenOku(_dosya);
        Assert.Equal((Tema.Koyu, "Ctrl+Shift+P", true), (y.Tema, y.Kisayollar["Oynat"], y.SikMi(4)));
    }
}

public class YerImiTestleri
{
    private const string Metin = "Başlık\nBirinci paragraf burada.\nİkinci paragraf orada.";

    [Fact]
    public void Kelimenin_basina_alinir_ve_satiri_alintilar()
    {
        var y = YerImi.Yap(1, "Başlık", Metin, Metin.IndexOf("ragraf", StringComparison.Ordinal), " not ");
        Assert.Equal((Metin.IndexOf("paragraf", StringComparison.Ordinal), "paragraf burada.", "not"), (y.Konum, y.Alinti, y.Not));
    }

    [Fact]
    public void Satir_ve_metin_sonunda_bos_kalmaz()
    {
        Assert.Equal("burada.", YerImi.Yap(1, "", Metin, Metin.IndexOf("\nİkinci", StringComparison.Ordinal)).Alinti);
        Assert.Equal("orada.", YerImi.Yap(1, "", Metin, Metin.Length).Alinti);
        Assert.Equal(0, YerImi.Yap(1, "", "", 5).Konum);
    }

    [Fact]
    public void Yazi_degisirse_yeri_yeniden_bulunur()
    {
        var y = YerImi.Yap(1, "", Metin, Metin.IndexOf("İkinci", StringComparison.Ordinal));
        var yeni = "Başlık\nEklenen satır.\n" + Metin[7..];
        Assert.Equal(yeni.IndexOf("İkinci", StringComparison.Ordinal), y.Yer(yeni));
        Assert.Equal(3, y.Yer("abc"));
    }
}

public class YeniYaziTestleri : IDisposable
{
    private readonly string _dosya = Path.GetTempFileName();
    public void Dispose() => File.Delete(_dosya);

    private static Oge Y(int id) => new(OgeTuru.Yazi, id, $"Yazı {id}");
    private static Dizin D(params int[] nolar) => new() { Kokler = [1], Konular = { [1] = new(1, "K", nolar.Select(Y).ToList()) } };

    [Fact]
    public void Son_guncellenenler_ana_sayfadan_okunur() => Assert.Equal([new Oge(OgeTuru.Yazi, 3, "Üç")], Ayristirici.SonGuncellenenler(
        "<a href='detay.asp?Aid=9'>başka</a><a class='son-eklenen' href='detay.asp?Aid=3'> Üç </a><a class='son-eklenen' href='detay.asp?Aid=3'>Üç</a>"));

    [Fact]
    public void Ilk_denetimde_haber_verilmez_sonra_yalniz_yeniler_sayilir()
    {
        var y = new YeniYazilar(_dosya);
        Assert.Equal(0, y.Ekle([Y(1), Y(2)], DateTime.UtcNow));
        Assert.Equal(1, new YeniYazilar(_dosya).Ekle([Y(3), Y(1)], DateTime.UtcNow));
        Assert.Equal([3, 1, 2], new YeniYazilar(_dosya).Liste.Select(x => x.Id));
    }

    [Fact]
    public void Dizin_farki_yalniz_yeni_yazilardir() => Assert.Equal([3], YeniYazilar.Fark(D(1, 2), D(2, 3)).Select(o => o.Id));

    [Fact]
    public void Gunun_yazisi_gun_boyunca_ayni_ve_okunmamistir()
    {
        var d = D(Enumerable.Range(1, 500).ToArray());
        var gun = new DateOnly(2026, 12, 27);
        var ilk = YeniYazilar.GununYazisi(d, gun, new HashSet<int>())!;
        Assert.Equal(ilk, YeniYazilar.GununYazisi(d, gun, new HashSet<int> { 1000 }));
        Assert.NotEqual(ilk, YeniYazilar.GununYazisi(d, gun, new HashSet<int> { ilk.Id }));
        Assert.True(Enumerable.Range(0, 30).Select(i => YeniYazilar.GununYazisi(d, gun.AddDays(i), new HashSet<int>())!.Id).Distinct().Count() > 20);
        Assert.Null(YeniYazilar.GununYazisi(new Dizin(), gun, new HashSet<int>()));
    }
}

public class SesTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_klasor)) Directory.Delete(_klasor, true); }

    private sealed class Sunucu(Func<Uri, HttpResponseMessage> yanit) : HttpMessageHandler
    {
        public List<Uri> Istekler { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage i, CancellationToken c)
        { lock (Istekler) Istekler.Add(i.RequestUri!); return Task.FromResult(yanit(i.RequestUri!)); }
    }

    private static Baglanti Ses(string ad) => new(BaglantiTuru.Ses, ad, $"https://dinimizislam.com/{ad}.mp3");

    private string Kitap => Path.Combine(_klasor, "secilen", "Kitap");

    [Fact]
    public async Task Ses_secilen_yere_iner_ve_uygulama_yerini_hatirlar()
    {
        var s = new Sunucu(_ => Dosya([1, 2, 3]));
        var depo = Path.Combine(_klasor, "depo");
        Directory.CreateDirectory(Kitap);
        File.WriteAllText(Path.Combine(Kitap, "01 a.mp3"), "kullanıcının dosyası");
        var d = new SesDeposu(new SiteIstemcisi(s), depo);
        await d.Indir(7, [Ses("a"), Ses("b")], Kitap, null, default);
        Assert.Equal(["01 a (2).mp3", "01 a.mp3", "02 b.mp3"], Directory.GetFiles(Kitap).Select(Path.GetFileName).Order(StringComparer.Ordinal));

        d = new SesDeposu(new SiteIstemcisi(s), depo);
        Assert.Equal(Path.Combine(Kitap, "02 b.mp3"), d.Yerel(7, Ses("b")));
        // Başka yere indirmek internet istemez, ikisi de durur.
        var tek = Path.Combine(_klasor, "secilen", "benim adım.mp3");
        await d.Indir(7, Ses("b"), tek, null, default);
        Assert.Equal((2, tek), (s.Istekler.Count, d.Yerel(7, Ses("b"))));
        // Taşınan dosya yok sayılır, öteki kopya çalar.
        File.Move(tek, tek + ".bak");
        Assert.Equal(Path.Combine(Kitap, "02 b.mp3"), d.Yerel(7, Ses("b")));

        Assert.Equal((2, 0), d.Sil());
        Assert.Equal(["01 a.mp3"], Directory.GetFiles(Kitap).Select(Path.GetFileName));
        Assert.Empty(new SesDeposu(new SiteIstemcisi(s), depo).Yazilar());
    }

    [Fact]
    public async Task Eski_surumun_indirdigi_ses_calar_ve_secilen_yere_tasinir()
    {
        var s = new Sunucu(_ => Dosya([9]));
        var eski = Path.Combine(_klasor, "7", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Ses("a").Adres)))[..24] + ".mp3");
        Directory.CreateDirectory(Path.GetDirectoryName(eski)!);
        File.WriteAllBytes(eski, [1, 2]);
        var d = new SesDeposu(new SiteIstemcisi(s), _klasor);
        Assert.Equal(eski, d.Yerel(7, Ses("a")));
        Assert.Equal([7], d.Yazilar());
        await d.Indir(7, [Ses("a"), Ses("b")], Kitap, null, default);
        Assert.Equal([1, 2], File.ReadAllBytes(Path.Combine(Kitap, "01 a.mp3")));
        Assert.False(Directory.Exists(Path.GetDirectoryName(eski)));
        Assert.Single(s.Istekler);
        Assert.Equal((2, 0), d.Sil(7));
        Assert.False(Directory.Exists(Kitap));
    }

    [Theory]
    [InlineData("3. Önsöz", 3, 182, "003 Önsöz.mp3")]
    [InlineData("10. Bölüm", 3, 12, "03 10. Bölüm.mp3")]
    [InlineData("Namaz nedir? \"Farz\" mı / sünnet mi...", 1, 1, "Namaz nedir 'Farz' mı sünnet mi.mp3")]
    [InlineData("con", 1, 1, "_con.mp3")]
    [InlineData("???", 1, 1, "Ses.mp3")]
    public void Bolum_adi_gecerli_dosya_adi_olur(string baslik, int sira, int toplam, string beklenen) =>
        Assert.Equal(beklenen, SesDeposu.BolumDosyasi(baslik, sira, toplam));

    private static HttpResponseMessage Dosya(byte[] b, string tur = "audio/mpeg", long? boy = null)
    {
        var icerik = new StreamContent(new MemoryStream(b));
        icerik.Headers.ContentType = new(tur);
        icerik.Headers.ContentLength = boy ?? b.Length;
        return new(HttpStatusCode.OK) { Content = icerik };
    }

    [Fact]
    public async Task Ses_iner_ikinci_kez_istenmez_ve_silinir()
    {
        var s = new Sunucu(_ => Dosya([1, 2, 3]));
        var d = new SesDeposu(new SiteIstemcisi(s), _klasor);
        await d.Indir(7, [Ses("a"), Ses("b")], Kitap, null, default);
        await d.Indir(7, [Ses("a"), Ses("b")], Kitap, null, default);
        Assert.Equal(2, s.Istekler.Count);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(d.Yerel(7, Ses("a"))!));
        Assert.Null(d.Yerel(8, Ses("a")));
        Assert.Equal([7], d.Yazilar());
        Assert.Equal((2, 6L), d.Bilgi());
        Assert.Equal((2, 0), d.Sil(7));
        Assert.Empty(d.Yazilar());
    }

    [Theory]
    [InlineData("audio/mpeg", 10L)]
    [InlineData("text/html", null)]
    public async Task Eksik_ya_da_ses_olmayan_dosya_saklanmaz(string tur, long? boy)
    {
        var d = new SesDeposu(new SiteIstemcisi(new Sunucu(_ => Dosya([1, 2, 3], tur, boy)), 1), _klasor);
        await Assert.ThrowsAnyAsync<Exception>(() => d.Indir(7, [Ses("a")], Kitap, null, default));
        Assert.Empty(d.Yazilar());
        if (Directory.Exists(_klasor)) Assert.Empty(Directory.GetFiles(_klasor, "*", SearchOption.AllDirectories));
    }

    /// <summary>Birkaç bayttan sonra kopan bağlantı.</summary>
    private sealed class Kopan : MemoryStream
    {
        private int _n;
        public override ValueTask<int> ReadAsync(Memory<byte> b, CancellationToken c = default)
        {
            if (_n++ > 0) throw new IOException("koptu");
            b.Span[0] = 1;
            return new(1);
        }
    }

    [Fact]
    public async Task Indirirken_kopan_baglanti_yeniden_denenir()
    {
        int n = 0;
        HttpResponseMessage Kopuk() { var c = new StreamContent(new Kopan()); c.Headers.ContentType = new("audio/mpeg"); c.Headers.ContentLength = 3; return new(HttpStatusCode.OK) { Content = c }; }
        var d = new SesDeposu(new SiteIstemcisi(new Sunucu(_ => ++n < 3 ? Kopuk() : Dosya([1, 2, 3])), 1), _klasor);
        await d.Indir(7, [Ses("a")], Kitap, null, default);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(d.Yerel(7, Ses("a"))!));
        d = new SesDeposu(new SiteIstemcisi(new Sunucu(_ => Kopuk()), 1), _klasor);
        await Assert.ThrowsAsync<HttpRequestException>(() => d.Indir(7, [Ses("b")], Kitap, null, default));
        Assert.Single(Directory.GetFiles(Kitap));
    }

    [Fact]
    public async Task Dosyanin_sitede_olmadigi_ile_ulasilamadigi_ayrilir()
    {
        Assert.True(await new SiteIstemcisi(new Sunucu(_ => new(HttpStatusCode.NotFound))).DosyaYok(Ses("a").Adres));
        Assert.False(await new SiteIstemcisi(new Sunucu(_ => throw new HttpRequestException())).DosyaYok(Ses("a").Adres));
        Assert.False(await new SiteIstemcisi(new Sunucu(_ => Dosya([1]))).DosyaYok(Ses("a").Adres));
    }

    [Fact]
    public async Task Yonlenen_satirin_hedefi_bulunur_ve_dis_siteye_baglanilmaz()
    {
        var s = new Sunucu(u => new(HttpStatusCode.Redirect) { Headers = { Location = new Uri(u.Query.Contains("v=yt")
            ? "https://www.youtube.com/watch?v=q8SBUb5H5-g" : "https://dinimizislam.com/detay.asp?Aid=3574") } });
        var site = new SiteIstemcisi(s);
        Assert.Equal((OgeTuru.Yazi, 3574), Ayristirici.YerelSayfa(await site.HedefBul("detay.asp?id=454&v=out")));
        Assert.Equal("q8SBUb5H5-g", Ayristirici.Video(await site.HedefBul("detay.asp?id=1&v=yt"))!.Value.Kod);
        Assert.Equal(2, s.Istekler.Count);
    }

    [Fact]
    public void Seste_kalinan_yer_saklanir()
    {
        var k = new Kullanici();
        List<Baglanti> l = [Ses("a"), Ses("b"), Ses("c")];
        Assert.Equal(0, k.KalinanSes(l));
        k.SesYeriYaz(l[1].Adres, 65.04, 100);
        k.SesYeriYaz(l[2].Adres, 3, 100);
        Assert.Equal((1, 65.0), (k.KalinanSes(l), k.SesinYeri(l[1].Adres)));
        k.SesYeriYaz(l[1].Adres, 98, 100);
        Assert.Empty(k.SesYerleri);
    }
}

public class OynaticiTestleri
{
    private sealed class Motor : Arayuz.ISesMotoru
    {
        public event Action? Bitti;
        public event Action<string, bool>? Hata;
        public string? Adres;
        public bool Caliyor { get; private set; }
        public TimeSpan Konum { get; set; }
        public TimeSpan Toplam => TimeSpan.FromMinutes(10);
        public double Duzey { get; set; }
        public void Ac(Baglanti b, TimeSpan baslangic) => (Adres, Konum, Caliyor) = (b.Adres, baslangic, true);
        public void Oynat() => Caliyor = true;
        public void Duraklat() => Caliyor = false;
        public void Kapat() => (Adres, Konum, Caliyor) = (null, TimeSpan.Zero, false);
        public void Bit() { Konum = Toplam; Bitti?.Invoke(); }
        public void Kop(bool yok = false) => Hata?.Invoke("koptu", yok);
    }

    private readonly Motor _m = new(), _v = new();
    private readonly Kullanici _k = new();
    private readonly List<string> _haber = [];
    private readonly Arayuz.SesOynatici _o;
    private static readonly List<Baglanti> L = [new(BaglantiTuru.Ses, "A", "https://x/a.mp3"), new(BaglantiTuru.Video, "B", "https://x/b")];

    public OynaticiTestleri() => _o = new(_m, _v, 0, _haber.Add, () => _k, (id, b) => id == 9 && b.Metin == "A" ? @"C:\s\a.mp3" : null);

    [Fact]
    public void Bolum_bitince_sonrakine_gecer_ve_biten_ses_saklanmaz()
    {
        _o.Cal(1, L, 0);
        _m.Bit();
        Assert.Equal((null, "https://x/b"), (_m.Adres, _v.Adres));
        _v.Bit();
        Assert.False(_o.Yuklu);
        Assert.Empty(_k.SesYerleri);
        Assert.Equal("Ses bitti.", _haber[^1]);
    }

    [Fact]
    public void Durdurulan_ve_degistirilen_ses_kaldigi_yerden_surer()
    {
        _o.Cal(1, L, 0);
        _m.Konum = TimeSpan.FromSeconds(90);
        _o.BolumDegistir(1);
        _v.Konum = TimeSpan.FromSeconds(40);
        _o.Durdur();
        Assert.Equal(1, _k.KalinanSes(L));
        _o.Cal(1, L, 0);
        Assert.Equal(90, _m.Konum.TotalSeconds);
        _o.BasaAl();
        Assert.Equal(0, _m.Konum.TotalSeconds);
        Assert.Equal(0, _k.SesinYeri(L[0].Adres));
    }

    [Fact]
    public void Baglanti_kopunca_kalinan_yer_kaybolmaz()
    {
        _o.Cal(1, L, 0);
        _m.Konum = TimeSpan.FromSeconds(90);
        _m.Kop();
        Assert.Equal(90, _k.SesinYeri(L[0].Adres));
    }

    [Fact]
    public void Sitede_olmayan_bolum_gidilen_yonde_atlanir()
    {
        List<Baglanti> l = [new(BaglantiTuru.Ses, "1", "https://x/1.mp3"), new(BaglantiTuru.Ses, "2", "https://x/2.mp3"), new(BaglantiTuru.Ses, "3", "https://x/3.mp3")];
        _o.Cal(1, l, 0);
        _m.Bit();
        _m.Kop(true);
        Assert.Equal(("https://x/3.mp3", "2: bu ses sitede yok, atlandı. Çalıyor: 3, 3 / 3"), (_m.Adres, _haber[^1]));
        _o.BolumDegistir(-1);
        _m.Kop(true);
        Assert.Equal("https://x/1.mp3", _m.Adres);
        Assert.Equal(0, _k.KalinanSes(l));
        _o.Cal(1, l, 2);
        _m.Kop(true);
        Assert.Equal((false, "3: bu ses sitede yok."), (_o.Yuklu, _haber[^1]));
    }

    [Fact]
    public void Uyku_bu_bolum_bitince_sessizce_durur_ve_bir_kerelik_olur()
    {
        _o.Cal(1, L, 0);
        _o.BolumSonundaDur = true;
        int n = _haber.Count;
        _m.Bit();
        Assert.Equal((false, false, n), (_o.Yuklu, _o.BolumSonundaDur, _haber.Count));
    }

    [Fact]
    public void Uyku_suresi_dolunca_sessizce_duraklar()
    {
        Assert.False(_o.SessizDuraklat());
        _o.Cal(1, L, 0);
        _m.Konum = TimeSpan.FromSeconds(90);
        int n = _haber.Count;
        Assert.True(_o.SessizDuraklat());
        Assert.Equal((false, 90.0, n), (_o.Caliyor, _k.SesinYeri(L[0].Adres), _haber.Count));
    }

    [Fact]
    public void Art_arda_calarken_son_bolumden_sonra_siradaki_istenir()
    {
        var yonler = new List<int>();
        _o.SiraDisi = y => { yonler.Add(y); return true; };
        (_o.SonrakineGec, _o.Surekli) = (false, true);
        _o.Cal(1, L, 0, "Yazı");
        Assert.Equal("Çalıyor: Yazı, A, 1 / 2", _haber[^1]);
        _o.BolumDegistir(-1);
        _m.Bit();
        Assert.True(_o.Yuklu);
        _v.Bit();
        Assert.Equal([-1, 1], yonler);
        Assert.DoesNotContain("Ses bitti.", _haber);
        _o.Cal(1, L, 1);
        _o.BolumSonundaDur = true;
        _v.Bit();
        Assert.Equal(2, yonler.Count);
    }

    private static List<Baglanti> Uzun(int n) => [.. Enumerable.Range(1, n).Select(i => new Baglanti(BaglantiTuru.Ses, $"{i}", $"https://x/{i}.mp3"))];

    [Fact]
    public void Gecen_ve_kalan_sure_soylenir()
    {
        _o.Cal(1, L, 0);
        _m.Konum = TimeSpan.FromSeconds(136.4);
        _o.GecenKalan();
        Assert.Equal("Geçen 2 dakika 16 saniye, kalan 7 dakika 44 saniye.", _haber[^1]);
    }

    [Fact]
    public void Kapatilan_haberler_soylenmez_hata_soylenir()
    {
        var sessiz = new List<string>();
        _o.Sessiz = sessiz.Add;
        (_k.DuraklatHaberi, _k.SesBittiHaberi) = (false, false);
        _o.Cal(1, Uzun(1), 0);
        int n = _haber.Count;
        _o.OynatDuraklat();
        _o.OynatDuraklat();
        _m.Bit();
        Assert.Equal(n, _haber.Count);
        Assert.Equal(["Duraklatıldı.", "Devam ediyor.", "Ses bitti."], sessiz);
        _o.Cal(1, Uzun(1), 0);
        _m.Kop();
        Assert.Equal("koptu", _haber[^1]);
    }

    [Fact]
    public void Eski_ayar_dosyasinda_yeni_bildirimler_acik_gelir()
    {
        var dosya = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(dosya, """{"SesHaberi":false}""");
            var k = Kullanici.Yukle(dosya);
            Assert.False(k.SesHaberi);
            Assert.True(k is { YerImiHaberi: true, BolumHaberi: true, IpucuHaberi: true, KisayolHaberi: true });
            k.IpucuHaberi = false;
            k.Kaydet(dosya);
            Assert.False(Kullanici.Yukle(dosya).IpucuHaberi);
        }
        finally { File.Delete(dosya); }
    }

    [Fact]
    public void Ilk_ve_son_bolume_gidilir()
    {
        _o.Cal(1, Uzun(5), 2);
        _o.UcaGit(true);
        Assert.Equal("https://x/5.mp3", _o.Adres);
        _o.UcaGit(true);
        Assert.Equal("Son bölümdesiniz.", _haber[^1]);
        _m.Kop(true); // Sondaki sitede yoksa bir öncekine gelir.
        Assert.Equal("https://x/4.mp3", _o.Adres);
        _o.UcaGit(false);
        Assert.Equal("https://x/1.mp3", _o.Adres);
    }

    [Fact]
    public void Tekrarlama_listeyi_basa_dondurur_tek_sesi_haber_vermeden_yineler()
    {
        _o.Tekrarla = true;
        _o.Cal(1, Uzun(2), 1);
        _m.Bit();
        Assert.Equal("https://x/1.mp3", _o.Adres);
        _o.BolumDegistir(-1);
        Assert.Equal("https://x/2.mp3", _o.Adres);
        _o.Cal(1, Uzun(1), 0);
        int n = _haber.Count;
        _m.Bit();
        Assert.Equal((true, 0.0, n), (_o.Caliyor, _m.Konum.TotalSeconds, _haber.Count));
        _o.SonrakineGec = false;
        _o.Cal(1, Uzun(3), 1);
        _m.Bit();
        Assert.Equal("https://x/2.mp3", _o.Adres);
    }

    [Fact]
    public void Tekrarlarken_hepsi_olu_sesler_sonsuza_kadar_denenmez()
    {
        _o.Tekrarla = true;
        _o.Cal(1, Uzun(3), 0);
        _m.Bit();
        for (int i = 0; i < 20 && _o.Yuklu; i++) _m.Kop(true);
        Assert.False(_o.Yuklu);
    }

    [Fact]
    public void Karisik_calmada_her_bolum_bir_kez_calar_ve_geri_donulur()
    {
        _o.Karisik = true;
        _o.Cal(1, Uzun(20), 7);
        var calan = new List<string> { _o.Adres! };
        for (int i = 0; i < 19; i++) { _m.Bit(); calan.Add(_o.Adres!); }
        Assert.Equal(("https://x/8.mp3", 20), (calan[0], calan.Distinct().Count()));
        Assert.NotEqual(Enumerable.Range(1, 20).Select(i => $"https://x/{i}.mp3"), calan);
        _o.BolumDegistir(-1);
        Assert.Equal(calan[^2], _o.Adres);
        _o.Karisik = false;
        int simdi = int.Parse(calan[^2][10..^4]);
        _o.BolumDegistir(simdi < 20 ? 1 : -1);
        Assert.Equal($"https://x/{(simdi < 20 ? simdi + 1 : 19)}.mp3", _o.Adres);
    }

    [Fact]
    public void Karisik_ve_tekrar_yeni_tura_az_once_bitenle_baslamaz()
    {
        (_o.Karisik, _o.Tekrarla) = (true, true);
        _o.Cal(1, Uzun(3), 0);
        for (int i = 0; i < 60; i++) { var once = _o.Adres; _m.Bit(); Assert.NotEqual(once, _o.Adres); }
    }

    [Fact]
    public void Bolum_haberi_kisa_ve_satirda_okunacak_bicimiyle_gelir()
    {
        (string Uzun, string Kisa, string Satirda) h = default;
        _o.BolumHaberi = (u, k, s) => h = (u, k, s);
        _o.Cal(1, Uzun(3), 0, "Kitap");
        Assert.Equal(("Çalıyor: Kitap, 1, 1 / 3", "Çalıyor: Kitap, 1, 1 / 3", ""), h);
        _k.SesYeriYaz("https://x/2.mp3", 80, 600);
        _m.Bit();
        Assert.Equal(("Çalıyor: Kitap, 2, 2 / 3, kaldığı yerden, 1 dakika 20 saniye", "2, 2 / 3, kaldığı yerden, 1 dakika 20 saniye", "kaldığı yerden, 1 dakika 20 saniye"), h);
    }

    [Fact]
    public void Indirilmis_ses_dosyadan_calar()
    {
        _o.Cal(9, L, 0);
        Assert.StartsWith("file:///", _m.Adres);
    }
}

public class VideoArsiviTestleri
{
    private static Dizin Kur()
    {
        var d = new DizinServisi(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json")).Yukle();
        VideoArsivi.Ekle(d, new DateOnly(2026, 12, 26));
        return d;
    }

    private static Konu Alt(Dizin d, Konu k, string ad) => d.Konular[k.Ogeler.Single(o => o.Baslik == ad).Id];

    [Fact]
    public void Videolar_program_yil_ay_ve_gunle_gezilir()
    {
        var d = Kur();
        Assert.Equal(VideoArsivi.Kok, d.Kokler[^1]);
        var ana = d.Konular[VideoArsivi.Kok];
        Assert.Equal(["Huzura Doğru", "İslam ve Toplum", "Gönül Pınarı"], ana.Ogeler.Take(3).Select(o => o.Baslik));
        var hd = Alt(d, ana, "Huzura Doğru");
        Assert.Equal(46, Alt(d, hd, "Konularına göre seçme sohbetler").Ogeler.Count);
        Assert.Equal(11, hd.Ogeler.Count - 1);
        var gun = Alt(d, Alt(d, hd, "2026"), "Aralık 2026").Ogeler;
        Assert.Equal((26, "26 Aralık 2026 Cumartesi", "https://arsiv.tgrt-fm.com.tr/yayinarsivihd.asp?b=2&d=26.12.2026", true), (gun.Count, gun[0].Baslik, gun[0].Adres, gun[0].Video));
        Assert.Equal("24 Aralık 2026 Perşembe", Alt(d, Alt(d, Alt(d, ana, "Gönül Pınarı"), "2026"), "Aralık 2026").Ogeler[0].Baslik);
        Assert.All(d.Konular.Values.SelectMany(k => k.Ogeler).Where(o => o.Tur == OgeTuru.Konu), o => Assert.True(d.Konular.ContainsKey(o.Id)));
    }

    [Fact]
    public void Yeniden_eklemek_cogaltmaz()
    {
        var d = Kur();
        int n = d.Konular.Count, k = d.Kokler.Count, s = d.Konular[-2].Ogeler.Count;
        VideoArsivi.Ekle(d, new DateOnly(2026, 12, 26));
        Assert.Equal((n, k, s), (d.Konular.Count, d.Kokler.Count, d.Konular[-2].Ogeler.Count));
    }

    [Fact]
    public void Aramada_programlar_ve_secmeler_cikar_gunler_cikmaz()
    {
        var a = new Arama(Kur());
        var l = a.Bul("huzura doğru");
        Assert.Equal((OgeTuru.Konu, "Huzura Doğru"), (l[0].Oge.Tur, l[0].Oge.Baslik));
        Assert.True(l.Count(x => x.Oge.Video) >= 46);
        Assert.DoesNotContain(a.Bul("aralık 2026"), x => VideoArsivi.ArsivMi(x.Oge.Adres));
    }

    private static string Sayfa(string baslik) => $"""<div class="playitem">Tarih <span>{baslik}</span></div><div class="video-container"><iframe src="https://www.youtube.com/embed/GPclaDz593g?rel=0"></iframe></div>""";

    [Fact]
    public void Arsiv_sayfasindan_dogru_gunun_videosu_alinir()
    {
        const string a = "https://arsiv.tgrt-fm.com.tr/yayinarsivigp.asp?d=10.03.2022";
        Assert.Equal("Gönül Pınarı Bildiği İle, 10 Mart 2022", VideoArsivi.Video(Sayfa("Gönül Pınarı  Bildiği İle (10.03.2022)"), a)!.Metin);
        Assert.Equal("İslam ve Toplum 10 Mart 2022", VideoArsivi.Video(Sayfa("İslam ve Toplum 10 Mart 2022 (10.03.2022)"), a)!.Metin);
        Assert.Null(VideoArsivi.Video(Sayfa("Gönül Pınarı (24.12.2026)"), a));
        Assert.Throws<YapiDegismisException>(() => VideoArsivi.Video("<html></html>", a));
    }

    [Theory]
    [InlineData("https://dinimizislam.com/video/huzuradogru.asp", -2)]
    [InlineData("https://dinimizislam.com/video/default.asp?id=1", 4421)]
    [InlineData("https://baska.com/video/huzuradogru.asp", null)]
    public void Sitenin_video_sayfasi_konuya_gider(string adres, int? no) => Assert.Equal(no, VideoArsivi.KonuNo(new Uri(adres)));

    private sealed class Takilan : HttpMessageHandler
    {
        public int Istek;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage i, CancellationToken c)
        {
            if (++Istek == 1) await Task.Delay(Timeout.Infinite, c);
            return new(HttpStatusCode.OK) { Content = new StringContent("tamam") };
        }
    }

    [Fact]
    public async Task Takilan_istek_kisa_surede_yeniden_denenir()
    {
        var t = new Takilan();
        Assert.Equal("tamam", await new SiteIstemcisi(t).SayfaAl("x", TimeSpan.FromMilliseconds(100), default));
        Assert.Equal(2, t.Istek);
    }
}

public class SualVeListeTestleri
{
    [Fact]
    public void Sualler_yalnizca_satir_basinda_bulunur()
    {
        const string m = "Başlık\nSual: Bir mi?\nCEVAP\nBu Sual: değil.\n  2- SUAL : İki?\nSualin cevabı\nSoru 3: Üç?";
        Assert.Equal(["Sual: B", "2- SUAL", "Soru 3:"], Sualler.Yerler(m).Select(y => m.Substring(y, 7)));
        Assert.Empty(Sualler.Yerler("Düz yazı"));
    }

    private static Oge Y(int id) => new(OgeTuru.Yazi, id, $"Y{id}");
    private static readonly List<Baglanti> Ses = [new(BaglantiTuru.Ses, "A", "https://x/a.mp3")];

    [Fact]
    public async Task Sira_sessiz_ve_acilamayan_yazilari_atlar()
    {
        var s = new SesSirasi([Y(1), Y(2), Y(3), Y(4), Y(5)], (o, _) => o.Id == 2 ? throw new SayfaYokException("x")
            : Task.FromResult(new SatirSesi(o.Id, o.Id is 3 or 5 ? Ses : [])));
        Assert.False(s.Basladi);
        Assert.Equal(3, (await s.Gec(1, null, default))!.Value.YaziId);
        Assert.Null(await s.Gec(-1, null, default));
        Assert.Equal(5, (await s.Gec(1, null, default))!.Value.YaziId);
        Assert.Null(await s.Gec(1, null, default));
        Assert.Equal(3, (await s.Gec(-1, null, default))!.Value.YaziId);
    }

    [Fact]
    public async Task Karisan_sira_hepsini_bir_kez_verir_ve_asil_sirasina_doner()
    {
        var s = new SesSirasi([.. Enumerable.Range(1, 12).Select(Y)], (o, _) => Task.FromResult(o.Id == 5 ? new SatirSesi(0, [], [Y(50), Y(51)]) : new SatirSesi(o.Id, Ses)));
        Assert.Equal(1, (await s.Gec(1, null, default))!.Value.YaziId);
        s.Karistir(true);
        var l = new List<int> { 1 };
        while (await s.Gec(1, null, default) is { } b) l.Add(b.YaziId);
        Assert.Equal([1, 2, 3, 4, 6, 7, 8, 9, 10, 11, 12, 50, 51], l.Order());
        s.Karistir(false);
        s.Uca(false);
        Assert.Equal(1, (await s.Gec(1, null, default))!.Value.YaziId);
        for (int i = 0; i < 4; i++) await s.Gec(1, null, default);
        Assert.Equal(51, (await s.Gec(1, null, default))!.Value.YaziId);
        s.Uca(true);
        Assert.Equal(12, (await s.Gec(-1, null, default))!.Value.YaziId);
    }

    [Fact]
    public async Task Baska_konuya_yonlenen_satirin_yerine_o_konunun_satirlari_gelir()
    {
        // 9 ve 8 birbirine yönlenen konular; dönüp durmamalı.
        var s = new SesSirasi([Y(9), Y(1)], (o, _) => Task.FromResult(o.Id switch
        {
            9 => new SatirSesi(0, [], [Y(2), Y(8), Y(3)]), 8 => new(0, [], [Y(9), Y(2)]), 2 => new(2, []), _ => new(o.Id, Ses)
        }));
        Assert.Equal(3, (await s.Gec(1, null, default))!.Value.YaziId);
        Assert.Equal(1, (await s.Gec(1, null, default))!.Value.YaziId);
        Assert.Null(await s.Gec(1, null, default));
        Assert.Equal(3, (await s.Gec(-1, null, default))!.Value.YaziId);
        Assert.Null(await s.Gec(-1, null, default));
    }

    [Fact]
    public async Task Baglanti_kopunca_sira_kalanlari_bosuna_denemez()
    {
        int n = 0;
        var s = new SesSirasi([Y(1), Y(2)], (_, _) => { n++; throw new HttpRequestException(); });
        await Assert.ThrowsAsync<HttpRequestException>(() => s.Gec(1, null, default));
        Assert.Equal(1, n);
    }

    [Fact]
    public void Kendi_listeleri_diske_yazilir_ve_ayni_ad_kabul_edilmez()
    {
        var dosya = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var k = new Kullanici();
            var l = new KendiListe { Ad = "İbadet" };
            k.Listeler.Add(l);
            Assert.True(l.Degistir(4, "Dört"));
            Assert.True(l.Degistir(5, "Beş"));
            Assert.False(l.Degistir(4, "Dört"));
            Assert.NotNull(k.ListeAdiSorunu("ibadet", null));
            Assert.NotNull(k.ListeAdiSorunu("", null));
            Assert.Null(k.ListeAdiSorunu("ibadet", l));
            k.Kaydet(dosya);
            var y = Kullanici.Yukle(dosya).Listeler.Single();
            Assert.Equal(("İbadet", 5, "Beş"), (y.Ad, y.Yazilar.Single().Id, y.Yazilar[0].Baslik));
        }
        finally { File.Delete(dosya); }
    }
}

public class GuncellemeTestleri
{
    private sealed class Yanit(HttpStatusCode kod, string? hedef) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage i, CancellationToken c)
        {
            var y = new HttpResponseMessage(kod);
            if (hedef is not null) y.Headers.Location = new Uri(hedef);
            return Task.FromResult(y);
        }
    }

    [Theory]
    [InlineData("/releases/tag/v1.0", "1.0")]
    [InlineData("/releases/tag/v1.2.3", "1.2.3")]
    [InlineData("/releases", null)]
    [InlineData("/releases/tag/deneme", null)]
    public async Task Son_surum_yonlenen_adresten_okunur(string yol, string? surum) =>
        Assert.Equal(surum, await new Guncelleme(new Yanit(HttpStatusCode.Found, Guncelleme.Proje + yol)).SonSurum(default) is { } s ? Guncelleme.Yaz(s) : null);

    [Fact]
    public async Task Yayin_yoksa_bos_sunucu_hatasinda_hata()
    {
        Assert.Null(await new Guncelleme(new Yanit(HttpStatusCode.NotFound, null)).SonSurum(default));
        Assert.Null(await new Guncelleme(new Yanit(HttpStatusCode.Found, "https://baska.com/releases/tag/v9.0")).SonSurum(default));
        await Assert.ThrowsAsync<HttpRequestException>(() => new Guncelleme(new Yanit(HttpStatusCode.BadGateway, null)).SonSurum(default));
    }

    [Fact]
    public void Eksik_haneli_surum_ayni_sayilir() => Assert.Equal(Guncelleme.Uclu(new(1, 0)), Guncelleme.Uclu(new(1, 0, 0, 0)));
}

public sealed class EkBolumTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "di-ek-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_klasor)) Directory.Delete(_klasor, true); }

    private sealed class Site : HttpMessageHandler
    {
        public string? Sayfa;
        public string? Istek;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
        {
            Istek = r.RequestUri!.AbsoluteUri;
            return Sayfa is null ? throw new HttpRequestException() : Task.FromResult(new HttpResponseMessage { Content = new StringContent(Sayfa) });
        }
    }

    [Fact]
    public void Menude_olmayan_sayfalar_dizine_bir_kez_girer()
    {
        var d = new Dizin { Kokler = [6], Konular = { [6] = new(6, "Sünnet", [new(OgeTuru.Yazi, 2723, "Sünnet nedir?"), new(OgeTuru.Yazi, 1, "Son")]) } };
        for (int i = 0; i < 2; i++) EkBolum.Ekle(d, new(2026, 12, 30));
        Assert.Equal([6, EkBolum.Kok], d.Kokler);
        Assert.Equal([2723, 2731, 1], d.Konular[6].Ogeler.Select(o => o.Id));
        Assert.Equal(23, d.Konular[EkBolum.Kaynaklar].Ogeler.Count);
        Assert.Equal(-20261230, d.Konular[EkBolum.Kok].Ogeler[0].Id);
        Assert.All(d.Konular.Values.SelectMany(k => k.Ogeler).Where(o => o.Tur == OgeTuru.Konu), o => Assert.True(d.Konular.ContainsKey(o.Id)));
        // Rastgele seçilen günün yazısı bu sayfalardan biri olmaz.
        for (int i = 0; i < 40; i++) Assert.True(YeniYazilar.GununYazisi(d, new DateOnly(2026, 1, 1).AddDays(i), new HashSet<int>())!.Id > 0);
    }

    [Fact]
    public void Yalniz_resimden_olusan_sayfa_bos_gorunmez()
    {
        var y = Ayristirici.Yazi("<h1 class='baslik'>Vesika</h1><div id='content'><p><img src='Download/Resimler/V1.gif'></p></div>", 3315, "");
        Assert.StartsWith("Bu sayfada yazı yok", y.Metin);
        Assert.Equal("https://dinimizislam.com/Download/Resimler/V1.gif", Assert.Single(y.Baglantilar).Adres);
    }

    [Fact]
    public async Task Kaynak_eserler_sayfasi_okunur()
    {
        var site = new Site { Sayfa = "<table><tr><td class='metin-justify'><B>1 — ABDULAZİZ</B>: Hadis âlimidir.<BR><BR>2 — AHMED</td></tr></table>" };
        var y = await new YaziDeposu(new SiteIstemcisi(site, 1), _klasor).YaziAl(-501);
        Assert.Equal(("Kaynak eserler, A harfi", "1 — ABDULAZİZ: Hadis âlimidir.\n2 — AHMED"), (y.Baslik, y.Metin));
        Assert.EndsWith("/kaynakeserler.asp?id=1", site.Istek);
        Assert.Equal("https://dinimizislam.com/detay.asp?Aid=5", EkBolum.Adres(5));
    }

    [Fact]
    public async Task Gunun_sohbeti_her_seferinde_siteden_alinir_gecmis_gun_kayittan_gelir()
    {
        var bugun = DateOnly.FromDateTime(DateTime.Now);
        var (no, dun) = (EkBolum.SohbetNo(bugun), EkBolum.SohbetNo(bugun.AddDays(-1)));
        var site = new Site { Sayfa = "<div id='konular'><p>İlk hâli</p></div>" };
        var depo = new YaziDeposu(new SiteIstemcisi(site, 1), _klasor);
        Assert.Equal("İlk hâli", (await depo.YaziAl(no)).Metin);
        File.Copy(Path.Combine(_klasor, $"{no}.json"), Path.Combine(_klasor, $"{dun}.json"));
        site.Sayfa = "<div id='konular'><p>Yeni hâli</p></div>";
        Assert.Equal("Yeni hâli", (await depo.YaziAl(no)).Metin);
        Assert.Equal("İlk hâli", (await depo.YaziAl(dun)).Metin);
        await Assert.ThrowsAsync<SayfaYokException>(() => depo.YaziAl(EkBolum.SohbetNo(bugun.AddDays(-9))));
        site.Sayfa = null;
        Assert.Equal("Yeni hâli", (await depo.YaziAl(no)).Metin);
        Assert.Null(EkBolum.SohbetGunu(-501));
        Assert.Null(EkBolum.SohbetGunu(2731));
    }
}

public class DiniGunTestleri
{
    private static readonly Yazi Takvim = new(15512, "2027 yılı dini günler ve geceler", "",
        "Mirac Kandili\n4 Ocak 2027 Pazartesi\n26 Receb 1448\nKurban Bayramı 1. Günü\n16 Mayıs 2027 Pazar\n10 Zilhicce 1448\n"
        + "Kurban Bayramı 2. Günü\n17 Mayıs 2027 Pazartesi\n11 Zilhicce 1448\nHicri Yılbaşı Gecesi\n5 / 6 Haziran 2027 Cumartesi / Pazar\n30 Zilhicce / 1 Muharrem 1448-1449\n"
        + "Aşûre Gecesi\n31 Aralık 2027 / 1 Ocak 2028 Cuma / Cumartesi\n9 / 10 Muharrem 1449\nBilinmeyen gün\n30 Haziran / 1 Temmuz 2027 Çarşamba\n1 Safer 1449\nTerviye günü, Zilhicce'nin 8. günüdür.",
        [new(BaglantiTuru.Yazi, "Mirac Kandili", "a", 2010), new(BaglantiTuru.Yazi, "Kurban Bayramı 1. Günü", "b", 14933), new(BaglantiTuru.Yazi, "Hicri Yılbaşı Gecesi", "c", 2012)]);

    [Fact]
    public void Takvim_gunlere_ayrilir()
    {
        var g = DiniGun.Coz(Takvim);
        Assert.Equal([new(2027, 1, 4), new(2027, 5, 16), new(2027, 5, 17), new(2027, 6, 5), new(2027, 12, 31), new DateOnly(2027, 6, 30)], g.Select(x => x.Tarih));
        Assert.Equal([2010, 14933, 14933, 2012, 15512, 15512], g.Select(x => x.Yazi));
        Assert.Equal([false, false, false, true, true, true], g.Select(x => x.Gece));
        Assert.Equal("4 Ocak 2027 Pazartesi, 5 gün kaldı, 26 Receb 1448", g[0].Aciklama(new(2026, 12, 30)));
        Assert.Equal(("yarın", "bugün", "geride kaldı"), (g[0].Kalan(new(2027, 1, 3)), g[0].Kalan(new(2027, 1, 4)), g[0].Kalan(new(2027, 1, 5))));
        Assert.Throws<YapiDegismisException>(() => DiniGun.Coz(Takvim with { Metin = "boş" }));
    }

    [Fact]
    public void Yilin_takvimi_uygulamayla_gelen_dizinde_bulunur()
    {
        var d = new DizinServisi("yok").Yukle();
        Assert.Equal((14960, 15512), (DiniGun.Takvim(d, 2026), DiniGun.Takvim(d, 2027)));
        Assert.Null(DiniGun.Takvim(d, 2040));
    }
}

public class SorunBildirimiTestleri
{
    [Fact]
    public void Bildirimde_kullanicinin_adi_gorunmez()
    {
        var b = SorunBildirimi.Bilgiler("1.0.0", "10.0", "Hata: C:\\Users\\Ayşe\\AppData\\x.json\r\nAYŞE-PC", [("Ayşe", "(kullanıcı)"), ("C:\\Users\\Ayşe", "(klasör)"), ("AYŞE-PC", "(bilgisayar)")]);
        Assert.Equal("Uygulama sürümü: 1.0.0\nWindows: 10.0\n\nSon hata kaydı:\nHata: (klasör)\\AppData\\x.json\n(bilgisayar)", b);
        Assert.DoesNotContain("Son hata", SorunBildirimi.Bilgiler("1", "10", null, []));
    }

    [Fact]
    public void Adres_doldurulmus_gelir_ve_sinirda_kalir()
    {
        var (adres, kesildi) = SorunBildirimi.Adres("Ses çalmıyor & donuyor\r\nİkinci satır #1", "Sürüm: 1");
        Assert.False(kesildi);
        Assert.StartsWith("https://github.com/selcukucar/IslamiBilgiler/issues/new?title=Ses%20%C3%A7alm%C4%B1yor%20%26%20donuyor&body=", adres);
        Assert.EndsWith("Ses çalmıyor & donuyor\nİkinci satır #1\n\n```\nSürüm: 1\n```", Uri.UnescapeDataString(adres));

        foreach (var (a, b) in new[] { ("kısa", new string('ş', 9000)), (new string('ğ', 4000), new string('ş', 9000)), (string.Concat(Enumerable.Repeat("😀", 2000)), "x") })
        {
            var u = SorunBildirimi.Adres(a, b);
            Assert.True(u.Kesildi);
            Assert.InRange(u.Adres.Length, 2000, 3900);
            Assert.DoesNotContain('\uFFFD', Uri.UnescapeDataString(u.Adres));
        }
        Assert.InRange(SorunBildirimi.Baslik(string.Concat(Enumerable.Repeat("kelime ", 40))).Length, 40, 81);
    }
}

public sealed class GuncellemeIndirmeTestleri : IDisposable
{
    private readonly string _klasor = Directory.CreateTempSubdirectory("dinimiz-guncelleme-").FullName;
    private static readonly byte[] Icerik = [.. Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7))];
    private static readonly string Ozet = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Icerik)).ToLowerInvariant();
    public void Dispose() => Directory.Delete(_klasor, true);

    private sealed class Sunucu(Func<string, int, HttpResponseMessage> yanit) : HttpMessageHandler
    {
        public int Sayi;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage i, CancellationToken c) => Task.FromResult(yanit(i.RequestUri!.AbsoluteUri, ++Sayi));
    }

    private static HttpResponseMessage Dosya(byte[] b) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(b) };
    private static Task<GuncelDosya> Bul(string json) => new Guncelleme(new Sunucu((_, _) => new(HttpStatusCode.OK) { Content = new StringContent(json) })).Dosya(default);
    private static string Json(string ad = "IslamiBilgiler.exe", string yer = Guncelleme.Proje, string ek = "") =>
        $$"""{"tag_name":"v1.1.0","assets":[{"name":"{{ad}}","size":300000,"digest":"sha256:{{Ozet}}{{ek}}","browser_download_url":"{{yer}}/releases/download/v1.1.0/IslamiBilgiler.exe"}]}""";

    [Fact]
    public async Task Yalniz_projenin_ozeti_bilinen_dosyasi_kabul_edilir()
    {
        Assert.Equal(new GuncelDosya(new(1, 1, 0), new(Guncelleme.Proje + "/releases/download/v1.1.0/IslamiBilgiler.exe"), 300000, Ozet), await Bul(Json()));
        foreach (var j in new[] { Json(ad: "baska.exe"), Json(yer: "https://baska.com"), Json(ek: "00"), "{}", "bozuk", """{"tag_name":"v1","assets":[]}""", """{"tag_name":"v1.1","assets":[{"name":"IslamiBilgiler.exe","digest":null}]}""" })
            await Assert.ThrowsAsync<InvalidDataException>(() => Bul(j));
    }

    [Fact]
    public async Task Dosya_dogrulanir_kopunca_yeniden_denenir_ikinci_kez_inmez()
    {
        var (hedef, d) = (Path.Combine(_klasor, "yeni", "a.exe"), new GuncelDosya(new(1, 1, 0), new("https://ornek.test/a"), Icerik.Length, Ozet));
        var s = new Sunucu((_, n) => n == 1 ? new(HttpStatusCode.BadGateway) : Dosya(n == 2 ? Icerik[..1000] : Icerik));
        var yuzdeler = new List<int>();
        await new Guncelleme(s) { TekrarMs = 1 }.Indir(d, hedef, yuzdeler.Add, default);
        Assert.Equal((3, 100), (s.Sayi, yuzdeler[^1]));
        Assert.Equal(Icerik, File.ReadAllBytes(hedef));
        await new Guncelleme(s).Indir(d, hedef, null, default);
        Assert.Equal(3, s.Sayi);
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(hedef)!));

        File.Delete(hedef);
        foreach (var bozuk in new[] { [.. Icerik.Reverse()], Icerik.Append((byte)1).ToArray() })
            await Assert.ThrowsAsync<InvalidDataException>(() => new Guncelleme(new Sunucu((_, _) => Dosya(bozuk))) { TekrarMs = 1 }.Indir(d, hedef, null, default));
        await Assert.ThrowsAsync<HttpRequestException>(() => new Guncelleme(new Sunucu((_, _) => Dosya(Icerik[..5]))) { TekrarMs = 1 }.Indir(d, hedef, null, default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new Guncelleme(new Sunucu((_, _) => Dosya(Icerik))).Indir(d, hedef, null, new(true)));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(hedef)!));
    }

    [Fact]
    public void Dosyanin_yerine_yenisi_gecer()
    {
        var k = new IslamiBilgiler.Arayuz.Kurulum(_klasor);
        var (yeni, hedef) = (Path.Combine(_klasor, "yeni.exe"), Path.Combine(_klasor, "Program", "Adı değişmiş.exe"));
        File.WriteAllText(yeni, "yeni");
        Assert.Equal(IslamiBilgiler.Arayuz.KurulumSonucu.Yazilamadi, k.Guncelle(yeni, hedef, "1.1"));
        Directory.CreateDirectory(Path.GetDirectoryName(hedef)!);
        File.WriteAllText(hedef, "eski");
        Assert.False(k.GuncellemekIcinIzinGerek(hedef));
        Assert.Equal(IslamiBilgiler.Arayuz.KurulumSonucu.Tamam, k.Guncelle(yeni, hedef, "1.1"));
        Assert.Equal("yeni", File.ReadAllText(hedef));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(hedef)!));
    }
}
