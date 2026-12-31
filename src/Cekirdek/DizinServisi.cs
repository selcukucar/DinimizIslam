using System.Text.Encodings.Web;
using System.Text.Json;

namespace IslamiBilgiler.Cekirdek;

/// <summary>Konu ağacını siteden çıkarır, kaydeder ve okur.</summary>
public sealed class DizinServisi(string dosya)
{
    private static readonly JsonSerializerOptions Secenek = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Sitede dolu olduğu hâlde ana konu menüsünde yer almayan bölümler.</summary>
    private static readonly Oge[] EkKokler =
    [
        new(OgeTuru.Konu, 14980, "Gençlere Nasihatler"),
        new(OgeTuru.Konu, 4150, "Şafii ilmihali")
    ];

    /// <summary>Uygulama şimdilik yalnızca Türkçedir; 0.3 ve öncesinin kaydettiği dizinde Azerice bölüm bulunabilir.</summary>
    private const int AzericeKok = 5544;

    /// <summary>Varsa kullanıcının yenilediği dizini, yoksa uygulamayla gelen dizini verir.</summary>
    public Dizin Yukle()
    {
        var gomulu = Gomulu();
        try
        {
            if (File.Exists(dosya) && JsonSerializer.Deserialize<Dizin>(File.ReadAllText(dosya)) is { Kokler.Count: > 0 } d
                && d.Tarih > gomulu.Tarih) return KokuCikar(d, AzericeKok);
        }
        catch (Exception h) when (h is JsonException or IOException or UnauthorizedAccessException) { }
        return gomulu;
    }

    /// <summary>Ana konuyu ve yalnızca onun altından ulaşılan konuları çıkarır.</summary>
    public static Dizin KokuCikar(Dizin dizin, int kok)
    {
        if (!dizin.Kokler.Remove(kok)) return dizin;
        var kalan = new HashSet<int>(dizin.Kokler);
        var sira = new Queue<int>(kalan);
        while (sira.TryDequeue(out int id))
            foreach (var o in dizin.Konular[id].Ogeler)
                if (o.Tur == OgeTuru.Konu && kalan.Add(o.Id)) sira.Enqueue(o.Id);
        foreach (int id in dizin.Konular.Keys.Where(k => !kalan.Contains(k)).ToList()) dizin.Konular.Remove(id);
        return dizin;
    }

    public void Kaydet(Dizin dizin) => YaziDeposu.GuvenliYaz(dosya, JsonSerializer.Serialize(dizin, Secenek));

    private static Dizin Gomulu()
    {
        using var s = typeof(DizinServisi).Assembly.GetManifestResourceStream("dizin.json");
        return s is null ? new Dizin() : JsonSerializer.Deserialize<Dizin>(s) ?? new Dizin();
    }

    /// <summary>
    /// Bütün konu sayfalarını dolaşır. Aynı anda en çok iki istek gider ve aralarında beklenir.
    /// Bir konu indirilemezse hata verir; yarım dizin asla kaydedilmez.
    /// </summary>
    public static async Task<Dizin> SitedenOlustur(Func<string, CancellationToken, Task<string>> sayfaAl,
        IProgress<int>? ilerleme = null, int beklemeMs = 250, CancellationToken iptal = default)
    {
        var kokler = Ayristirici.AnaKonular(await sayfaAl("", iptal));
        if (kokler.Count == 0) throw new YapiDegismisException("ana sayfa");
        kokler.AddRange(EkKokler.Where(e => kokler.All(k => k.Id != e.Id)));

        var dizin = new Dizin { Tarih = DateTime.UtcNow, Kokler = kokler.Select(k => k.Id).ToList() };
        var gorulen = dizin.Kokler.ToHashSet();
        var sira = kokler;
        while (sira.Count > 0)
        {
            var sonraki = new List<Oge>();
            var gelenler = new Konu?[sira.Count];
            await Parallel.ForEachAsync(Enumerable.Range(0, sira.Count),
                new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = iptal },
                async (i, ct) => gelenler[i] = await KonuAl(sira[i], sayfaAl, beklemeMs, ct));

            foreach (var konu in gelenler.OfType<Konu>())
            {
                dizin.Konular[konu.Id] = konu;
                sonraki.AddRange(konu.Ogeler.Where(o => o.Tur == OgeTuru.Konu && gorulen.Add(o.Id)));
            }
            ilerleme?.Report(dizin.Konular.Count);
            sira = sonraki;
        }

        // Sitede kaldırılmış konulara giden ölü bağlantıları at.
        dizin.Kokler.RemoveAll(k => !dizin.Konular.ContainsKey(k));
        foreach (var k in dizin.Konular.Values)
            k.Ogeler.RemoveAll(o => o.Tur == OgeTuru.Konu && !dizin.Konular.ContainsKey(o.Id));
        return dizin;
    }

    private static async Task<Konu?> KonuAl(Oge oge, Func<string, CancellationToken, Task<string>> sayfaAl,
        int beklemeMs, CancellationToken iptal)
    {
        var ogeler = new List<Oge>();
        int son = 1;
        for (int s = 1; s <= son; s++)
        {
            await Task.Delay(beklemeMs, iptal);
            var adres = $"detay.asp?id={oge.Id}" + (s > 1 ? $"&pg={s}" : "");
            KonuSayfasi sayfa;
            try { sayfa = Ayristirici.Konu(await sayfaAl(adres, iptal), adres); }
            catch (Exception h) when (s == 1 && (h is SayfaYokException or DisAdresException)) { return null; }
            son = Math.Max(son, sayfa.SonSayfa);
            foreach (var o in sayfa.Ogeler)
                if (!ogeler.Contains(o)) ogeler.Add(o);
        }
        return new Konu(oge.Id, oge.Baslik, ogeler);
    }
}
