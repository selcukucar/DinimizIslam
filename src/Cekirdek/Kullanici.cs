using System.Text.Json;

namespace IslamiBilgiler.Cekirdek;

public enum Tema { Sistem, Acik, Koyu }

public sealed record Okunan(int Id, string Baslik, int Konum);

/// <summary>Kullanıcının ad verdiği yazı listesi.</summary>
public sealed class KendiListe
{
    public string Ad { get; set; } = "";
    public List<Oge> Yazilar { get; init; } = [];

    public bool Var(int id) => Yazilar.Any(o => o.Id == id);

    /// <returns>Eklendiyse doğru, çıkarıldıysa yanlış.</returns>
    public bool Degistir(int id, string baslik)
    {
        if (Yazilar.RemoveAll(o => o.Id == id) > 0) return false;
        Yazilar.Add(new Oge(OgeTuru.Yazi, id, baslik));
        return true;
    }
}

public sealed record SesYeri(string Adres, double Saniye);

/// <summary>Kullanıcının sık kullanılanları, okuma geçmişi ve ayarları. Yalnızca bu bilgisayarda durur.</summary>
public sealed class Kullanici
{
    public const int EnCokGecmis = 100, EnCokSes = 300;

    public List<Oge> SikKullanilanlar { get; init; } = [];
    public List<KendiListe> Listeler { get; init; } = [];
    public List<Okunan> Gecmis { get; init; } = [];
    public List<YerImi> YerImleri { get; init; } = [];

    /// <summary>Yarıda bırakılan sesler; en son dinlenen baştadır.</summary>
    public List<SesYeri> SesYerleri { get; init; } = [];
    public double YaziBoyutu { get; set; } = 18;
    public double SesDuzeyi { get; set; } = 0.8;

    public Tema Tema { get; set; }
    public bool AcilistaDevam { get; set; }
    public bool SesHaberi { get; set; } = true;
    public bool KonuSayisiHaberi { get; set; } = true;
    public bool BaglantiHaberi { get; set; } = true;
    public bool SualHaberi { get; set; } = true;
    public bool YerImiHaberi { get; set; } = true;
    public bool AramaHaberi { get; set; } = true;
    public bool TakvimHaberi { get; set; } = true;
    public bool BolumHaberi { get; set; } = true;
    public bool DuraklatHaberi { get; set; } = true;
    public bool SesBittiHaberi { get; set; } = true;
    public bool DuzeyHaberi { get; set; } = true;
    public bool IlerlemeHaberi { get; set; } = true;
    public bool IndirmeHaberi { get; set; } = true;
    public bool IpucuHaberi { get; set; } = true;
    public bool KisayolHaberi { get; set; } = true;
    public int AtlamaSuresi { get; set; } = 10;
    public bool SonrakineGec { get; set; } = true;
    public bool SesteDevam { get; set; } = true;
    /// <summary>Ses çalarken ok tuşları gezinmek yerine sesi mi yönetsin?</summary>
    public bool OkTuslariSes { get; set; } = true;
    /// <summary>Son açılan imsakiyenin şehri; seçilmediyse sıfır.</summary>
    public int ImsakiyeSehri { get; set; }
    /// <summary>Seslerin en son indirildiği yer; sonraki indirmede pencere buradan açılır.</summary>
    public string? IndirmeKlasoru { get; set; }
    public bool YeniYaziDenetimi { get; set; } = true;
    public bool SurumDenetimi { get; set; } = true;
    public bool GununYazisiHaberi { get; set; }
    /// <summary>Seçilen yazı okunsa da gün bitene kadar değişmez.</summary>
    public Okunan? GununSecimi { get; set; }
    public int UykuDakika { get; set; } = 30;

    /// <summary>Yalnızca kullanıcının değiştirdiği kısayollar: komut adı ve tuş.</summary>
    public Dictionary<string, string> Kisayollar { get; set; } = [];

    /// <summary>Yazıyı geçmişin başına alır ve kalınan yeri yazar.</summary>
    public void Okundu(int id, string baslik, int konum)
    {
        Gecmis.RemoveAll(g => g.Id == id);
        Gecmis.Insert(0, new Okunan(id, baslik, konum));
        if (Gecmis.Count > EnCokGecmis) Gecmis.RemoveRange(EnCokGecmis, Gecmis.Count - EnCokGecmis);
    }

    /// <summary>Sesin kaldığı yeri yazar. Baştaki birkaç saniye saklanmaz; sona gelen ses bitmiş sayılır.</summary>
    public void SesYeriYaz(string adres, double saniye, double toplam)
    {
        if (saniye < 5) return;
        SesYerleri.RemoveAll(s => s.Adres == adres);
        if (toplam > 0 && saniye > toplam - 5) return;
        SesYerleri.Insert(0, new(adres, Math.Round(saniye, 1)));
        if (SesYerleri.Count > EnCokSes) SesYerleri.RemoveRange(EnCokSes, SesYerleri.Count - EnCokSes);
    }

    /// <summary>Çalmaya başlayan bölümü en son dinlenen yapar. Böylece kitap, bölüm daha yeni başlamışken kapatılsa da orada kalır.</summary>
    public void SesBasladi(string adres)
    {
        var yer = new SesYeri(adres, SesinYeri(adres));
        SesYerleri.RemoveAll(s => s.Adres == adres);
        SesYerleri.Insert(0, yer);
        if (SesYerleri.Count > EnCokSes) SesYerleri.RemoveRange(EnCokSes, SesYerleri.Count - EnCokSes);
    }

