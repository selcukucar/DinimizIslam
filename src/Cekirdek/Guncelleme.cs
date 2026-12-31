using System.Security.Cryptography;
using System.Text.Json;

namespace IslamiBilgiler.Cekirdek;

/// <param name="Ozet">GitHub'ın dosya için bildirdiği SHA-256 özeti, onaltılık.</param>
public sealed record GuncelDosya(Version Surum, Uri Adres, long Boyut, string Ozet);

/// <summary>GitHub'da yayımlanan son sürüme bakar. İstenirse dosyasını indirip özetini doğrular; çalıştırmaz.</summary>
public sealed class Guncelleme(HttpMessageHandler? isleyici = null)
{
    public const string Proje = "https://github.com/selcukucar/IslamiBilgiler";
    public const string IndirmeSayfasi = Proje + "/releases/latest";
    private const string Bilgi = "https://api.github.com/repos/selcukucar/IslamiBilgiler/releases/latest", DosyaAdi = "IslamiBilgiler.exe";

    /// <returns>Yayımlanmış sürüm yoksa boş döner. Ulaşılamazsa hata verir.</returns>
    public async Task<Version?> SonSurum(CancellationToken iptal)
    {
        using var http = new HttpClient(isleyici ?? new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("IslamiBilgilerMasaustu");
        // Sayfa son sürümün adresine yönlenir; numarası oradan okunur ve sayfanın kendisi indirilmez.
        using var yanit = await http.GetAsync(IndirmeSayfasi, HttpCompletionOption.ResponseHeadersRead, iptal);
        if ((int)yanit.StatusCode is >= 429 or 403) yanit.EnsureSuccessStatusCode();
        return Oku(yanit.Headers.Location);
    }

    /// <summary>Son sürümün dosyasını bulur. Yalnız projenin kendi adresindeki, özeti bilinen dosya kabul edilir.</summary>
    /// <exception cref="InvalidDataException">Sürümde uygun dosya yok.</exception>
    public async Task<GuncelDosya> Dosya(CancellationToken iptal)
    {
        using var http = Istemci(TimeSpan.FromSeconds(20));
        try
        {
            using var j = JsonDocument.Parse(await http.GetStringAsync(Bilgi, iptal));
            var r = j.RootElement;
            const string onek = "sha256:";
            foreach (var d in r.GetProperty("assets").EnumerateArray())
                if (d.GetProperty("name").GetString() == DosyaAdi && Version.TryParse(r.GetProperty("tag_name").GetString()?.TrimStart('v'), out var s)
                    && d.GetProperty("digest").GetString() is { Length: 71 } ozet && ozet.StartsWith(onek, StringComparison.Ordinal)
                    && d.GetProperty("browser_download_url").GetString() is { } adres && adres.StartsWith(Proje + "/releases/download/", StringComparison.OrdinalIgnoreCase))
                    return new(Uclu(s), new(adres), d.GetProperty("size").GetInt64(), ozet[onek.Length..]);
        }
        catch (Exception h) when (h is JsonException or KeyNotFoundException or InvalidOperationException) { throw new InvalidDataException("Sürüm bilgisi okunamadı.", h); }
        throw new InvalidDataException("Sürümde uygun dosya yok.");
    }

    /// <summary>Dosyayı indirir; özeti tutmayan dosya asıl adını almaz. Daha önce eksiksiz indiyse yeniden indirmez.</summary>
    public async Task Indir(GuncelDosya d, string hedef, Action<int>? yuzde, CancellationToken iptal)
    {
        if (File.Exists(hedef))
            await using (var f = File.OpenRead(hedef))
                if (f.Length == d.Boyut && Uygun(await SHA256.HashDataAsync(f, iptal), d)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(hedef)!);
        var gecici = hedef + ".indiriliyor";
        for (int deneme = 1; ; deneme++)
            try { await IndirBir(d, gecici, yuzde, iptal); File.Move(gecici, hedef, true); return; }
            catch (HttpRequestException) when (deneme < 3) { await Task.Delay(TekrarMs * deneme, iptal); }
            finally { try { File.Delete(gecici); } catch (Exception h) when (h is IOException or UnauthorizedAccessException) { } }
    }

    /// <summary>Denemelerde beklememek için.</summary>
    public int TekrarMs { get; init; } = 2000;

    private async Task IndirBir(GuncelDosya d, string gecici, Action<int>? yuzde, CancellationToken iptal)
    {
        using var http = Istemci(Timeout.InfiniteTimeSpan);
        using var ozet = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var sure = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        long inen = 0;
        await using (var dosya = File.Create(gecici))
        {
            // Bağlantı sessizce takılırsa sonsuza kadar beklenmesin.
            async Task<T> Bekle<T>(Func<Task<T>> is_)
            {
                sure.CancelAfter(TimeSpan.FromSeconds(30));
                try { return await is_(); }
                catch (Exception h) when (h is IOException or OperationCanceledException && !iptal.IsCancellationRequested) { throw new HttpRequestException("Bağlantı koptu.", h); }
            }
            using var yanit = await Bekle(() => http.GetAsync(d.Adres, HttpCompletionOption.ResponseHeadersRead, sure.Token));
            yanit.EnsureSuccessStatusCode();
            await using var kaynak = await Bekle(() => yanit.Content.ReadAsStreamAsync(sure.Token));
            var tampon = new byte[81920];
            for (int n, son = -1; (n = await Bekle(() => kaynak.ReadAsync(tampon, sure.Token).AsTask())) > 0;)
            {
                if ((inen += n) > d.Boyut) break;
                ozet.AppendData(tampon, 0, n);
                await dosya.WriteAsync(tampon.AsMemory(0, n), iptal);
                if ((int)(inen * 100 / d.Boyut) is var y && y != son) yuzde?.Invoke(son = y);
            }
        }
        if (inen < d.Boyut) throw new HttpRequestException("Dosya eksik indi.");
        if (inen > d.Boyut || !Uygun(ozet.GetHashAndReset(), d)) throw new InvalidDataException("İnen dosya yayımlananla aynı değil.");
    }

    private static bool Uygun(byte[] ozet, GuncelDosya d) => Convert.ToHexString(ozet).Equals(d.Ozet, StringComparison.OrdinalIgnoreCase);

    private HttpClient Istemci(TimeSpan sure)
    {
        var http = new HttpClient(isleyici ?? new SocketsHttpHandler(), isleyici is null) { Timeout = sure };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("IslamiBilgilerMasaustu");
        return http;
    }

    /// <summary>".../releases/tag/v1.2" adresinden 1.2.0 çıkarır.</summary>
    public static Version? Oku(Uri? adres)
    {
        const string bas = Proje + "/releases/tag/v";
        return adres is { IsAbsoluteUri: true } && adres.AbsoluteUri.StartsWith(bas, StringComparison.OrdinalIgnoreCase)
            && Version.TryParse(adres.AbsoluteUri[bas.Length..], out var s) ? Uclu(s) : null;
    }

    /// <summary>1.0 ile 1.0.0.0 aynı sürüm sayılsın diye üç haneye indirir.</summary>
    public static Version Uclu(Version s) => new(s.Major, s.Minor, Math.Max(0, s.Build));

    public static string Yaz(Version s) => s.Build > 0 ? s.ToString(3) : s.ToString(2);
}
