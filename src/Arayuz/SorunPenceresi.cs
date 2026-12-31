using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Sorunu yazdırır, eklenecek bilgileri gösterir ve GitHub'daki bildirim sayfasının adresini hazırlar.</summary>
public sealed class SorunPenceresi : Window
{
    public string Adres { get; private set; } = "";
    /// <summary>Adrese sığmadığı için sonu kesildi mi?</summary>
    public bool Kesildi { get; private set; }
    /// <summary>Bildirimin kesilmemiş hâli.</summary>
    public string Tamami { get; private set; } = "";

    public SorunPenceresi(string surum)
    {
        (Title, Width, SizeToContent, ResizeMode, ShowInTaskbar) = ("Sorun bildir", 640, SizeToContent.Height, ResizeMode.NoResize, false);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var hata = SonHata();
        (string, string)[] gizli = [(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "(kullanıcı klasörü)"),
            (Environment.UserName, "(kullanıcı)"), (Environment.MachineName, "(bilgisayar)")];

        const string aciklama = "Bildirim GitHub sayfamızda herkese açık yayımlanır; adınızı, parolanızı ya da özel bilgilerinizi yazmayın. "
            + "GitHub'da aç düğmesi, bildirimi tarayıcınızda doldurulmuş hâlde açar. Orada oturum açıp göndermediğiniz sürece hiçbir şey gönderilmez. GitHub hesabı gerekir.";
        var not = new TextBlock { Text = aciklama, TextWrapping = TextWrapping.Wrap };
        var kutu = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 4000, Height = 130, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        AutomationProperties.SetName(kutu, "Ne yaptınız, ne oldu, ne olmasını bekliyordunuz?");
        AutomationProperties.SetHelpText(kutu, aciklama);
        var bilgi = new TextBox { IsReadOnly = true, IsReadOnlyCaretVisible = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        AutomationProperties.SetName(bilgi, "Bildirime eklenecek bilgiler");
        var hataEkle = new CheckBox { Content = "Son _hatanın kaydını da ekle", IsChecked = hata is not null, Margin = new(0, 12, 0, 0), Visibility = hata is null ? Visibility.Collapsed : Visibility.Visible };
        void BilgiYaz() => bilgi.Text = SorunBildirimi.Bilgiler(surum, $"{Environment.OSVersion.Version}, 64 bit", hataEkle.IsChecked == true ? hata : null, gizli);
        hataEkle.Click += (_, _) => BilgiYaz();
        BilgiYaz();

        var icerik = new StackPanel();
        icerik.Children.Add(not);
        icerik.Children.Add(new Label { Content = "_Ne yaptınız, ne oldu, ne olmasını bekliyordunuz?", Target = kutu, Padding = new(0, 12, 0, 4) });
        icerik.Children.Add(kutu);
        icerik.Children.Add(hataEkle);
        icerik.Children.Add(new Label { Content = "_Bildirime eklenecek bilgiler:", Target = bilgi, Padding = new(0, 12, 0, 4) });
        icerik.Children.Add(bilgi);

        string Tam() => SorunBildirimi.Govde(kutu.Text, bilgi.Text).ReplaceLineEndings("\r\n");
        bool Bos()
        {
            if (kutu.Text.Trim().Length > 0) return false;
            kutu.Focus();
            Haber.Soyle(kutu, "Önce sorunu yazın.");
            return true;
        }
        var ac = new Button { Content = "_GitHub'da aç" };
        ac.Click += (_, _) =>
        {
            if (Bos()) return;
            (Adres, Kesildi) = SorunBildirimi.Adres(kutu.Text, bilgi.Text);
            Tamami = Tam();
            DialogResult = true;
        };
        var kopyala = new Button { Content = "Bildirimi _kopyala" };
        kopyala.Click += (_, _) =>
        {
            if (Bos()) return;
            try { Clipboard.SetText(Tam()); Haber.Soyle(kopyala, "Bildirim kopyalandı."); }
            catch (System.Runtime.InteropServices.COMException) { Haber.Soyle(kopyala, "Pano başka bir program tarafından kullanılıyor, yeniden deneyin."); }
        };
        var vazgec = new Button { Content = "_Vazgeç", IsCancel = true };
        Content = Dugmeli.Panel(icerik, ac, kopyala, vazgec);
        System.Windows.Input.FocusManager.SetFocusedElement(this, kutu);

        // Yazılan metin yanlışlıkla Escape'e basınca kaybolmasın.
        Closing += (_, e) =>
        {
            if (DialogResult != true && kutu.Text.Trim().Length > 0
                && !Soru.Sor(this, "Yazdığınız bildirim silinsin mi?", "_Sil", "_Yazmaya dön")) { e.Cancel = true; kutu.Focus(); }
        };
    }

    /// <summary>Eski bir hatanın bugünkü sorunla ilgisi olmaz; yalnız son bir haftanınki alınır.</summary>
    private static string? SonHata()
    {
        try
        {
            var f = new FileInfo(Path.Combine(App.VeriKlasoru, "hata.txt"));
            return f.Exists && DateTime.UtcNow - f.LastWriteTimeUtc < TimeSpan.FromDays(7) ? File.ReadAllText(f.FullName) : null;
        }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { return null; }
    }
}
