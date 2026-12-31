using System.Net;
using System.Text;
using System.Text.Json;

namespace IslamiBilgiler.Cekirdek;

public interface IYaziKaynagi
{
    Task<Yazi> YaziAl(int id, CancellationToken iptal = default);
}

/// <summary>Siteden sayfa indirir. Geçici hatalarda en çok üç kez dener.</summary>
public sealed class SiteIstemcisi : IDisposable
{
    private readonly HttpClient _http;

    private readonly int _tekrarMs;

    /// <param name="tekrarMs">Yeniden denemeden önceki bekleme; her denemede uzar.</param>
    public SiteIstemcisi(HttpMessageHandler? isleyici = null, int tekrarMs = 1000)
    {
        _tekrarMs = tekrarMs;
        _http = new HttpClient(isleyici ?? new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All })
        {
            BaseAddress = Ayristirici.Kok,
            Timeout = TimeSpan.FromSeconds(30)
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) IslamiBilgilerMasaustu/0.1");
    }

    public Task<string> SayfaAl(string adres, CancellationToken iptal = default) => SayfaAl(adres, Timeout.InfiniteTimeSpan, iptal);

    /// <param name="sure">Bir denemenin en uzun süresi; bazen yanıt vermeyen sunucularda kısa tutulur.</param>
    public async Task<string> SayfaAl(string adres, TimeSpan sure, CancellationToken iptal)
    {
        for (int deneme = 1; ; deneme++)
        {
            try
            {
                using var sinir = CancellationTokenSource.CreateLinkedTokenSource(iptal);
                sinir.CancelAfter(sure);
                using var yanit = await Getir(adres, sinir.Token);
                if (yanit.StatusCode == HttpStatusCode.NotFound) throw new SayfaYokException(adres);
                yanit.EnsureSuccessStatusCode();
                // Sunucu kodlamayı başlıkta bildirmiyor; sayfaların tamamı UTF-8.
                return Encoding.UTF8.GetString(await yanit.Content.ReadAsByteArrayAsync(sinir.Token));
            }
            catch (Exception h) when (deneme < 3 && !iptal.IsCancellationRequested
                                      && (h is HttpRequestException or TaskCanceledException))
            {
                await Task.Delay(_tekrarMs * deneme, iptal);
            }
        }
    }

    /// <summary>Yönlendirmeleri yalnızca site içinde izler; başka sitelere istek göndermez.</summary>
    private async Task<HttpResponseMessage> Getir(string adres, CancellationToken iptal,
        HttpCompletionOption okuma = HttpCompletionOption.ResponseContentRead)
    {
        var uri = new Uri(Ayristirici.Kok, adres);
        for (int i = 0; i < 5; i++)
        {
            var yanit = await _http.GetAsync(uri, okuma, iptal);
            if ((int)yanit.StatusCode is < 300 or >= 400 || yanit.Headers.Location is not { } hedef) return yanit;
            yanit.Dispose();
            uri = new Uri(uri, hedef);
            if (!Ayristirici.SiteIci(uri)) throw new DisAdresException(uri);
        }
        throw new HttpRequestException("Çok fazla yönlendirme.");
    }

    /// <summary>Listelerdeki "v=out" ve "v=yt" ekli adreslerin gerçekte nereye gittiğini bulur; hedef site dışıysa ona bağlanmaz.</summary>
    public async Task<Uri> HedefBul(string adres, CancellationToken iptal = default)
    {
        var uri = new Uri(Ayristirici.Kok, adres);
        for (int i = 0; i < 5 && Ayristirici.SiteIci(uri) && Ayristirici.YerelSayfa(uri) is null; i++)
        {
            using var yanit = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, iptal);
            if ((int)yanit.StatusCode is < 300 or >= 400 || yanit.Headers.Location is not { } hedef) break;
            uri = new Uri(uri, hedef);
        }
        return uri;
    }

    /// <summary>Dosya sitede kesin olarak yoksa doğru; siteye ulaşılamıyorsa yanlış.</summary>
    public async Task<bool> DosyaYok(string adres)
    {
        try
        {
            using var sure = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            using var yanit = await _http.SendAsync(new HttpRequestMessage(HttpMethod.Head, adres), sure.Token);
            return yanit.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone;
        }
        catch (Exception h) when (h is HttpRequestException or OperationCanceledException) { return false; }
    }

    /// <summary>Dosyayı geçici adla indirir; ancak eksiksiz inince asıl adını verir. Bağlantı koparsa en çok üç kez dener.</summary>
    public async Task DosyaIndir(Uri adres, string hedef, Action<int>? yuzde, CancellationToken iptal)
    {
        for (int deneme = 1; ; deneme++)
            try { await DosyaIndirBir(adres, hedef, yuzde, iptal); return; }
            catch (Exception h) when (deneme < 3 && !iptal.IsCancellationRequested && h is HttpRequestException or TaskCanceledException)
            {
                await Task.Delay(_tekrarMs * deneme, iptal);
            }
    }

    private async Task DosyaIndirBir(Uri adres, string hedef, Action<int>? yuzde, CancellationToken iptal)
    {
        using var yanit = await Getir(adres.AbsoluteUri, iptal, HttpCompletionOption.ResponseHeadersRead);
        if (yanit.StatusCode == HttpStatusCode.NotFound) throw new SayfaYokException(adres.AbsoluteUri);
        yanit.EnsureSuccessStatusCode();
        if (yanit.Content.Headers.ContentType?.MediaType is { } tur && tur.StartsWith("text/")) throw new YapiDegismisException(adres.AbsoluteUri);
        long toplam = yanit.Content.Headers.ContentLength ?? 0, inen = 0;
        Directory.CreateDirectory(Path.GetDirectoryName(hedef)!);
        var gecici = hedef + ".indiriliyor";
        try
        {
            await using (var kaynak = await yanit.Content.ReadAsStreamAsync(iptal))
            await using (var dosya = File.Create(gecici))
            {
                var tampon = new byte[81920];
                int son = -1;
                while (true)
                {
                    // Bağlantı sessizce takılırsa sonsuza kadar beklenmesin.
                    using var sure = CancellationTokenSource.CreateLinkedTokenSource(iptal);
                    sure.CancelAfter(TimeSpan.FromSeconds(30));
                    int n;
                    try { n = await kaynak.ReadAsync(tampon, sure.Token); }
                    catch (Exception h) when (h is IOException or OperationCanceledException)
                    {
                        // Kopan bağlantı da IOException'dır; diske yazma hatasıyla karışmasın.
                        iptal.ThrowIfCancellationRequested();
                        throw new HttpRequestException("Bağlantı koptu.", h);
                    }
                    if (n == 0) break;
                    await dosya.WriteAsync(tampon.AsMemory(0, n), iptal);
                    inen += n;
                    if (toplam > 0 && (int)(inen * 100 / toplam) is var y && y != son) yuzde?.Invoke(son = y);
                }
            }
            if (inen == 0 || (toplam > 0 && inen != toplam)) throw new HttpRequestException("Dosya eksik indi.");
            File.Move(gecici, hedef, true);
        }
        finally { try { File.Delete(gecici); } catch (Exception h) when (h is IOException or UnauthorizedAccessException) { } }
    }

    public void Dispose() => _http.Dispose();
}

