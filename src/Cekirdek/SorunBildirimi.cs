namespace IslamiBilgiler.Cekirdek;

/// <summary>Projenin GitHub sayfasında doldurulmuş hâlde açılan sorun bildirimi. Uygulama kendisi hiçbir şey göndermez.</summary>
public static class SorunBildirimi
{
    /// <summary>Oturumu açık olmayan kullanıcıda GitHub, 4000 karakteri geçen adresi giriş sayfasından sonra kaybediyor.</summary>
    private const int EnUzunAdres = 3900, EnAz = 150;

    /// <param name="hata">Son beklenmeyen hatanın kaydı; yoksa boş.</param>
    /// <param name="gizli">Bildirimde görünmemesi gerekenler ve yerlerine yazılacaklar; örneğin kullanıcının Windows'taki adı.</param>
    public static string Bilgiler(string surum, string windows, string? hata, IEnumerable<(string Ne, string Yerine)> gizli)
    {
        var b = $"Uygulama sürümü: {surum}\nWindows: {windows}";
        if (!string.IsNullOrWhiteSpace(hata)) b += "\n\nSon hata kaydı:\n" + hata.ReplaceLineEndings("\n").Trim();
        // Uzun olan önce: klasör yolunun içindeki ad ayrıca değişmesin.
        foreach (var (ne, yerine) in gizli.Where(g => g.Ne.Length > 1).OrderByDescending(g => g.Ne.Length))
            b = b.Replace(ne, yerine, StringComparison.OrdinalIgnoreCase);
        return b;
    }

    public static string Govde(string aciklama, string bilgiler) => $"{aciklama.ReplaceLineEndings("\n").Trim()}\n\n```\n{bilgiler}\n```";

    public static string Baslik(string aciklama)
    {
        var ilk = Ayristirici.Temizle(aciklama.Trim().Split('\n')[0]);
        return ilk.Length <= 80 ? ilk : Kisalt(ilk, ilk.LastIndexOf(' ', 79) is var i and > 40 ? i : 79) + "…";
    }

    /// <summary>Adrese sığmayan hata kaydının sonu, yetmezse açıklamanın sonu kesilir.</summary>
    /// <returns>Adres ve bir şeyin kesilip kesilmediği.</returns>
    public static (string Adres, bool Kesildi) Adres(string aciklama, string bilgiler)
    {
        string Yap(string a, string b) => $"{Guncelleme.Proje}/issues/new?title={Uri.EscapeDataString(Baslik(aciklama))}&body={Uri.EscapeDataString(Govde(a, b))}";
        var tam = Yap(aciklama, bilgiler);
        if (tam.Length <= EnUzunAdres) return (tam, false);
        const string not = "\n(Gerisi sığmadı.)";
        foreach (var (metin, yap) in new (string, Func<string, string>)[] { (bilgiler, b => Yap(aciklama, b)), (aciklama, a => Yap(a, Kisalt(bilgiler, EnAz) + not)) })
        {
            int az = EnAz, cok = metin.Length;
            if (cok <= az || yap(Kisalt(metin, az) + not).Length > EnUzunAdres) continue;
            while (cok - az > 1)
            {
                int orta = (az + cok) / 2;
                if (yap(Kisalt(metin, orta) + not).Length <= EnUzunAdres) az = orta; else cok = orta;
            }
            return (yap(Kisalt(metin, az) + not), true);
        }
        return (Yap(Kisalt(aciklama, EnAz) + not, Kisalt(bilgiler, EnAz) + not), true);
    }

    /// <summary>İki parçadan oluşan bir karakteri ortasından bölmez.</summary>
    private static string Kisalt(string s, int n) => s.Length <= n ? s : s[..(char.IsHighSurrogate(s[n - 1]) ? n - 1 : n)];
}
