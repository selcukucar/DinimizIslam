using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IslamiBilgiler.Cekirdek;

/// <summary>
/// İndirilen MP3'ler. Dosyalar kullanıcının seçtiği yerde durur; nerede oldukları indirilenler.json'da yazar.
/// 0.9.6 ve öncesinin indirdikleri uygulamanın kendi klasöründedir ve çalmaya devam eder.
/// </summary>
public sealed partial class SesDeposu
{
    /// <param name="AltKlasor">Klasörü uygulama açtıysa doğru; sesler silinince boş kalan klasör de silinir.</param>
    private sealed record Kayit(int Konu, string Adres, string Dosya, bool AltKlasor);

    private readonly SiteIstemcisi _istemci;
    private readonly string _klasor, _kayitDosyasi;
    private readonly List<Kayit> _kayitlar = [];

    public SesDeposu(SiteIstemcisi istemci, string klasor)
    {
        (_istemci, _klasor, _kayitDosyasi) = (istemci, klasor, Path.Combine(klasor, "indirilenler.json"));
        try
        {
            if (File.Exists(_kayitDosyasi))
                _kayitlar.AddRange((JsonSerializer.Deserialize<List<Kayit?>>(File.ReadAllText(_kayitDosyasi)) ?? [])
                    .OfType<Kayit>().Where(k => k.Adres is not null && Path.IsPathFullyQualified(k.Dosya ?? "")));
        }
        catch (Exception h) when (h is JsonException or IOException or UnauthorizedAccessException) { }
    }

    private void Kaydet() => YaziDeposu.GuvenliYaz(_kayitDosyasi, JsonSerializer.Serialize(_kayitlar));

