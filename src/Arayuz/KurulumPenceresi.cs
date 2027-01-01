using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace IslamiBilgiler.Arayuz;

/// <summary>Kurulum seçenekleri: klasör, kısayollar ve bitince açma.</summary>
public sealed class KurulumPenceresi : Window
{
    private readonly TextBlock _durum = new() { TextWrapping = TextWrapping.Wrap, Margin = new(0, 12, 0, 0) };
    private bool _suruyor;

    public string Klasor { get; private set; } = "";
    public bool BitinceAc { get; private set; }

    public KurulumPenceresi(Kurulum kurulum, string surum)
    {
        (Title, Width, SizeToContent, ResizeMode, ShowInTaskbar) = ("İslami Bilgiler Kurulumu", 560, SizeToContent.Height, ResizeMode.NoResize, false);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var metin = (kurulum.Klasor is { } eski ? $"İslami Bilgiler {surum} kurulacak. Kurulu sürümün yerini alacak; o şu klasörde: {eski}."
            : kurulum.EskiKlasor is { } onceki ? $"İslami Bilgiler {surum} kurulacak. Önceki adıyla kurulu uygulamanın yerini alacak; o şu klasörde: {onceki}." : $"İslami Bilgiler {surum} bu bilgisayara kurulacak.")
            + " Yaklaşık 70 MB yer gerekir. Ayarlarınız ve yer imleriniz değişmez. Seçenekler arasında Tab ile gezin, başlatmak için Kur düğmesine basın.";
        var bilgi = new TextBox { Text = metin, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new(0) };
        AutomationProperties.SetName(bilgi, "Kurulum bilgisi");
        var kutu = new TextBox { Text = kurulum.OnerilenKlasor };
        AutomationProperties.SetName(kutu, "Kurulacak klasör");
        var gozat = new Button { Content = "_Gözat…", Margin = new(8, 0, 0, 0) };
        gozat.Click += (_, _) =>
        {
            var ilk = kutu.Text.Trim();
            while (ilk is { Length: > 0 } && !Directory.Exists(ilk)) ilk = Path.GetDirectoryName(ilk);
            var d = new Microsoft.Win32.OpenFolderDialog { Title = $"Nereye kurulsun? Seçtiğiniz yerde “{Kurulum.Ad}” klasörü açılır.", InitialDirectory = ilk ?? "" };
            if (d.ShowDialog(this) == true) kutu.Text = Kurulum.AltKlasor(d.FolderName);
            kutu.Focus();
        };
        var masaustu = new CheckBox { Content = "_Masaüstüne kısayol ekle", IsChecked = true, Margin = new(0, 12, 0, 0) };
        var baslat = new CheckBox { Content = "_Başlat menüsüne kısayol ekle", IsChecked = true };
        var ac = new CheckBox { Content = "Kurulum bitince kurulu uygulamayı _aç", IsChecked = true };

        var satir = new DockPanel();
        DockPanel.SetDock(gozat, Dock.Right);
        satir.Children.Add(gozat);
        satir.Children.Add(kutu);
        System.Windows.Input.KeyboardNavigation.SetTabIndex(kutu, 0);
        System.Windows.Input.KeyboardNavigation.SetTabIndex(gozat, 1);
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(satir, System.Windows.Input.KeyboardNavigationMode.Local);
        var icerik = new StackPanel();
        foreach (var o in new UIElement[] { bilgi, new Label { Content = "Kurulacak k_lasör:", Target = kutu, Padding = new(0, 12, 0, 4) }, satir, masaustu, baslat, ac, _durum }) icerik.Children.Add(o);

        var kur = new Button { Content = "_Kur", IsDefault = true };
        var vazgec = new Button { Content = "_Vazgeç", IsCancel = true };
        kur.Click += async (_, _) =>
        {
            if (_suruyor) return;
            var klasor = kutu.Text.Trim().Trim('"');
            if (Kurulum.KlasorSorunu(klasor) is { } sorun) { Soyle(sorun); kutu.Focus(); return; }
            klasor = Path.TrimEndingDirectorySeparator(Path.GetFullPath(klasor));
            if (kurulum.KuruluAcik()) { Soyle("Kurulu uygulama açık. Kapatıp yeniden Kur'a basın."); return; }
            _suruyor = true;
            bool izin = kurulum.IzinGerek(klasor), m = masaustu.IsChecked == true, b = baslat.IsChecked == true;
            Soyle(izin ? "Kuruluyor. Windows bu klasör için yönetici izni soracak." : "Kuruluyor…");
            try
            {
                KurulumSonucu s;
                if (izin)
                {
                    s = await Kurulum.IzinleYap("--kur-yap", klasor, m ? "1" : "0", b ? "1" : "0");
                    if (s == KurulumSonucu.Tamam) kurulum.KisiselKurulumuSil(klasor);
                }
                else
                {
                    await Dispatcher.Yield(DispatcherPriority.Background); // "Kuruluyor" yazısı görünsün.
                    s = kurulum.Kur(Environment.ProcessPath!, surum, klasor, m, b, Kurulum.Yonetici);
                    if (s == KurulumSonucu.Tamam && Kurulum.Yonetici) kurulum.KisiselKurulumuSil(klasor);
                }
                if (s == KurulumSonucu.Tamam) { (Klasor, BitinceAc, _suruyor) = (klasor, ac.IsChecked == true, false); DialogResult = true; return; }
                Soyle(s switch
                {
                    KurulumSonucu.Vazgecildi => "Yönetici izni verilmedi, kurulmadı. İzin gerektirmeyen başka bir klasör seçebilirsiniz.",
                    KurulumSonucu.Acik => "Kurulamadı. Kurulu uygulama açık olabilir; kapatıp yeniden deneyin.",
                    KurulumSonucu.IzinYok => "Kurulamadı. Bu klasöre yazma izni yok; başka bir klasör seçin.",
                    _ => "Kurulamadı. Diskte yer kalmamış ya da klasöre yazılamıyor olabilir."
                });
                Activate();
                kur.Focus();
            }
            finally { _suruyor = false; }
        };
        Closing += (_, e) => { if (_suruyor) { e.Cancel = true; Soyle("Kurulum sürüyor, bitmesini bekleyin."); } };
        Content = Dugmeli.Panel(icerik, kur, vazgec);
        ContentRendered += (_, _) =>
        {
            kutu.Focus();
            kutu.CaretIndex = kutu.Text.Length;
            var bekle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            bekle.Tick += (_, _) => { bekle.Stop(); if (IsVisible) Haber.Soyle(bilgi, metin); };
            bekle.Start();
        };
    }

    private void Soyle(string metin) { _durum.Text = metin; Haber.Soyle(_durum, metin); }
}
