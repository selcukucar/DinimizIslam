using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Principal;
using Microsoft.Win32;

namespace IslamiBilgiler.Arayuz;

public enum KurulumSonucu { Tamam = 0, Acik = 2, Yazilamadi = 3, IzinYok = 4, Vazgecildi = 5 }

/// <summary>
/// Uygulamayı seçilen klasöre kurar, kısayolları ve Windows'un "Yüklü uygulamalar" kaydını oluşturur; kaldırınca hepsini siler.
/// Yönetici izniyle kurulan (Program Files) bütün kullanıcılar içindir, izinsiz kurulan yalnız bu kullanıcı için.
/// </summary>
public sealed class Kurulum
{
    public const string Ad = "İslami Bilgiler", DosyaAdi = "IslamiBilgiler.exe";
    // Uygulamanın önceki adı; yalnız o adla yapılmış kurulumu tanıyıp kaldırmak için.
    private const string EskiAd = "Dinimiz İslam", EskiDosya = "DinimizIslam.exe", EskiKayit = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DinimizIslam";
    private const string Kayit = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\IslamiBilgiler";

    private sealed record Kapsam(RegistryKey Kok, string Anahtar, string Baslat, string Masaustu, string Ad = Kurulum.Ad, string DosyaAdi = Kurulum.DosyaAdi)
    {
        public string? Klasor
        {
            get { using var a = Kok.OpenSubKey(Anahtar); return a?.GetValue("InstallLocation") is string { Length: > 0 } k && Path.IsPathFullyQualified(k) ? k : null; }
        }
        public string[] Kisayollar => [Path.Combine(Baslat, Ad + ".lnk"), Path.Combine(Masaustu, Ad + ".lnk")];
    }

    private readonly Kapsam _kisi, _herkes, _eskiKisi, _eskiHerkes;

    /// <param name="deneme">Denemelerde gerçek kısayolların ve kayıtların yerine kullanılacak klasör.</param>
    public Kurulum(string? deneme = null)
    {
        static string K(Environment.SpecialFolder k) => Environment.GetFolderPath(k);
        if (deneme is null)
        {
            _kisi = new(Registry.CurrentUser, Kayit, K(Environment.SpecialFolder.Programs), K(Environment.SpecialFolder.DesktopDirectory));
            _herkes = new(Registry.LocalMachine, Kayit, K(Environment.SpecialFolder.CommonPrograms), K(Environment.SpecialFolder.CommonDesktopDirectory));
            (_eskiKisi, _eskiHerkes) = (Eski(_kisi, EskiKayit), Eski(_herkes, EskiKayit));
            return;
        }
        Kapsam Sahte(string ad) => new(Registry.CurrentUser, $@"Software\IslamiBilgilerDeneme\{Path.GetFileName(deneme)}\{ad}",
            Directory.CreateDirectory(Path.Combine(deneme, ad, "Baslat")).FullName, Directory.CreateDirectory(Path.Combine(deneme, ad, "Masaustu")).FullName);
        (_kisi, _herkes) = (Sahte("Kisi"), Sahte("Herkes"));
        (_eskiKisi, _eskiHerkes) = (Eski(_kisi, _kisi.Anahtar + "Eski"), Eski(_herkes, _herkes.Anahtar + "Eski"));
        static Kapsam Eski(Kapsam k, string anahtar) => k with { Anahtar = anahtar, Ad = EskiAd, DosyaAdi = EskiDosya };
    }

    public static Kurulum Varsayilan { get; } = new(Environment.GetEnvironmentVariable("DINIMIZ_KURULUM"));

    /// <summary>Kurulu olduğu klasör; kurulu değilse boş.</summary>
    public string? Klasor => _herkes.Klasor ?? _kisi.Klasor;

    /// <summary>Önceki adıyla kurulu olduğu klasör; yoksa boş.</summary>
    public string? EskiKlasor => _eskiHerkes.Klasor ?? _eskiKisi.Klasor;