    /// <summary>Satırlardan en son dinlenip yarıda bırakılan sesin sırası; yoksa eksi bir.</summary>
    public int KalinanSatir(List<Oge> satirlar) => !satirlar.Exists(o => o.Ses) ? -1
        : SesYerleri.Select(s => satirlar.FindIndex(o => o.Adres == s.Adres)).FirstOrDefault(i => i >= 0, -1);

    public void SesYeriSil(string adres) => SesYerleri.RemoveAll(s => s.Adres == adres);

    public double SesinYeri(string adres) => SesYerleri.Find(s => s.Adres == adres)?.Saniye ?? 0;

    /// <summary>Yazıdaki seslerden en son dinlenip yarıda bırakılanın sırası; yoksa ilki.</summary>
    public int KalinanSes(List<Baglanti> sesler) =>
        SesYerleri.Select(s => sesler.FindIndex(b => b.Adres == s.Adres)).FirstOrDefault(i => i >= 0);

    public int KalinanYer(int id) => Gecmis.Find(g => g.Id == id)?.Konum ?? 0;

    public bool SikMi(int id) => SikKullanilanlar.Any(o => o.Id == id);

    /// <summary>Liste adı kullanılamıyorsa nedenini söyler; uygunsa boş döner.</summary>
    public string? ListeAdiSorunu(string ad, KendiListe? haric) =>
        ad.Length == 0 ? "Listeye bir ad yazın."
        : Listeler.Any(l => l != haric && string.Compare(l.Ad, ad, new System.Globalization.CultureInfo("tr-TR"), System.Globalization.CompareOptions.IgnoreCase) == 0)
            ? "Bu adda bir listeniz var. Başka bir ad yazın." : null;

    /// <returns>Eklendiyse doğru, çıkarıldıysa yanlış.</returns>
    public bool SikDegistir(int id, string baslik)
    {
        if (SikKullanilanlar.RemoveAll(o => o.Id == id) > 0) return false;
        SikKullanilanlar.Add(new Oge(OgeTuru.Yazi, id, baslik));
        return true;
    }

    public static Kullanici Yukle(string dosya)
    {
        try
        {
            if (!File.Exists(dosya)) return new();
            var k = Coz(Oku(dosya));
            try { File.Copy(dosya, dosya + ".yedek", true); } catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
            return k;
        }
        catch (JsonException)
        {
            // Bozuk dosyanın üstüne yazıp sık kullanılanları yok etme; kenara ayır.
            try { File.Move(dosya, dosya + ".bozuk", true); } catch (IOException) { }
            // Uygulamanın önceki açılışındaki sağlam hâli.
            try { return Coz(File.ReadAllText(dosya + ".yedek")); }
            catch (Exception h) when (h is JsonException or IOException or UnauthorizedAccessException) { return new(); }
        }
    }

    /// <summary>
    /// Dosya var ama okunamıyorsa hata verir: boş bilgiyle açılmak, kapanırken yer imlerinin üstüne yazmak demektir.
    /// Virüs tarayıcısı gibi programlar dosyayı kısa süre tutabildiğinden birkaç kez denenir.
    /// </summary>
    private static string Oku(string dosya)
    {
        for (int i = 0; ; i++)
            try { return File.ReadAllText(dosya); }
            catch (IOException) when (i < 10) { Thread.Sleep(100); }
    }

    private static Kullanici Coz(string json)
    {
        var k = JsonSerializer.Deserialize<Kullanici>(json) ?? new();
        if (k.SikKullanilanlar is null || k.SikKullanilanlar.Contains(null!) || k.Gecmis is null || k.Gecmis.Contains(null!) || k.Kisayollar is null || k.Kisayollar.ContainsValue(null!)
            || k.YerImleri is null || k.Listeler is null || k.Listeler.Any(l => l?.Ad is null || l.Yazilar is null || l.Yazilar.Contains(null!)) || k.SesYerleri is null || k.SesYerleri.Any(s => s?.Adres is null) || k.YerImleri.Any(y => y?.Alinti is null || y.Not is null))
            throw new JsonException("Eksik alan.");
        k.YaziBoyutu = Math.Clamp(k.YaziBoyutu, 12, 60);
        k.SesDuzeyi = Math.Clamp(k.SesDuzeyi, 0, 1);
        k.AtlamaSuresi = Math.Clamp(k.AtlamaSuresi, 1, 600);
        return k;
    }

    /// <summary>Yedek dosyasını okur. Dosya bu uygulamanın yedeği değilse <see cref="JsonException"/> verir.</summary>
    public static Kullanici YedektenOku(string dosya)
    {
        var json = File.ReadAllText(dosya);
        using (var b = JsonDocument.Parse(json))
            if (b.RootElement.ValueKind != JsonValueKind.Object || !b.RootElement.TryGetProperty(nameof(SikKullanilanlar), out _)
                || !b.RootElement.TryGetProperty(nameof(Gecmis), out _)) throw new JsonException("Yedek dosyası değil.");
        return Coz(json);
    }

    public bool Kaydet(string dosya)
    {
        try { YaziDeposu.GuvenliYaz(dosya, JsonSerializer.Serialize(this), true); return true; }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { return false; }
    }
}
