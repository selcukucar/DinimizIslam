namespace IslamiBilgiler.Cekirdek;

/// <summary>Bir satırın sesleri. Satır başka bir konuya yönleniyorsa <paramref name="Yerine"/> o konunun satırlarıdır.</summary>
public sealed record SatirSesi(int YaziId, List<Baglanti> Sesler, List<Oge>? Yerine = null);

/// <summary>Art arda çalınacak satırlar. Hangi yazıda ses olduğu ancak yazı açılınca bilindiğinden sırası gelince bakılır.</summary>
public sealed class SesSirasi(IEnumerable<Oge> ogeler, Func<Oge, CancellationToken, Task<SatirSesi>> al)
{
    private readonly List<Oge> _ogeler = ogeler.ToList();
    private readonly HashSet<(OgeTuru, int, string?)> _gorulen = ogeler.Select(Anahtar).ToHashSet();
    private int _yer = -1;

    private static (OgeTuru, int, string?) Anahtar(Oge o) => (o.Tur, o.Id, o.Adres);

    /// <summary>En az bir sesli satır bulundu mu?</summary>
    public bool Basladi => _yer >= 0;

    /// <summary>Verilen yöndeki ilk sesli satıra geçer. Yoksa boş döner ve bulunduğu yerde kalır.</summary>
    public async Task<(Oge Oge, int YaziId, List<Baglanti> Sesler)?> Gec(int yon, Action<int>? bakilan, CancellationToken iptal)
    {
        int n = 0;
        for (int i = _yer + yon; i >= 0 && i < _ogeler.Count; i += yon)
        {
            iptal.ThrowIfCancellationRequested();
            try
            {
                var s = await al(_ogeler[i], iptal);
                iptal.ThrowIfCancellationRequested();
                if (s.Sesler.Count > 0) { _yer = i; return (_ogeler[i], s.YaziId, s.Sesler); }
                if (s.Yerine is not null)
                {
                    // Konular birbirine yönlenebilir; görülen satır yeniden eklenmez ki sıra dönüp durmasın.
                    var yeni = s.Yerine.Where(o => _gorulen.Add(Anahtar(o))).ToList();
                    _ogeler.RemoveAt(i);
                    _ogeler.InsertRange(i, yeni);
                    if (i < _yer) _yer += yeni.Count - 1;
                    i = yon > 0 ? i - 1 : i + yeni.Count;
                    continue;
                }
            }
            catch (Exception h) when (h is SayfaYokException or DisAdresException or YapiDegismisException) { } // Açılamayan satır sırayı durdurmaz.
            bakilan?.Invoke(++n);
        }
        return null;
    }
}
