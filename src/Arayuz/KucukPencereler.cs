using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace IslamiBilgiler.Arayuz;

/// <summary>Kısa bir listeden seçim yaptırır.</summary>
public sealed class SecimPenceresi : Window
{
    public int Secilen { get; private set; } = -1;

    public SecimPenceresi(string baslik, IReadOnlyList<string> secenekler, int secili)
    {
        (Title, Width, SizeToContent, ResizeMode, ShowInTaskbar) = (baslik, 420, SizeToContent.Height, ResizeMode.NoResize, false);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var liste = new ListBox { ItemsSource = secenekler, SelectedIndex = secili, MaxHeight = 400 };
        AutomationProperties.SetName(liste, baslik);
        void Sec() { Secilen = liste.SelectedIndex; DialogResult = true; }
        liste.MouseDoubleClick += (_, _) => Sec();
        var tamam = new Button { Content = "_Tamam", IsDefault = true };
        tamam.Click += (_, _) => Sec();
        Content = Dugmeli.Panel(liste, tamam, new Button { Content = "_Vazgeç", IsCancel = true });
        Loaded += (_, _) =>
        {
            liste.UpdateLayout();
            (liste.ItemContainerGenerator.ContainerFromIndex(liste.SelectedIndex) as ListBoxItem)?.Focus();
        };
    }
}

/// <summary>Tek satırlık metin yazdırır; örneğin liste adı.</summary>
public sealed class MetinSorPenceresi : Window
{
    public string Metin { get; private set; } = "";

    /// <param name="sorun">Metin uygun değilse nedenini verir; pencere açık kalır.</param>
    public MetinSorPenceresi(string baslik, string etiket, string deger, string dugme, Func<string, string?> sorun)
    {
        (Title, Width, SizeToContent, ResizeMode, ShowInTaskbar) = (baslik, 460, SizeToContent.Height, ResizeMode.NoResize, false);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var kutu = new TextBox { Text = deger, MaxLength = 100 };
        AutomationProperties.SetName(kutu, etiket.Replace("_", "").TrimEnd(':'));
        var durum = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 0) };
        var icerik = new StackPanel();
        icerik.Children.Add(new Label { Content = etiket, Target = kutu, Padding = new(0, 0, 0, 4) });
        icerik.Children.Add(kutu);
        icerik.Children.Add(durum);
        var tamam = new Button { Content = dugme, IsDefault = true };
        tamam.Click += (_, _) =>
        {
            Metin = kutu.Text.Trim();
            if (sorun(Metin) is not { } neden) { DialogResult = true; return; }
            durum.Text = neden;
            Haber.Soyle(durum, neden);
            kutu.Focus();
        };
        Content = Dugmeli.Panel(icerik, tamam, new Button { Content = "_Vazgeç", IsCancel = true });
        FocusManager.SetFocusedElement(this, kutu);
        kutu.SelectAll();
    }
}

/// <summary>Yer iminin notunu yazdırır.</summary>
public sealed class YerImiPenceresi : Window
{
    public string Not { get; private set; } = "";
    public bool Silinsin { get; private set; }

    public YerImiPenceresi(string alinti, string not, bool yeni)
    {
        (Title, Width, SizeToContent, ResizeMode, ShowInTaskbar) = (yeni ? "Yer imi ekle" : "Yer imini düzenle", 560, SizeToContent.Height, ResizeMode.NoResize, false);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var yer = new TextBlock { Text = $"Yer: {alinti}", TextWrapping = TextWrapping.Wrap };
        var kutu = new TextBox { Text = not, AcceptsReturn = false, TextWrapping = TextWrapping.Wrap, MaxLength = 2000, MaxHeight = 200, Margin = new(0, 4, 0, 0) };
        AutomationProperties.SetName(kutu, "Not, isteğe bağlı");
        AutomationProperties.SetHelpText(kutu, yer.Text);
        var icerik = new StackPanel();
        icerik.Children.Add(yer);
        icerik.Children.Add(new Label { Content = "_Not (isteğe bağlı):", Target = kutu, Padding = new(0, 12, 0, 0) });
        icerik.Children.Add(kutu);
        var kaydet = new Button { Content = "_Kaydet", IsDefault = true };
        kaydet.Click += (_, _) => { Not = kutu.Text.Trim(); DialogResult = true; };
        var dugmeler = new List<Button> { kaydet };
        if (!yeni)
        {
            var sil = new Button { Content = "Yer imini _sil" };
            sil.Click += (_, _) => { Silinsin = true; DialogResult = true; };
            dugmeler.Add(sil);
        }
        dugmeler.Add(new Button { Content = "_Vazgeç", IsCancel = true });
        Content = Dugmeli.Panel(icerik, [.. dugmeler]);
        FocusManager.SetFocusedElement(this, kutu);
        kutu.CaretIndex = kutu.Text.Length;
    }
}

internal static class Dugmeli
{
    public static StackPanel Panel(UIElement icerik, params Button[] dugmeler)
    {
        var alt = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 12, 0, 0) };
        foreach (var d in dugmeler) { if (alt.Children.Count > 0) d.Margin = new(8, 0, 0, 0); alt.Children.Add(d); }
        var p = new StackPanel { Margin = new(16) };
        p.Children.Add(icerik);
        p.Children.Add(alt);
        return p;
    }
}
