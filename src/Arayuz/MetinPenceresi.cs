using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Satır satır okunabilen, Escape ile kapanan metin penceresi.</summary>
public sealed class MetinPenceresi : Window
{
    public MetinPenceresi(string baslik, string metin)
    {
        (Title, Width, Height) = (baslik, 680, 480);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        var kutu = new TextBox
        {
            Text = metin, IsReadOnly = true, IsReadOnlyCaretVisible = true, AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap, FontSize = 18, VerticalContentAlignment = VerticalAlignment.Top,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        AutomationProperties.SetName(kutu, baslik);
        var kapat = new Button { Content = "_Kapat", IsCancel = true, Margin = new(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        var panel = new DockPanel { Margin = new(16) };
        DockPanel.SetDock(kapat, Dock.Bottom);
        panel.Children.Add(kapat);
        panel.Children.Add(kutu);
        Content = panel;
        FocusManager.SetFocusedElement(this, kutu);
    }
}

/// <summary>Yazıdaki bağlantıların listesi.</summary>
public sealed class BaglantiPenceresi : Window
{
    private readonly ListBox _liste;
    public Baglanti? Secilen { get; private set; }

    public BaglantiPenceresi(IEnumerable<Baglanti> baglantilar)
    {
        (Title, Width, Height) = ("Yazıdaki bağlantılar ve sesler", 680, 480);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _liste = new ListBox { ItemsSource = baglantilar.Select(b => new BaglantiSatiri(b)).ToList(), SelectedIndex = 0 };
        AutomationProperties.SetName(_liste, "Bağlantılar");
        _liste.MouseDoubleClick += (_, _) => Sec();

        var ac = new Button { Content = "_Aç", IsDefault = true };
        ac.Click += (_, _) => Sec();
        var iptal = new Button { Content = "_Vazgeç", IsCancel = true, Margin = new(8, 0, 0, 0) };
        var dugmeler = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 12, 0, 0) };
        dugmeler.Children.Add(ac);
        dugmeler.Children.Add(iptal);
        var panel = new DockPanel { Margin = new(16) };
        DockPanel.SetDock(dugmeler, Dock.Bottom);
        panel.Children.Add(dugmeler);
        panel.Children.Add(_liste);
        Content = panel;
        Loaded += (_, _) =>
        {
            _liste.UpdateLayout();
            (_liste.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
        };
    }

    private void Sec()
    {
        if (_liste.SelectedItem is not BaglantiSatiri b) return;
        Secilen = b.Baglanti;
        DialogResult = true;
    }
}
