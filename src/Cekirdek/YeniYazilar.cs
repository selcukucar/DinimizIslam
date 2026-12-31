using System.Text.Json;

namespace IslamiBilgiler.Cekirdek;

public sealed record YeniYazi(int Id, string Baslik, DateTime Tarih);

/// <summary>Sitenin "Son güncellenenler" listesinden ve konu listesi yenilemelerinden görülen yeni yazılar.</summary>
public sealed class YeniYazilar
{
    private const int EnCok = 200;
    private readonly string _dosya;
    private readonly List<YeniYazi> _liste;

    public YeniYazilar(string dosya)
    {
        _dosya = dosya;
        try { _liste = File.Exists(dosya) ? JsonSerializer.Deserialize<List<YeniYazi>>(File.ReadAllText(dosya)) ?? [] : []; }
        catch (Exception h) when (h is JsonException or IOException or UnauthorizedAccessException) { _liste = []; }
    }

    public IReadOnlyList<YeniYazi> Liste => _liste;

    /// <returns>Daha önce görülmemiş yazıların sayısı. İlk denetimde hepsi eski sayılır ve sıfır döner.</returns>
    public int Ekle(IEnumerable<Oge> yazilar, DateTime tarih)
    {
        bool ilk = _liste.Count == 0;
        var olan = _liste.Select(y => y.Id).ToHashSet();
        var yeni = yazilar.Where(o => o.Tur == OgeTuru.Yazi && olan.Add(o.Id)).Select(o => new YeniYazi(o.Id, o.Baslik, tarih)).ToList();
        if (yeni.Count == 0) return 0;
        _liste.InsertRange(0, yeni);
        if (_liste.Count > EnCok) _liste.RemoveRange(EnCok, _liste.Count - EnCok);
        try { YaziDeposu.GuvenliYaz(_dosya, JsonSerializer.Serialize(_liste)); }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
        return ilk ? 0 : yeni.Count;
    }

    /// <summary>Yenilenen dizinde olup eskisinde bulunmayan yazılar.</summary>
    public static List<Oge> Fark(Dizin eski, Dizin yeni)
    {
        var olan = Yazilar(eski).Select(o => o.Id).ToHashSet();
        return Yazilar(yeni).Where(o => olan.Add(o.Id)).ToList();
    }

    /// <summary>Gün boyunca aynı kalan, okunmamış bir yazı.</summary>
    public static Oge? GununYazisi(Dizin dizin, DateOnly gun, IReadOnlySet<int> okunan)
    {
        var hepsi = Yazilar(dizin).Where(o => o.Id > 0).DistinctBy(o => o.Id).OrderBy(o => o.Id).ToList();
        if (hepsi.Count == 0) return null;
        // Okunanlar listeden atılmaz, atlanır; yoksa gün içinde okunan her yazı seçimi değiştirirdi.
        var r = new Random(gun.DayNumber);
        for (int i = 0; i < 50; i++)
            if (hepsi[r.Next(hepsi.Count)] is var o && !okunan.Contains(o.Id)) return o;
        return hepsi[r.Next(hepsi.Count)];
    }

    private static IEnumerable<Oge> Yazilar(Dizin d) => d.Konular.Values.SelectMany(k => k.Ogeler).Where(o => o.Tur == OgeTuru.Yazi);
}