/// <summary>Açılan yazıları diske kaydeder; kayıtlı yazı internet beklenmeden hemen verilir.</summary>
public sealed class YaziDeposu(SiteIstemcisi istemci, string klasor) : IYaziKaynagi
{
    private static readonly TimeSpan Tazelik = TimeSpan.FromDays(7);

    /// <summary>Eskimiş kayıt arka planda tazelenir; yeni hâli bir sonraki açılışta görünür.</summary>
    public Task SonTazeleme { get; private set; } = Task.CompletedTask;

    private string Dosya(int id) => Path.Combine(klasor, $"{id}.json");

    public async Task<Yazi> YaziAl(int id, CancellationToken iptal = default)
    {
        if (EkBolum.SohbetGunu(id) is { } gun) return await SohbetAl(id, gun, iptal);
        if (Kayitli(id) is not { } kayitli) return await Indir(id, iptal);
        if (DateTime.UtcNow - File.GetLastWriteTimeUtc(Dosya(id)) > Tazelik) SonTazeleme = Tazele(id);
        return kayitli;
    }

    /// <summary>Site yalnızca bugünün sohbetini verir. Gün içinde değişebildiğinden önce siteye bakılır; geçmiş günler kayıttan gelir.</summary>
    private async Task<Yazi> SohbetAl(int id, DateOnly gun, CancellationToken iptal)
    {
        var kayitli = Kayitli(id);
        if (gun != DateOnly.FromDateTime(DateTime.Now)) return kayitli ?? throw new SayfaYokException(EkBolum.Adres(id));
        try { return await Indir(id, iptal); }
        catch (Exception h) when (kayitli is not null && !iptal.IsCancellationRequested
            && h is HttpRequestException or TaskCanceledException or YapiDegismisException or SayfaYokException or DisAdresException) { return kayitli!; }
    }

