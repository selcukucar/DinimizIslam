namespace IslamiBilgiler.Cekirdek;

/// <summary>Uygulamanın adı değişmeden önceki ayarları, yer imlerini ve indirilenleri yeni adın klasörüne taşır.</summary>
public static class VeriGecisi
{
    private const string Asil = "kullanici.json";

    /// <summary>Taşınacak eski veri var ve yeni uygulama henüz kullanılmamış.</summary>
    public static bool Gerek(string eski, string yeni) => File.Exists(Path.Combine(eski, Asil)) && !File.Exists(Path.Combine(yeni, Asil));

    /// <returns>Taşındıysa doğru. Yarım kalırsa yeniden çağrılınca kaldığı yerden sürer.</returns>
    public static bool Tasi(string eski, string yeni)
    {
        try
        {
            if (!Directory.Exists(yeni)) { Directory.Move(eski, yeni); return true; }
            foreach (var d in Directory.GetDirectories(eski))
                if (Path.Combine(yeni, Path.GetFileName(d)) is var h && !Directory.Exists(h)) Directory.Move(d, h);
            // Ayar dosyası en son taşınır; geçişin bittiğini o gösterir.
            foreach (var f in Directory.GetFiles(eski).OrderBy(f => Path.GetFileName(f) == Asil))
                if (Path.Combine(yeni, Path.GetFileName(f)) is var h && !File.Exists(h)) File.Move(f, h);
            if (!Directory.EnumerateFileSystemEntries(eski).Any()) Directory.Delete(eski);
            return true;
        }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { return false; }
    }
}
