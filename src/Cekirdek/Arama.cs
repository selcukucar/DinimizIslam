using System.Globalization;
using System.Text;

namespace DinimizIslam.Cekirdek;

public sealed record AramaSonucu(Oge Oge, string KonuAdi);

/// <summary>Büyük/küçük harf, şapka, Türkçe harf, kesme ve tire farkını yok sayan metin karşılaştırması.</summary>
public static class Sade
{
    private static readonly char[] Tablo = TabloYap();
    private const char At = '\0';

    private static char[] TabloYap()
    {
        var t = new char[char.MaxValue + 1];
        for (int i = 0; i < t.Length; i++)
        {
            char c = (char)i;
            if (char.IsSurrogate(c)) { t[i] = ' '; continue; }
            if (c is '\'' or '’' or '‘' or '`' or '-' || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) { t[i] = At; continue; }
            char k = c < 128 || !char.IsLetter(c) ? c : c.ToString().Normalize(NormalizationForm.FormD)[0];
            k = k is 'ı' or 'I' ? 'i' : char.ToLowerInvariant(k);
            t[i] = char.IsLetterOrDigit(k) ? k : ' ';
        }
        return t;
    }

    public static string Metin(string s) => Haritali(s, null);

    /// <param name="harita">Verilirse, sonuçtaki her harfin asıl metindeki yeri eklenir.</param>
    public static string Haritali(string s, List<int>? harita)
    {
        var sb = new StringBuilder(s.Length);
        bool bosluk = false;
        for (int i = 0; i < s.Length; i++)
        {
            char k = Tablo[s[i]];
            if (k == At) continue;
            if (k == ' ') { bosluk = sb.Length > 0; continue; }
            if (bosluk) { sb.Append(' '); harita?.Add(i); bosluk = false; }
            sb.Append(k);
            harita?.Add(i);
        }
        return sb.ToString();
    }

    public static string[] Kelimeler(string sorgu) => Metin(sorgu).Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();

    /// <summary>
    /// Sorgunun metindeki yerleri. Önce sorgunun tamamı aranır; hiç yoksa kelimelerden herhangi biri.
    /// Eşleşmeler kelime başında olmalıdır.
    /// </summary>
    public static List<int> Yerler(string metin, string sorgu)
    {
        var harita = new List<int>(metin.Length);
        var sade = Haritali(metin, harita);
        var yerler = Bul(sade, Metin(sorgu));
        if (yerler.Count == 0) yerler = Kelimeler(sorgu).SelectMany(k => Bul(sade, k)).Distinct().Order().ToList();
        return yerler.Select(y => harita[y]).ToList();
    }

    private static List<int> Bul(string metin, string aranan)
    {
        var l = new List<int>();
        if (aranan.Length == 0) return l;
        for (int i = metin.IndexOf(aranan, StringComparison.Ordinal); i >= 0; i = metin.IndexOf(aranan, i + 1, StringComparison.Ordinal))
            if (i == 0 || metin[i - 1] == ' ') l.Add(i);
        return l;
    }

    public static bool KelimeBasindaVar(string metin, string aranan)
    {
        for (int i = metin.IndexOf(aranan, StringComparison.Ordinal); i >= 0; i = metin.IndexOf(aranan, i + 1, StringComparison.Ordinal))
            if (i == 0 || metin[i - 1] == ' ') return true;
        return false;
    }
}

/// <summary>Başlıklarda arama.</summary>
public sealed class Arama
{
    private readonly List<(string Anahtar, AramaSonucu Sonuc)> _liste = [];
    private readonly Dictionary<int, AramaSonucu> _yazilar = [];

    public Arama(Dizin dizin)
    {
        var gorulen = new HashSet<(OgeTuru, int, string?)>();
        void Ekle(Oge o, string konu)
        {
            if (!gorulen.Add((o.Tur, o.Id, o.Adres))) return;
            var s = new AramaSonucu(o, konu);
            _liste.Add((Sade.Metin(o.Baslik), s));
            if (o.Tur == OgeTuru.Yazi) _yazilar[o.Id] = s;
        }

        foreach (var k in dizin.Kokler.Where(dizin.Konular.ContainsKey))
            Ekle(new Oge(OgeTuru.Konu, k, dizin.Konular[k].Baslik), "");
        foreach (var konu in dizin.Konular.Values)
        {
            // Yalnızca tarihten oluşan binlerce arşiv satırı arama sonuçlarını boğmasın.
            if (konu.Id < VideoArsivi.Kok && konu.Ogeler.All(o => o.Tur == OgeTuru.Konu || VideoArsivi.ArsivMi(o.Adres))) continue;
            foreach (var o in konu.Ogeler) Ekle(o, konu.Baslik);
        }
    }

    public IReadOnlyCollection<int> YaziNolari => _yazilar.Keys;

    public string KonuAdi(int yaziId) => _yazilar.TryGetValue(yaziId, out var s) ? s.KonuAdi : "";

    public List<AramaSonucu> Bul(string sorgu)
    {
        var tam = Sade.Metin(sorgu);
        var kelimeler = Sade.Kelimeler(sorgu);
        if (kelimeler.Length == 0) return [];
        return _liste.Where(x => kelimeler.All(x.Anahtar.Contains))
            .OrderBy(x => x.Anahtar == tam ? 0 : x.Anahtar.StartsWith(tam, StringComparison.Ordinal) ? 1 : (" " + x.Anahtar).Contains(" " + tam) ? 2 : 3)
            .Select(x => x.Sonuc).ToList();
    }
}

/// <summary>Bilgisayara kaydedilmiş yazıların metninde arama. İlk aramada dosyalar belleğe alınır.</summary>
public sealed class IcerikArama(YaziDeposu depo)
{
    private readonly Dictionary<int, (string Dosya, DateTime Zaman, string Baslik, string Sade)> _bellek = [];
    private readonly Lock _kilit = new();

    public (List<Oge> Bulunan, int Taranan) Bul(string sorgu, CancellationToken iptal = default)
    {
        var tam = Sade.Metin(sorgu);
        var kelimeler = Sade.Kelimeler(sorgu);
        lock (_kilit)
        {
            var kayitlilar = depo.Kayitlilar().ToList();
            var nolar = kayitlilar.Select(k => k.Id).ToHashSet();
            foreach (int id in _bellek.Keys.Where(k => !nolar.Contains(k)).ToList()) _bellek.Remove(id); // Silinmiş yazılar.
            foreach (var (id, dosya, zaman) in kayitlilar)
            {
                iptal.ThrowIfCancellationRequested();
                if (_bellek.TryGetValue(id, out var b) && b.Zaman == zaman) continue;
                if (depo.Kayitli(id) is { } y) _bellek[id] = (dosya, zaman, y.Baslik, Sade.Metin(y.Baslik + "\n" + y.Metin));
            }
            if (kelimeler.Length == 0) return ([], _bellek.Count);
            var bulunan = _bellek.AsParallel()
                .Where(x => kelimeler.All(k => Sade.KelimeBasindaVar(x.Value.Sade, k)))
                .Select(x => (x.Key, x.Value.Baslik, Tam: Sade.KelimeBasindaVar(x.Value.Sade, tam),
                    Baslikta: kelimeler.All(k => Sade.KelimeBasindaVar(Sade.Metin(x.Value.Baslik), k))))
                .ToList();
            return (bulunan.OrderByDescending(x => x.Baslikta).ThenByDescending(x => x.Tam).ThenBy(x => x.Key)
                .Select(x => new Oge(OgeTuru.Yazi, x.Key, x.Baslik)).ToList(), _bellek.Count);
        }
    }
}
