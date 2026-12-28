namespace DinimizIslam.Cekirdek;

/// <summary>GitHub'da yayımlanan son sürüme bakar. Dosya indirmez ve çalıştırmaz.</summary>
public sealed class Guncelleme(HttpMessageHandler? isleyici = null)
{
    public const string Proje = "https://github.com/selcukucar/DinimizIslam";
    public const string IndirmeSayfasi = Proje + "/releases/latest";

    /// <returns>Yayımlanmış sürüm yoksa boş döner. Ulaşılamazsa hata verir.</returns>
    public async Task<Version?> SonSurum(CancellationToken iptal)
    {
        using var http = new HttpClient(isleyici ?? new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("DinimizIslamMasaustu");
        // Sayfa son sürümün adresine yönlenir; numarası oradan okunur ve sayfanın kendisi indirilmez.
        using var yanit = await http.GetAsync(IndirmeSayfasi, HttpCompletionOption.ResponseHeadersRead, iptal);
        if ((int)yanit.StatusCode is >= 429 or 403) yanit.EnsureSuccessStatusCode();
        return Oku(yanit.Headers.Location);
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
