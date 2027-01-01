using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

public partial class App : Application
{
    private TekPencere? _tek;
    private int _hataSayisi;

    /// <summary>Uygulamanın her şeyi sakladığı klasör.</summary>
    public static string VeriKlasoru { get; } = Environment.GetEnvironmentVariable("DINIMIZ_VERI") ?? System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IslamiBilgiler");

    /// <summary>Öngörülmeyen bir hata pencereyi sessizce kapatmasın. Ayrıntı dosyaya yazılır; art arda gelirse kapanmasına izin verilir.</summary>
    private void Beklenmeyen(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            System.IO.Directory.CreateDirectory(VeriKlasoru);
            System.IO.File.WriteAllText(System.IO.Path.Combine(VeriKlasoru, "hata.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}, sürüm {Guncelleme.Yaz(typeof(App).Assembly.GetName().Version!)}\r\n{e.Exception}");
        }
        catch (Exception h) when (h is System.IO.IOException or UnauthorizedAccessException) { }
        if (++_hataSayisi > 3) return;
        e.Handled = true;
        if (MainWindow is not { IsLoaded: true })
        {
            MessageBox.Show($"İslami Bilgiler açılamadı. Hatanın ayrıntısı şu dosyada: {System.IO.Path.Combine(VeriKlasoru, "hata.txt")}\n\n{e.Exception.GetBaseException().Message}",
                "İslami Bilgiler", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        var ileti = $"Beklenmeyen bir hata oluştu, son işlem tamamlanamamış olabilir. Uygulamayı kullanmaya devam edebilirsiniz. Yardım menüsündeki Sorun bildir ile bize yazabilirsiniz.\n\n{e.Exception.Message}";
        // Ekran okuyucuların tam okuduğu kendi penceremiz; o da açılamazsa Windows'unki.
        try { Soru.Bildir(Windows.OfType<Window>().LastOrDefault(p => p.IsActive) ?? MainWindow, ileti); }
        catch (Exception) { MessageBox.Show(ileti, "İslami Bilgiler", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tek?.Dispose();
        if (KapanincaAc is { } d && !OturumKapaniyor) Baslat(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(d, KapanincaArg) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(d) }));
        base.OnExit(e);
    }

    /// <summary>Başlatılan uygulama kendi penceresini öne getirebilsin.</summary>
    private static void Baslat(System.Diagnostics.Process? surec)
    {
        using (surec) if (surec is not null) TekPencere.OneGecebilir(surec.Id);
    }

    /// <summary>Kurulan uygulama; bu pencere kapanınca başlatılır.</summary>
    public string? KapanincaAc { get; set; }
    public string[] KapanincaArg { get; set; } = [];

    /// <summary>Açılışta söylenecek ilk söz: güncelleme ya da ad değişikliği. Yoksa boş.</summary>
    public string Karsilama { get; private set; } = "";

    /// <summary>Windows kapanıyor ya da oturum kapatılıyor; soru sorulmaz.</summary>
    public bool OturumKapaniyor { get; private set; }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        OturumKapaniyor = true;
        base.OnSessionEnding(e);
    }

    // ---- Ad değişikliği ----

    /// <returns>Kullanıcı vazgeçerse yanlış; uygulama açılmaz ki eski ayarların yerine boş bir dosya yazılmasın.</returns>
    private bool EskiVeriyiTasi()
    {
        var eski = Environment.GetEnvironmentVariable("DINIMIZ_VERI") is { } deneme ? deneme + ".eski"
            : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DinimizIslam");
        if (!VeriGecisi.Gerek(eski, VeriKlasoru)) return true;
        ShutdownMode = ShutdownMode.OnExplicitShutdown; // Soru penceresi kapanınca uygulama bitmesin.
        while (true)
        {
            bool acik = TekPencere.EskisiAcik(eski);
            if (!acik && VeriGecisi.Tasi(eski, VeriKlasoru)) break;
            if (!Soru.Sor(null, "Dinimiz İslam uygulamasının yeni adı İslami Bilgiler. Ayarlarınız ve yer imleriniz buraya taşınacak. "
                + (acik ? "Önce açık olan Dinimiz İslam penceresini kapatın" : "Ama şu anda taşınamadı. Eski uygulama açıksa kapatın") + ", sonra Yeniden dene düğmesine basın.", "_Yeniden dene", "_Vazgeç", true)) return false;
        }
        ShutdownMode = ShutdownMode.OnLastWindowClose;
        Karsilama = "Uygulamanın yeni adı İslami Bilgiler. Ayarlarınız ve yer imleriniz taşındı. ";
        return true;
    }

    // ---- Güncelleme ----

    /// <summary>İndirilen yeni sürümün durduğu dosya.</summary>
    public static string YeniDosya => System.IO.Path.Combine(VeriKlasoru, "guncelleme", Kurulum.DosyaAdi);

    /// <summary>İndirilmiş, kurulmayı bekleyen sürüm; yoksa boş.</summary>
    public static Version? InenSurum => System.IO.File.Exists(YeniDosya)
        && Version.TryParse(System.Diagnostics.FileVersionInfo.GetVersionInfo(YeniDosya).FileVersion, out var v) ? Guncelleme.Uclu(v) : null;

    private static bool Suruyor(int surec)
    {
        try { using var p = System.Diagnostics.Process.GetProcessById(surec); return true; }
        catch (ArgumentException) { return false; }
    }

    /// <summary>Yeni sürümün dosyası, eski uygulamanın kapanmasını bekleyip onun yerine geçer. Gerekirse yönetici izniyle çalışır.</summary>
    private static async Task<KurulumSonucu> GuncellemeyiYap(string hedef, int eski)
    {
        for (int i = 0; Suruyor(eski); i++) { if (i > 300) return KurulumSonucu.Acik; await Task.Delay(200); }
        return Kurulum.Varsayilan.Guncelle(Environment.ProcessPath!, hedef, Guncelleme.Yaz(typeof(App).Assembly.GetName().Version!));
    }

    /// <summary>
    /// Dosyayı değiştiren süreç bitince uygulamayı açar. O süreç yönetici izniyle çalışmış olabilir; uygulama izinsiz açılsın diye bu ayrıdır.
    /// Sonucu, izinli sürecin çıkış kodu her zaman okunamadığından, dosyanın sürümünden anlar.
    /// </summary>
    private static async Task GuncellemedenSonraAc(string hedef, int yapan)
    {
        while (Suruyor(yapan)) await Task.Delay(200);
        static string? S(string d) => System.IO.File.Exists(d) ? System.Diagnostics.FileVersionInfo.GetVersionInfo(d).FileVersion : null;
        bool oldu = S(hedef) == S(Environment.ProcessPath!);
        if (!oldu) Soru.Bildir(null, "Güncelleme kurulamadı. Uygulamanın başka bir penceresi açık olabilir. Şimdi önceki sürüm açılacak; sonra yeniden deneyebilirsiniz.");
        if (System.IO.File.Exists(hedef))
            Baslat(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(hedef, oldu ? ["--guncellendi"] : []) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(hedef) }));
    }

    /// <summary>Kurulmuş güncellemenin indirilen dosyasını siler; kurulmayı bekleyen daha yeni sürüme dokunmaz.</summary>
    private static async Task GuncellemeArtiginiSil()
    {
        for (int i = 0; i < 5 && System.IO.File.Exists(YeniDosya); i++)
            try
            {
                if (InenSurum is { } v && v > Guncelleme.Uclu(typeof(App).Assembly.GetName().Version!)) return;
                System.IO.File.Delete(YeniDosya);
                System.IO.Directory.Delete(System.IO.Path.GetDirectoryName(YeniDosya)!);
            }
            // Bu uygulamayı açan süreç o sırada kapanıyor olabilir.
            catch (Exception h) when (h is System.IO.IOException or UnauthorizedAccessException) { await Task.Delay(2000); }
    }

    // ---- Kaldırma ----

    /// <summary>
    /// Çalışan dosya kendini silemez. Kurulu dosya, kendini geçici klasöre kopyalayıp işi ona bırakır; soru ve sonuç oradan gösterilir.
    /// </summary>
    private static async Task Kaldir()
    {
        var k = Kurulum.Varsayilan;
        if (k.KuruludanCalisiyor)
        {
            var yer = System.IO.Directory.CreateTempSubdirectory("IslamiBilgiler-kaldir-").FullName;
            var kopya = System.IO.Path.Combine(yer, Kurulum.DosyaAdi);
            System.IO.File.Copy(Environment.ProcessPath!, kopya);
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(kopya, "--kaldir") { UseShellExecute = false, WorkingDirectory = yer });
            if (p is not null) TekPencere.OneGecebilir(p.Id);
            return;
        }
        try
        {
            if (k.Klasor is null) { Soru.Bildir(null, "İslami Bilgiler bu bilgisayarda kurulu değil."); return; }
            if (!Soru.Sor(null, "İslami Bilgiler bu bilgisayardan kaldırılsın mı? Ayarlarınız, yer imleriniz ve indirdikleriniz silinmez.", "_Kaldır", "_Vazgeç")) return;
            // Kurulu dosyayı başlatan süreç kapanmış olmalı; hâlâ açık olan, uygulamanın kendisidir.
            while (k.KuruluAcik())
                if (!Soru.Sor(null, "İslami Bilgiler şu anda açık. Kapatın, sonra Yeniden dene düğmesine basın.", "_Yeniden dene", "_Vazgeç", true)) return;
            var s = KurulumSonucu.Tamam;
            if (k.KuruluMu(true)) s = k.KaldirmakIcinIzinGerek ? await Kurulum.IzinleYap("--kaldir-yap") : k.Kaldir(true);
            if (s == KurulumSonucu.Tamam && k.KuruluMu(false)) s = k.Kaldir(false);
            Soru.Bildir(null, s switch
            {
                KurulumSonucu.Tamam => "İslami Bilgiler kaldırıldı.",
                KurulumSonucu.Vazgecildi => "Yönetici izni verilmedi. İslami Bilgiler kaldırılmadı.",
                KurulumSonucu.Acik or KurulumSonucu.IzinYok => "Kaldırılamadı. Uygulama açık olabilir; kapatıp yeniden deneyin.",
                _ => "Kaldırılamadı. Bilgisayarı yeniden başlatıp yeniden deneyin."
            });
        }
        finally { GeciciKopyayiSil(); }
    }

    private static void GeciciKopyayiSil()
    {
        var yer = System.IO.Path.GetDirectoryName(Environment.ProcessPath)!;
        if (!System.IO.Path.GetFileName(yer).StartsWith("IslamiBilgiler-kaldir-", StringComparison.Ordinal)) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            $"/d /c \"ping -n 4 127.0.0.1 >nul & del /q \"{Environment.ProcessPath}\" & rd \"{yer}\"\"")
        { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = System.IO.Path.GetTempPath() })?.Dispose();
    }

    /// <summary>Kurulum ve kaldırma için verilen komutlar; ana pencere açılmaz.</summary>
    private async Task<int> Komut(string[] a)
    {
        var k = Kurulum.Varsayilan;
        switch (a[0])
        {
            case "--kur-yap" when a.Length == 4:
                return (int)k.Kur(Environment.ProcessPath!, Guncelleme.Yaz(typeof(App).Assembly.GetName().Version!), a[1], a[2] == "1", a[3] == "1", true);
            case "--guncelle-yap" when a.Length == 3 && int.TryParse(a[2], out int eski): return (int)await GuncellemeyiYap(a[1], eski);
            case "--guncelle-ac" when a.Length == 3 && int.TryParse(a[2], out int yapan): await GuncellemedenSonraAc(a[1], yapan); return 0;
            case "--guncelle-yap" or "--guncelle-ac" or "--kur-yap": return (int)KurulumSonucu.Yazilamadi;
            case "--kaldir-yap": return (int)k.Kaldir(true);
            default: await Kaldir(); return 0;
        }
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = tr;
        // Bazı bilgisayarlarda ekran kartıyla çizimde pencere boş kalıyor; metin için yazılımla çizim yeterli.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        DispatcherUnhandledException += Beklenmeyen;
        if (e.Args is ["--kaldir" or "--kaldir-yap" or "--kur-yap" or "--guncelle-yap" or "--guncelle-ac", ..])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown; // Arka arkaya pencereler açılır; ilki kapanınca bitmesin.
            Shutdown(await Komut(e.Args));
            return;
        }
        _tek = new TekPencere(VeriKlasoru);
        if (!_tek.Ilk)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (TekPencere.BaskaKopyaAcik())
                Soru.Bildir(null, "İslami Bilgiler'in başka bir kopyası zaten açık. Bunu kullanmak için önce açık olanı kapatın.");
            else _tek.OtekiniCagir();
            Shutdown();
            return;
        }
        if (!EskiVeriyiTasi()) { Shutdown(); return; }
        _tek.Dinle(() => Dispatcher.BeginInvoke(() =>
        {
            if (MainWindow is not { } p) return;
            if (p.WindowState == WindowState.Minimized) p.WindowState = WindowState.Normal;
            p.Activate();
        }));
        // Klavyeyle açılan sağ tık menüsünde WPF ya hiçbir satırı ya da fare işaretçisinin altındakini seçiyor; ilk satır seçilir.
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ContextMenu), System.Windows.Controls.ContextMenu.OpenedEvent,
            new RoutedEventHandler((o, _) =>
            {
                if (System.Windows.Input.InputManager.Current.MostRecentInputDevice is not System.Windows.Input.KeyboardDevice) return;
                var m = (System.Windows.Controls.ContextMenu)o;
                // Duran işaretçi menünün altında kalırsa seçimi çalmasın: fare gerçekten oynayana kadar yok sayılır.
                GetCursorPos(out var ilk);
                FareyeAcik(false);
                void FareyeAcik(bool acik) { foreach (var x in m.Items.OfType<UIElement>()) x.IsHitTestVisible = acik; }
                var bekle = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                bekle.Tick += (_, _) =>
                {
                    if (m.IsOpen && GetCursorPos(out var simdi) && simdi == ilk) return;
                    FareyeAcik(true);
                    bekle.Stop();
                };
                bekle.Start();
                m.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,
                    () => { if (m.IsOpen) m.Items.OfType<System.Windows.Controls.MenuItem>().FirstOrDefault(x => x.IsEnabled)?.Focus(); });
            }));
        // Harfe basınca ekranda görünmeyen bir satıra gidildiğinde WPF yalnızca odağı taşıyor, seçimi eskisinde bırakıyor;
        // Enter o zaman yanlış satırı açardı. Açılır kutularda ise gezinmek seçmek değildir.
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ListBoxItem), System.Windows.Input.Keyboard.GotKeyboardFocusEvent,
            new System.Windows.Input.KeyboardFocusChangedEventHandler((o, _) =>
            {
                if (o is System.Windows.Controls.ListBoxItem { IsSelected: false } satir and not System.Windows.Controls.ComboBoxItem) satir.IsSelected = true;
            }));
        base.OnStartup(e);
        if (e.Args is ["--guncellendi"]) Karsilama = $"Uygulama {Guncelleme.Yaz(typeof(App).Assembly.GetName().Version!)} sürümüne güncellendi. ";
        _ = Task.Run(GuncellemeArtiginiSil);
        new AnaPencere().Show();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool GetCursorPos(out Nokta yer);
    private record struct Nokta(int X, int Y);
}
