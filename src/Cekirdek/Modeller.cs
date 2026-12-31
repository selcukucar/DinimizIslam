using System.Text.Json.Serialization;

namespace IslamiBilgiler.Cekirdek;

public enum OgeTuru { Konu, Yazi, Dis }

/// <summary>Bir konunun altında listelenen alt konu, yazı ya da site dışı sayfa.</summary>
public sealed record Oge(OgeTuru Tur, int Id, string Baslik, string? Adres = null)
{
    /// <summary>Sitenin YouTube'a yönlendirdiği satır; "Huzura Doğru" sohbetleri böyledir.</summary>
    [JsonIgnore]
    public bool Video => Tur == OgeTuru.Dis && (Adres!.Contains("v=yt", StringComparison.OrdinalIgnoreCase) || VideoArsivi.ArsivMi(Adres));

    /// <summary>Doğrudan bir ses dosyası olan satır; sesli kitapların bölümleri böyledir.</summary>
    [JsonIgnore]
    public bool Ses => Tur == OgeTuru.Dis && Adres!.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase);

    /// <summary>İmsakiyesi açılan şehir.</summary>
    [JsonIgnore]
    public bool Sehir => Tur == OgeTuru.Dis && Adres!.StartsWith(Imsakiye.Taban, StringComparison.Ordinal);

    /// <summary>Sitedeki başka bir sayfaya yönlenen satır.</summary>
    [JsonIgnore]
    public bool SiteIci => Tur == OgeTuru.Dis && !Ses && Ayristirici.SiteIci(new Uri(Adres!));
}

public sealed record Konu(int Id, string Baslik, List<Oge> Ogeler);

/// <summary>Sitenin konu ağacı. Yazıların metni burada yoktur; yalnızca başlıklar bulunur.</summary>
public sealed class Dizin
{
    public DateTime Tarih { get; init; }
    public List<int> Kokler { get; init; } = [];
    public Dictionary<int, Konu> Konular { get; init; } = [];

    /// <summary>Konunun ve bütün alt konularının satırları, okunma sırasıyla ve her biri bir kez.</summary>
    public List<Oge> AltOgeler(int konu)
    {
        var (liste, gorulen) = (new List<Oge>(), new HashSet<int>());
        void Topla(int id)
        {
            if (!gorulen.Add(id)) return;
            foreach (var o in Konular[id].Ogeler)
                if (o.Tur == OgeTuru.Konu) Topla(o.Id); else liste.Add(o);
        }
        Topla(konu);
        return liste.DistinctBy(o => (o.Tur, o.Id, o.Adres)).ToList();
    }

    public List<int> AltYazilar(int konu) => AltOgeler(konu).Where(o => o.Tur == OgeTuru.Yazi).Select(o => o.Id).ToList();

    [JsonIgnore]
    public int YaziSayisi => Konular.Values.SelectMany(k => k.Ogeler)
        .Where(o => o.Tur == OgeTuru.Yazi).Select(o => o.Id).Distinct().Count();
}

public enum BaglantiTuru { Yazi, Konu, Ses, Dis, Video }

public sealed record Baglanti(BaglantiTuru Tur, string Metin, string Adres, int Id = 0);

public sealed record Yazi(int Id, string Baslik, string KonuYolu, string Metin, List<Baglanti> Baglantilar)
{
    /// <summary>Uygulama içinde çalınabilenler, yazıdaki sırayla.</summary>
    [JsonIgnore]
    public List<Baglanti> Sesler => Baglantilar.Where(b => b.Tur is BaglantiTuru.Ses or BaglantiTuru.Video).ToList();
}

public sealed record KonuSayfasi(string Baslik, List<Oge> Ogeler, int SonSayfa);

/// <summary>Sitede kaldırılmış ya da adresi değişmiş sayfa.</summary>
public sealed class SayfaYokException(string adres) : Exception($"Sayfa sitede bulunamadı: {adres}");

/// <summary>Adres site dışına (örneğin YouTube'a) yönleniyor; tarayıcıda açılmalıdır.</summary>
public sealed class DisAdresException(Uri hedef) : Exception($"Site dışı adres: {hedef}")
{
    public Uri Hedef { get; } = hedef;
}

/// <summary>Sayfa indirildi ama beklenen yapı bulunamadı; site tasarımı değişmiş olabilir.</summary>
public sealed class YapiDegismisException(string adres) : Exception($"Sayfanın yapısı tanınamadı: {adres}");
