using IslamiBilgiler.Arayuz;
using Microsoft.Win32;

namespace IslamiBilgiler.Testler;

public class KurulumTestleri : IDisposable
{
    private readonly string _yer = Directory.CreateTempSubdirectory("kurulum-testi-").FullName;
    private readonly string _kaynak;
    private readonly Kurulum _k;

    public KurulumTestleri()
    {
        _k = new(_yer);
        File.WriteAllBytes(_kaynak = Path.Combine(_yer, "indirilen.exe"), new byte[2048]);
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree($@"Software\IslamiBilgilerDeneme\{Path.GetFileName(_yer)}", false);
        Directory.Delete(_yer, true);
    }

    // Kısayol nesnesi, uygulamadaki gibi arayüz iş parçacığı ister.
    private static T Sta<T>(Func<T> f)
    {
        T s = default!;
        var t = new Thread(() => s = f());
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        return s;
    }

    private string Yol(params string[] p) => Path.Combine([_yer, .. p]);
    private KurulumSonucu Kur(string klasor, bool masaustu = true, bool baslat = true, bool herkes = false) =>
        Sta(() => _k.Kur(_kaynak, "1.0", klasor, masaustu, baslat, herkes));

    [Fact]
    public void Secenekler_uygulanir_ve_kaldirinca_iz_kalmaz()
    {
        var d = Yol("Program", "İslami Bilgiler");
        Assert.Equal(KurulumSonucu.Tamam, Kur(d, masaustu: false));
        Assert.Equal(d, _k.Klasor);
        Assert.True(File.Exists(Path.Combine(d, "IslamiBilgiler.exe")));
        Assert.True(File.Exists(Yol("Kisi", "Baslat", "İslami Bilgiler.lnk")));
        Assert.False(File.Exists(Yol("Kisi", "Masaustu", "İslami Bilgiler.lnk")));

        Assert.Equal(KurulumSonucu.Tamam, _k.Kaldir(false));
        Assert.Null(_k.Klasor);
        Assert.False(Directory.Exists(d));
        Assert.Empty(Directory.GetFiles(Yol("Kisi"), "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Baska_yere_kurulunca_eskisi_silinir_ama_kullanicinin_dosyasi_kalir()
    {
        string a = Yol("A"), b = Yol("B"), c = Yol("C");
        Kur(a);
        File.WriteAllText(Path.Combine(a, "benim.txt"), "x");
        Kur(b);
        Assert.Equal(["benim.txt"], Directory.GetFiles(a).Select(Path.GetFileName));
        // Kişisel kurulumdan bütün kullanıcılara geçiş
        Assert.Equal(KurulumSonucu.Tamam, Kur(c, herkes: true));
        _k.KisiselKurulumuSil(c);
        Assert.Equal((c, false), (_k.Klasor, _k.KuruluMu(false)));
        Assert.False(Directory.Exists(b));
        Assert.Empty(Directory.GetFiles(Yol("Kisi"), "*", SearchOption.AllDirectories));
        // Aynı klasörde kapsam değişirse yeni dosya silinmez.
        Kur(c);
        _k.KisiselKurulumuSil(c);
        Assert.True(File.Exists(Path.Combine(c, "IslamiBilgiler.exe")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Onceki_adiyla_kurulu_olan_yerini_yenisine_birakir(bool herkes)
    {
        var (kapsam, eski) = (herkes ? "Herkes" : "Kisi", Yol("Programlar", "Dinimiz İslam"));
        Directory.CreateDirectory(eski);
        File.WriteAllText(Path.Combine(eski, "DinimizIslam.exe"), "x");
        var kisayol = Yol(kapsam, "Masaustu", "Dinimiz İslam.lnk");
        File.WriteAllText(kisayol, "x");
        using (var a = Registry.CurrentUser.CreateSubKey($@"Software\IslamiBilgilerDeneme\{Path.GetFileName(_yer)}\{kapsam}Eski")) a.SetValue("InstallLocation", eski);
        Assert.Equal((null, eski), (_k.Klasor, _k.EskiKlasor));
        Assert.Equal(Yol("Programlar", "İslami Bilgiler"), _k.OnerilenKlasor);
        Assert.Equal(KurulumSonucu.Tamam, Kur(_k.OnerilenKlasor, herkes: herkes));
        Assert.Equal((Yol("Programlar", "İslami Bilgiler"), null), (_k.Klasor, _k.EskiKlasor));
        Assert.False(Directory.Exists(eski) || File.Exists(kisayol));
        Assert.True(File.Exists(Yol(kapsam, "Masaustu", "İslami Bilgiler.lnk")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Eski_ayarlar_yeni_klasore_tasinir(bool yeniKlasorVar)
    {
        var (eski, yeni) = (Yol("eski"), Yol("yeni"));
        Assert.False(IslamiBilgiler.Cekirdek.VeriGecisi.Gerek(eski, yeni));
        Directory.CreateDirectory(Path.Combine(eski, "yazilar"));
        File.WriteAllText(Path.Combine(eski, "yazilar", "1.json"), "a");
        File.WriteAllText(Path.Combine(eski, "kullanici.json"), "b");
        if (yeniKlasorVar) Directory.CreateDirectory(yeni);
        Assert.True(IslamiBilgiler.Cekirdek.VeriGecisi.Gerek(eski, yeni));
        using (File.Open(Path.Combine(eski, "kullanici.json"), FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.False(IslamiBilgiler.Cekirdek.VeriGecisi.Tasi(eski, yeni));
        Assert.True(IslamiBilgiler.Cekirdek.VeriGecisi.Gerek(eski, yeni));
        Assert.True(IslamiBilgiler.Cekirdek.VeriGecisi.Tasi(eski, yeni));
        Assert.Equal(("a", "b"), (File.ReadAllText(Path.Combine(yeni, "yazilar", "1.json")), File.ReadAllText(Path.Combine(yeni, "kullanici.json"))));
        Assert.False(Directory.Exists(eski) || IslamiBilgiler.Cekirdek.VeriGecisi.Gerek(eski, yeni));
    }

    [Fact]
    public void Elle_silinmis_kurulumun_kisayollari_temizlenir()
    {
        Kur(Yol("A"));
        Directory.Delete(Yol("A"), true);
        Registry.CurrentUser.DeleteSubKeyTree($@"Software\IslamiBilgilerDeneme\{Path.GetFileName(_yer)}\Kisi");
        Kur(Yol("B"), herkes: true);
        _k.KisiselKurulumuSil(Yol("B"));
        Assert.Empty(Directory.GetFiles(Yol("Kisi"), "*", SearchOption.AllDirectories));
        Assert.True(File.Exists(Yol("Herkes", "Masaustu", "İslami Bilgiler.lnk")));
    }

    [Fact]
    public void Dosya_kullanimdaysa_kaldirma_yarim_kalmaz()
    {
        var d = Yol("A");
        Kur(d);
        using (File.Open(Path.Combine(d, "IslamiBilgiler.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(KurulumSonucu.Acik, _k.Kaldir(false));
            Assert.Equal(d, _k.Klasor);
            Assert.True(File.Exists(Yol("Kisi", "Masaustu", "İslami Bilgiler.lnk")));
            Assert.NotEqual(KurulumSonucu.Tamam, Kur(d));
        }
        Assert.Equal(KurulumSonucu.Tamam, _k.Kaldir(false));
    }

    [Theory]
    [InlineData(@"C:\Program Files\İslami Bilgiler", true)]
    [InlineData("", false)]
    [InlineData("Dinimiz", false)]
    [InlineData(@"C:\", false)]
    [InlineData(@"C:\a?b", false)]
    [InlineData(@"\\sunucu\pay\x", false)]
    public void Klasor_denetlenir(string klasor, bool uygun) => Assert.Equal(uygun, Kurulum.KlasorSorunu(klasor) is null);

    [Fact]
    public void Varsayilan_klasor_Program_Files_tir()
    {
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "İslami Bilgiler"), _k.OnerilenKlasor);
        Assert.Equal(@"D:\Programlar\İslami Bilgiler", Kurulum.AltKlasor(@"D:\Programlar"));
        Assert.Equal(@"D:\İslami Bilgiler", Kurulum.AltKlasor(@"D:\İslami Bilgiler"));
    }
}