    private async Task Tazele(int id)
    {
        try { await Indir(id, default); }
        catch (Exception h) when (h is HttpRequestException or TaskCanceledException or ObjectDisposedException
                                      or YapiDegismisException or SayfaYokException or DisAdresException) { }
    }

    private async Task<Yazi> Indir(int id, CancellationToken iptal)
    {
        var yazi = EkBolum.Coz(await istemci.SayfaAl(EkBolum.Adres(id), iptal), id);
        // Kaydedilememesi okumaya engel değildir.
        try { GuvenliYaz(Dosya(id), JsonSerializer.Serialize(yazi)); }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
        return yazi;
    }

    public Yazi? Kayitli(int id)
    {
        try
        {
            return File.Exists(Dosya(id)) && JsonSerializer.Deserialize<Yazi>(File.ReadAllText(Dosya(id))) is { } y
                ? Ayristirici.VideolariBelirle(y) : null;
        }
        catch (Exception h) when (h is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }

    public IEnumerable<(int Id, string Dosya, DateTime Zaman)> Kayitlilar()
    {
        var d = new DirectoryInfo(klasor);
        if (!d.Exists) yield break;
        foreach (var f in d.EnumerateFiles("*.json"))
            if (int.TryParse(Path.GetFileNameWithoutExtension(f.Name), out int id)) yield return (id, f.FullName, f.LastWriteTimeUtc);
    }

    /// <summary>Yalnızca bu uygulamanın kaydettiği yazıları siler.</summary>
    public int KayitlilariSil()
    {
        int n = 0;
        foreach (var k in Kayitlilar().ToList())
            try { File.Delete(k.Dosya); n++; }
            catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
        return n;
    }

    /// <summary>
    /// Kayıtlı olmayan yazıları indirir. Aynı anda iki istek gider ve aralarında beklenir. Yarıda kalırsa
    /// sonraki çağrı kaldığı yerden sürer. Sitede açılamayan yazılar atlanır; bağlantı koparsa hata verir.
    /// </summary>
    public async Task<(int Indirilen, int Atlanan)> TumunuIndir(IEnumerable<int> nolar, IProgress<(int Biten, int Toplam)>? ilerleme,
        int beklemeMs = 250, CancellationToken iptal = default)
    {
        var olan = Kayitlilar().Select(k => k.Id).ToHashSet();
        var eksik = nolar.Where(n => !olan.Contains(n)).ToList();
        int biten = 0, atlanan = 0, artArda = 0;
        await Parallel.ForEachAsync(eksik, new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = iptal }, async (id, ct) =>
        {
            await Task.Delay(beklemeMs, ct);
            try { await Indir(id, ct); Interlocked.Exchange(ref artArda, 0); }
            catch (Exception h) when (h is SayfaYokException or DisAdresException or YapiDegismisException) { Interlocked.Increment(ref atlanan); }
            // Sitede hata veren tek bir sayfa geri kalan binlercesini durdurmasın; arka arkaya geliyorsa sorun sitededir.
            catch (HttpRequestException h) when (h.StatusCode >= HttpStatusCode.InternalServerError && Interlocked.Increment(ref artArda) < 5) { Interlocked.Increment(ref atlanan); }
            int simdi = Interlocked.Increment(ref biten);
            ilerleme?.Report((simdi, eksik.Count));
        });
        return (biten - atlanan, atlanan);
    }

    /// <param name="kalici">Elektrik kesilse de kaybolmasın diye diske işlenmesi beklensin.</param>
    internal static void GuvenliYaz(string dosya, string icerik, bool kalici = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dosya)!);
        var gecici = dosya + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var f = File.Create(gecici))
            {
                f.Write(Encoding.UTF8.GetBytes(icerik));
                f.Flush(kalici);
            }
            File.Move(gecici, dosya, true);
        }
        catch { try { File.Delete(gecici); } catch (Exception h) when (h is IOException or UnauthorizedAccessException) { } throw; }
    }
}