    private string EskiDosya(int konu, string adres) => Path.Combine(_klasor, konu.ToString(),
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(adres)))[..24] + ".mp3");

    /// <summary>Sesin bu bilgisayardaki dosyası; indirilmediyse, silindiyse ya da taşındıysa boş.</summary>
    public string? Yerel(int konu, Baglanti b) => b.Tur != BaglantiTuru.Ses ? null
        : _kayitlar.FindLast(k => k.Konu == konu && k.Adres == b.Adres && File.Exists(k.Dosya))?.Dosya
            ?? (EskiDosya(konu, b.Adres) is var d && File.Exists(d) ? d : null);

    /// <summary>Sesleri klasöre sıra numarası ve adıyla indirir: "003 Önsöz.mp3".</summary>
    /// <returns>Sitede bulunamadığı için atlanan ses sayısı. Bir ölü dosya, kitabın geri kalanını durdurmaz.</returns>
    public async Task<int> Indir(int konu, IReadOnlyList<Baglanti> sesler, string klasor, IProgress<(int Sira, int Yuzde)>? ilerleme, CancellationToken iptal)
    {
        int atlanan = 0;
        for (int i = 0; i < sesler.Count; i++)
        {
            iptal.ThrowIfCancellationRequested();
            if (Var(konu, sesler[i], klasor)) continue;
            int sira = i + 1;
            var hedef = BosAd(Path.Combine(klasor, BolumDosyasi(sesler[i].Metin, sira, sesler.Count)));
            try { await Yaz(konu, sesler[i], hedef, true, y => ilerleme?.Report((sira, y)), iptal); }
            catch (SayfaYokException) { atlanan++; }
        }
        return atlanan;
    }

    /// <summary>Tek sesi verilen dosyaya indirir. Dosya varsa üstüne yazılır; bunu Windows'un kaydetme penceresi önceden sorar.</summary>
    public async Task Indir(int konu, Baglanti ses, string dosya, IProgress<(int Sira, int Yuzde)>? ilerleme, CancellationToken iptal)
    {
        if (Yerel(konu, ses) is { } y && string.Equals(y, dosya, StringComparison.OrdinalIgnoreCase)) return;
        await Yaz(konu, ses, dosya, false, y => ilerleme?.Report((1, y)), iptal);
    }

    /// <summary>Ses bu klasöre daha önce indirildiyse doğru.</summary>
    public bool Var(int konu, Baglanti ses, string klasor) => _kayitlar.Exists(k => k.Konu == konu && k.Adres == ses.Adres
        && string.Equals(Path.GetDirectoryName(k.Dosya), Path.TrimEndingDirectorySeparator(klasor), StringComparison.OrdinalIgnoreCase) && File.Exists(k.Dosya));

    private async Task Yaz(int konu, Baglanti ses, string hedef, bool altKlasor, Action<int> yuzde, CancellationToken iptal)
    {
        // Başka bir yere indirilmişse yeniden indirmek yerine kopyalanır.
        if (Yerel(konu, ses) is { } yerel)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(hedef)!);
            var gecici = hedef + ".indiriliyor";
            try
            {
                await Task.Run(() => { File.Copy(yerel, gecici, true); File.Move(gecici, hedef, true); }, iptal);
            }
            finally { DosyaSil(gecici); }
        }
        else await _istemci.DosyaIndir(new Uri(ses.Adres), hedef, yuzde, iptal);

        _kayitlar.RemoveAll(k => string.Equals(k.Dosya, hedef, StringComparison.OrdinalIgnoreCase));
        _kayitlar.Add(new(konu, ses.Adres, hedef, altKlasor));
        Kaydet();
        // Eski sürümün gizli klasöründeki kopya artık gereksizdir.
        var eski = EskiDosya(konu, ses.Adres);
        if (File.Exists(eski) && DosyaSil(eski)) KlasorSil(Path.GetDirectoryName(eski)!);
    }

    // ---- Dosya adları ----

    /// <summary>Başlığı Windows'un kabul ettiği bir dosya ya da klasör adına çevirir.</summary>
    public static string DosyaAdi(string baslik)
    {
        var ad = Bosluk().Replace(string.Concat(baslik.Select(c => c == '"' ? '\'' : Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c)), " ").Trim();
        if (ad.Length > 100) ad = ad[..(char.IsHighSurrogate(ad[99]) ? 99 : 100)];
        ad = ad.TrimEnd(' ', '.');
        return ad.Length == 0 ? "Ses" : AyrilmisAd().IsMatch(ad) ? "_" + ad : ad;
    }

    /// <summary>"3. Önsöz" başlıklı üçüncü bölüm, 182 bölümlük kitapta "003 Önsöz.mp3" olur; klasörde sıralı durur.</summary>
    public static string BolumDosyasi(string baslik, int sira, int toplam)
    {
        if (toplam > 1 && baslik.StartsWith($"{sira}. ")) baslik = baslik[$"{sira}. ".Length..];
        return (toplam > 1 ? sira.ToString().PadLeft(Math.Max(2, toplam.ToString().Length), '0') + " " : "") + DosyaAdi(baslik) + ".mp3";
    }

    /// <summary>Kullanıcının aynı adlı başka bir dosyasının üstüne yazılmaz.</summary>
    private static string BosAd(string dosya)
    {
        var ad = dosya;
        for (int n = 2; File.Exists(ad); n++) ad = $"{dosya[..^4]} ({n}).mp3";
        return ad;
    }

    [GeneratedRegex(@"\s+")] private static partial Regex Bosluk();
    [GeneratedRegex(@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)] private static partial Regex AyrilmisAd();

    // ---- İndirilenler ----

    /// <summary>Sesi indirilmiş yazılar ve kitaplar; en son indirilen baştadır.</summary>
    public List<int> Yazilar() => _kayitlar.AsEnumerable().Reverse().Where(k => File.Exists(k.Dosya)).Select(k => k.Konu)
        .Concat(EskiKlasorler().Where(k => k.Dizin.EnumerateFiles("*.mp3").Any()).OrderByDescending(k => k.Dizin.LastWriteTimeUtc).Select(k => k.Id))
        .Distinct().ToList();

    /// <summary>Konunun en son indirilen sesi.</summary>
    public string? SonDosya(int konu) => _kayitlar.FindLast(k => k.Konu == konu && File.Exists(k.Dosya))?.Dosya
        ?? EskiKlasorler().Where(k => k.Id == konu).SelectMany(k => k.Dizin.EnumerateFiles("*.mp3")).FirstOrDefault()?.FullName;

    public (int Adet, long Boyut) Bilgi()
    {
        var l = _kayitlar.Select(k => new FileInfo(k.Dosya)).Where(f => f.Exists)
            .Concat(EskiKlasorler().SelectMany(k => k.Dizin.EnumerateFiles("*.mp3"))).ToList();
        return (l.Count, l.Sum(f => f.Length));
    }

    /// <summary>Yalnızca bu uygulamanın indirdiği sesleri siler; klasördeki başka dosyalara dokunmaz.</summary>
    /// <returns>Silinen ve kullanımda olduğu ya da sürücüsü takılı olmadığı için silinemeyen ses sayısı.</returns>
    public (int Silinen, int Kalan) Sil(int? konu = null)
    {
        int silinen = 0, kalan = 0;
        foreach (var k in _kayitlar.Where(k => konu is null || k.Konu == konu).ToList())
        {
            if (File.Exists(k.Dosya)) { if (DosyaSil(k.Dosya)) silinen++; else { kalan++; continue; } }
            else if (!Directory.Exists(Path.GetPathRoot(k.Dosya))) { kalan++; continue; }
            _kayitlar.Remove(k);
            if (k.AltKlasor) KlasorSil(Path.GetDirectoryName(k.Dosya)!);
        }
        if (File.Exists(_kayitDosyasi)) try { Kaydet(); } catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
        foreach (var (_, d) in EskiKlasorler().Where(k => konu is null || k.Id == konu).ToList())
        {
            foreach (var f in d.GetFiles("*.mp3")) if (DosyaSil(f.FullName)) silinen++; else kalan++;
            KlasorSil(d.FullName);
        }
        return (silinen, kalan);
    }

    private static bool DosyaSil(string dosya)
    {
        try { File.Delete(dosya); return true; }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Yalnızca boşsa siler.</summary>
    private static void KlasorSil(string klasor)
    {
        try { Directory.Delete(klasor, false); } catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
    }

    private IEnumerable<(int Id, DirectoryInfo Dizin)> EskiKlasorler()
    {
        var k = new DirectoryInfo(_klasor);
        if (!k.Exists) yield break;
        foreach (var d in k.EnumerateDirectories())
            if (int.TryParse(d.Name, out int id)) yield return (id, d);
    }
}
