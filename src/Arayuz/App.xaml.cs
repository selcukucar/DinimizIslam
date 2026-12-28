using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DinimizIslam.Arayuz;

public partial class App : Application
{
    private TekPencere? _tek;
    private int _hataSayisi;

    /// <summary>Uygulamanın her şeyi sakladığı klasör.</summary>
    public static string VeriKlasoru { get; } = Environment.GetEnvironmentVariable("DINIMIZ_VERI") ?? System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DinimizIslam");

    /// <summary>Öngörülmeyen bir hata pencereyi sessizce kapatmasın. Ayrıntı dosyaya yazılır; art arda gelirse kapanmasına izin verilir.</summary>
    private void Beklenmeyen(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            System.IO.Directory.CreateDirectory(VeriKlasoru);
            System.IO.File.WriteAllText(System.IO.Path.Combine(VeriKlasoru, "hata.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\r\n{e.Exception}");
        }
        catch (Exception h) when (h is System.IO.IOException or UnauthorizedAccessException) { }
        if (++_hataSayisi > 3) return;
        e.Handled = true;
        if (MainWindow is not { IsLoaded: true })
        {
            MessageBox.Show($"Dinimiz İslam açılamadı. Hatanın ayrıntısı şu dosyada: {System.IO.Path.Combine(VeriKlasoru, "hata.txt")}\n\n{e.Exception.GetBaseException().Message}",
                "Dinimiz İslam", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        MessageBox.Show($"Beklenmeyen bir hata oluştu, son işlem tamamlanamamış olabilir. Uygulamayı kullanmaya devam edebilirsiniz.\n\n{e.Exception.Message}",
            "Dinimiz İslam", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    protected override void OnExit(ExitEventArgs e) { _tek?.Dispose(); base.OnExit(e); }

    private static void Kaldir()
    {
        if (MessageBox.Show("Dinimiz İslam bu bilgisayardan kaldırılsın mı? Ayarlarınız, yer imleriniz ve indirdikleriniz silinmez.", "Dinimiz İslam",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            Kurulum.Varsayilan.Kaldir();
            MessageBox.Show("Dinimiz İslam kaldırıldı.", "Dinimiz İslam");
        }
        catch (Exception h) when (h is System.IO.IOException or UnauthorizedAccessException)
        { MessageBox.Show("Kaldırılamadı. Uygulama açıksa kapatıp yeniden deneyin.", "Dinimiz İslam"); }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = tr;
        // Bazı bilgisayarlarda ekran kartıyla çizimde pencere boş kalıyor; metin için yazılımla çizim yeterli.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        if (e.Args.Contains("--kaldir")) { StartupUri = null; Kaldir(); Shutdown(); return; }
        _tek = new TekPencere(VeriKlasoru);
        if (!_tek.Ilk)
        {
            StartupUri = null;
            if (TekPencere.BaskaKopyaAcik())
                MessageBox.Show("Dinimiz İslam'ın başka bir kopyası zaten açık. Bunu kullanmak için önce açık olanı kapatın.", "Dinimiz İslam", MessageBoxButton.OK, MessageBoxImage.Information);
            else _tek.OtekiniCagir();
            Shutdown();
            return;
        }
        _tek.Dinle(() => Dispatcher.BeginInvoke(() =>
        {
            if (MainWindow is not { } p) return;
            if (p.WindowState == WindowState.Minimized) p.WindowState = WindowState.Normal;
            p.Activate();
        }));
        DispatcherUnhandledException += Beklenmeyen;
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
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool GetCursorPos(out Nokta yer);
    private record struct Nokta(int X, int Y);
}