    public bool KuruludanCalisiyor => Path.GetDirectoryName(Environment.ProcessPath) is { } d && (Ayni(d, _herkes.Klasor) || Ayni(d, _kisi.Klasor));

    /// <summary>Daha önce kurulduğu yer; ilk kurulumda Program Files.</summary>
    public string OnerilenKlasor
    {
        get
        {
            // Önceki adıyla kullanıcının seçtiği bir yere kurulmuşsa yenisi onun yanına önerilir.
            if ((Klasor ?? (EskiKlasor is { } e && Path.GetFileName(e) == EskiAd ? Path.Combine(Path.GetDirectoryName(e)!, Ad) : null)) is { } k) return k;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Ad);
        }
    }

    private static bool Ayni(string a, string? b) => b is not null
        && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    public static bool Yonetici
    {
        get { using var k = WindowsIdentity.GetCurrent(); return new WindowsPrincipal(k).IsInRole(WindowsBuiltInRole.Administrator); }
    }

    /// <summary>Gözat penceresinde seçilen yerin içinde uygulamanın kendi klasörü kullanılır.</summary>
    public static string AltKlasor(string secilen) =>
        string.Equals(Path.GetFileName(secilen), Ad, StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(secilen, DosyaAdi)) ? secilen : Path.Combine(secilen, Ad);

    /// <summary>Klasöre kurulamıyorsa nedenini söyler; uygunsa boş döner.</summary>
    public static string? KlasorSorunu(string klasor)
    {
        if (klasor.Length == 0) return "Kurulacak klasörü yazın ya da Gözat ile seçin.";
        if (!Path.IsPathFullyQualified(klasor) || klasor.StartsWith(@"\\") || klasor[2..].IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0)
            return @"Klasörü sürücüsüyle birlikte tam yazın. Örneğin C:\Program Files\İslami Bilgiler.";
        var kok = Path.GetPathRoot(klasor)!;
        if (!Directory.Exists(kok)) return $"{kok} sürücüsü bulunamadı.";
        if (Ayni(klasor, kok)) return "Doğrudan sürücüye kurulamaz. Bir klasör adı ekleyin.";
        return File.Exists(klasor) ? "Bu adda bir dosya var. Başka bir klasör seçin." : null;
    }

    /// <summary>Bu klasöre kurmak için Windows'tan yönetici izni istenmeli mi?</summary>
    public bool IzinGerek(string klasor) => !Yonetici && ((_herkes.Klasor ?? _eskiHerkes.Klasor) is not null && _herkes.Kok == Registry.LocalMachine || !Yazilabilir(klasor));

    private static bool Yazilabilir(string klasor)
    {
        var d = klasor;
        while (!Directory.Exists(d)) if ((d = Path.GetDirectoryName(d)) is null) return false;
        try { using (File.Create(Path.Combine(d, Guid.NewGuid().ToString("N") + ".tmp"), 1, FileOptions.DeleteOnClose)) { } return true; }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { return false; }
    }

    public KurulumSonucu Kur(string kaynak, string surum, string klasor, bool masaustu, bool baslat, bool herkes)
    {
        var s = YeniyiKur(kaynak, surum, klasor, masaustu, baslat, herkes);
        // Önceki adıyla kurulmuş olan ancak yenisi yerine geçince silinir.
        if (s == KurulumSonucu.Tamam) Dene(() => KapsamiSil(herkes ? _eskiHerkes : _eskiKisi, null));
        return s;
    }

    private KurulumSonucu YeniyiKur(string kaynak, string surum, string klasor, bool masaustu, bool baslat, bool herkes) => Dene(() =>
    {
        var k = herkes ? _herkes : _kisi;
        Directory.CreateDirectory(klasor);
        var hedef = Path.Combine(klasor, DosyaAdi);
        if (!Ayni(kaynak, hedef))
        {
            var gecici = hedef + ".yeni";
            try { File.Copy(kaynak, gecici, true); File.Move(gecici, hedef, true); }
            finally { File.Delete(gecici); }
        }
        // Önceki kurulum başka yerdeyse ortada iki kopya kalmasın.
        if (k.Klasor is { } eski && !Ayni(eski, klasor)) DosyalariSil(eski, DosyaAdi);
        foreach (var l in k.Kisayollar) File.Delete(l);
        if (baslat) KisayolYap(k.Kisayollar[0], hedef);
        if (masaustu) KisayolYap(k.Kisayollar[1], hedef);
        using var a = k.Kok.CreateSubKey(k.Anahtar);
        a.SetValue("DisplayName", Ad);
        a.SetValue("DisplayVersion", surum);
        a.SetValue("Publisher", "Selçuk Uçar");
        a.SetValue("DisplayIcon", hedef);
        a.SetValue("InstallLocation", klasor);
        a.SetValue("UninstallString", $"\"{hedef}\" --kaldir");
        a.SetValue("NoModify", 1);
        a.SetValue("NoRepair", 1);
        a.SetValue("EstimatedSize", (int)(new FileInfo(hedef).Length / 1024));
    });

    /// <summary>Bu dosyanın yerine yenisini koymak için yönetici izni gerekir mi?</summary>
    public bool GuncellemekIcinIzinGerek(string hedef) => !Yonetici && !Yazilabilir(Path.GetDirectoryName(hedef)!);

    /// <summary>Çalışan uygulamanın dosyasını yenisiyle değiştirir. Kurulu olansa Windows'taki sürüm bilgisi de yenilenir.</summary>
    public KurulumSonucu Guncelle(string kaynak, string hedef, string surum)
    {
        if (!File.Exists(hedef)) return KurulumSonucu.Yazilamadi;
        KurulumSonucu s;
        // Kapanan uygulamanın dosyası birkaç saniye daha kilitli kalabilir.
        for (int i = 0; ; i++, Thread.Sleep(500))
        {
            s = Dene(() =>
            {
                var gecici = hedef + ".yeni";
                try { File.Copy(kaynak, gecici, true); File.Move(gecici, hedef, true); }
                finally { File.Delete(gecici); }
            });
            if (s is not (KurulumSonucu.Acik or KurulumSonucu.IzinYok) || i >= 10) break;
        }
        if (s != KurulumSonucu.Tamam) return s;
        // Dosya değişti; yalnızca kayıt yazılamadıysa güncelleme başarısız sayılmaz.
        foreach (var k in new[] { _kisi, _herkes })
            if (Ayni(Path.GetDirectoryName(hedef)!, k.Klasor)) Dene(() =>
            {
                using var a = k.Kok.CreateSubKey(k.Anahtar);
                a.SetValue("DisplayVersion", surum);
                a.SetValue("EstimatedSize", (int)(new FileInfo(hedef).Length / 1024));
            });
        return s;
    }

    /// <summary>
    /// Bütün kullanıcılar için kurulduktan sonra bu kullanıcının eski kurulumunu siler. Klasörü elle silinmiş bir
    /// kurulumdan kalan, hiçbir şey açmayan kısayollar da gider.
    /// </summary>
    public void KisiselKurulumuSil(string? haric)
    {
        Dene(() => KapsamiSil(_kisi, haric));
        Dene(() => KapsamiSil(_eskiKisi, null));
    }

    /// <summary>Kaldırmak için yönetici izni gerekir mi? Bütün kullanıcılar için kurulmuşsa gerekir.</summary>
    public bool KaldirmakIcinIzinGerek => !Yonetici && _herkes.Klasor is not null && _herkes.Kok == Registry.LocalMachine;

    public KurulumSonucu Kaldir(bool herkes) => Dene(() => KapsamiSil(herkes ? _herkes : _kisi, null));

    public bool KuruluMu(bool herkes) => (herkes ? _herkes : _kisi).Klasor is not null;

    // Önce dosya silinir: uygulama açıksa hiçbir şey yarım kalmaz, kayıt durur ve kaldırma yeniden denenebilir.
    private static void KapsamiSil(Kapsam k, string? haric)
    {
        if (k.Klasor is { } d && (haric is null || !Ayni(d, haric))) DosyalariSil(d, k.DosyaAdi);
        foreach (var l in k.Kisayollar) File.Delete(l);
        k.Kok.DeleteSubKeyTree(k.Anahtar, false);
    }

    private static void DosyalariSil(string klasor, string ad)
    {
        var dosya = Path.Combine(klasor, ad);
        for (int i = 0; File.Exists(dosya); i++)
            try { File.Delete(dosya); }
            // Kaldırmayı başlatan süreç o sırada kapanıyor olabilir.
            catch (Exception h) when (h is IOException or UnauthorizedAccessException && i < 20) { Thread.Sleep(250); }
        // Yalnızca boşsa silinir; kullanıcının oraya koyduğu bir şey varsa kalır.
        try { Directory.Delete(klasor, false); } catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
    }

    private static KurulumSonucu Dene(Action is_)
    {
        try { is_(); return KurulumSonucu.Tamam; }
        catch (UnauthorizedAccessException) { return KurulumSonucu.IzinYok; }
        catch (System.Security.SecurityException) { return KurulumSonucu.IzinYok; }
        catch (IOException h) when ((h.HResult & 0xFFFF) is 32 or 33) { return KurulumSonucu.Acik; }
        catch (Exception h) when (h is IOException or COMException) { return KurulumSonucu.Yazilamadi; }
    }

    /// <summary>Kurulu dosyadan çalışan, bundan başka bir uygulama var mı?</summary>
    public bool KuruluAcik()
    {
        foreach (var p in new[] { DosyaAdi, EskiDosya }.SelectMany(a => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(a))))
            using (p)
                try { if (p.Id != Environment.ProcessId && Path.GetDirectoryName(p.MainModule?.FileName) is { } d && new[] { _kisi, _herkes, _eskiKisi, _eskiHerkes }.Any(k => Ayni(d, k.Klasor))) return true; }
                catch (Exception h) when (h is Win32Exception or InvalidOperationException) { }
        return false;
    }

    /// <summary>Bu dosyayı yönetici izniyle yeniden başlatıp işi ona yaptırır; izni Windows sorar.</summary>
    public static async Task<KurulumSonucu> IzinleYap(params string[] args)
    {
        var b = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        foreach (var a in args) b.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(b)!;
            await p.WaitForExitAsync();
            return Enum.IsDefined((KurulumSonucu)p.ExitCode) ? (KurulumSonucu)p.ExitCode : KurulumSonucu.Yazilamadi;
        }
        catch (Win32Exception h) { return h.NativeErrorCode == 1223 ? KurulumSonucu.Vazgecildi : KurulumSonucu.IzinYok; }
    }

    private static void KisayolYap(string dosya, string hedef)
    {
        var b = (IShellLinkW)new ShellLink();
        b.SetPath(hedef);
        b.SetWorkingDirectory(Path.GetDirectoryName(hedef)!);
        b.SetDescription("dinimizislam.com yazılarını okur ve seslerini çalar");
        ((IPersistFile)b).Save(dosya, true);
        Marshal.FinalReleaseComObject(b);
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath(nint a, int b, nint c, uint d);
        void GetIDList(out nint a);
        void SetIDList(nint a);
        void GetDescription(nint a, int b);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetWorkingDirectory(nint a, int b);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetArguments(nint a, int b);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetHotkey(out short a);
        void SetHotkey(short a);
        void GetShowCmd(out int a);
        void SetShowCmd(int a);
        void GetIconLocation(nint a, int b, out int c);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string a, int b);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string a, uint b);
        void Resolve(nint a, uint b);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string a);
    }
}
