using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Veriler sekmesindeki işlemler; ana pencere yapar, sonucu cümle olarak döner.</summary>
public interface IVeriIslemleri
{
    string KayitBilgisi();
    string KayitlilariSil();
    string SesBilgisi();
    string SesleriSil();
    string GecmisiTemizle();
    string Yedekle(string dosya);
    (bool Oldu, string Sonuc) GeriYukle(string dosya);
}

public sealed class AyarlarPenceresi : Window
{
    private readonly Dictionary<string, string> _kisayollar;
    private readonly ListBox _kisayolListesi = new() { Height = 300 };
    private readonly TextBlock _durum = new() { TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 0) };

    private sealed record KisayolSatiri(System.Windows.Input.RoutedUICommand Komut, string Tuslar)
    {
        public override string ToString() => $"{Komutlar.Ad(Komut)}: {(Tuslar.Length > 0 ? Tuslar : "kısayol yok")}";
    }

    public AyarlarPenceresi(Kullanici k, IVeriIslemleri veri)
    {
        (Title, Width, ShowInTaskbar) = ("Ayarlar", 680, false);
        Height = Math.Min(600, SystemParameters.WorkArea.Height);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _kisayollar = new(k.Kisayollar);

        // Genel
        var tema = Secim("_Tema:", ["Windows ile aynı", "Açık", "Koyu"], (int)k.Tema);
        double[] boyutlar = [12, 14, 16, 18, 20, 22, 24, 28, 32, 36, 42, 48, 60];
        var boyut = Secim("Yazı _boyutu:", boyutlar.Select(b => $"{b}").ToArray(), EnYakin(boyutlar, k.YaziBoyutu));
        bool boyutDegisti = false;
        boyut.Kutu.SelectionChanged += (_, _) => boyutDegisti = true;
        var devam = Onay("Açılışta k_aldığım yazıdan devam et", k.AcilistaDevam);

        var yeniYazi = Onay("Açılışta sitede _yeni yazı olup olmadığına bak", k.YeniYaziDenetimi);

        var yeniSurum = Onay("Açılışta uygulamanın yeni _sürümü olup olmadığına bak", k.SurumDenetimi);

        // Bildirimler
        var sesHaberi = Onay("Yazıda _ses olduğunu söyle", k.SesHaberi);
        var konuHaberi = Onay("Konu genişletilince _alt konu ve yazı sayısını söyle", k.KonuSayisiHaberi);
        var bagHaberi = Onay("Yazıda _bağlantı olduğunu söyle", k.BaglantiHaberi);

        var sualHaberi = Onay("Yazıda birden çok s_ual olduğunu söyle", k.SualHaberi);
        var gununYazisi = Onay("Açılışta _günün yazısının adını söyle", k.GununYazisiHaberi);
        var yerImiHaberi = Onay("Yazıda _yer imi olduğunu söyle", k.YerImiHaberi);
        var aramaHaberi = Onay("Arama bitince sonu_ç sayısını söyle", k.AramaHaberi);
        var takvimHaberi = Onay("İ_msakiye ve dini günler açılınca hangi günün seçili olduğunu söyle", k.TakvimHaberi);
        var bolumHaberi = Onay("Yeni ses bölümü baş_layınca adını söyle", k.BolumHaberi);
        var duraklatHaberi = Onay("Sesin _duraklatıldığını, sürdürüldüğünü ve durdurulduğunu söyle", k.DuraklatHaberi);
        var bittiHaberi = Onay("Ses b_itince söyle", k.SesBittiHaberi);
        var duzeyHaberi = Onay("Ses dü_zeyini ve sarınca gelinen yeri söyle", k.DuzeyHaberi);
        var ilerlemeHaberi = Onay("Uzun süren işlerde ile_rlemeyi söyle", k.IlerlemeHaberi);
        var indirmeHaberi = Onay("İndirme bi_tince söyle", k.IndirmeHaberi);
        var ipucuHaberi = Onay("Duyurulara kısayol i_pucu ekle", k.IpucuHaberi);
        var kisayolHaberi = Onay("Kısayol o anda işe yaramıyorsa n_edenini söyle", k.KisayolHaberi);

        // Ses
        int[] sureler = [5, 10, 15, 30, 60];
        var atlama = Secim("_Geri ve ileri sarma süresi:", sureler.Select(s => $"{s} saniye").ToArray(), EnYakin(sureler.Select(s => (double)s).ToArray(), k.AtlamaSuresi));
        var duzey = Secim("Ses _düzeyi:", Enumerable.Range(0, 11).Select(i => $"Yüzde {i * 10}").ToArray(), (int)Math.Round(k.SesDuzeyi * 10));
        var sonraki = Onay("Ses bölümü bitince _sonrakine geç", k.SonrakineGec);

        var seste = Onay("Sesi kaldığı _yerden sürdür", k.SesteDevam);
        var oklar = Onay("Çalan sesin listesinde ve yazısında _ok tuşları sesi yönetsin: yukarı aç, aşağı kıs, sağ ileri, sol geri", k.OkTuslariSes);

        // Kısayollar
        AutomationProperties.SetName(_kisayolListesi, "Kısayollar");
        KisayollariDoldur(0);
        var degistir = Dugme("_Değiştir…", KisayolDegistir);
        _kisayolListesi.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; KisayolDegistir(); } };
        _kisayolListesi.MouseDoubleClick += (_, _) => KisayolDegistir();
        var varsayilan = Dugme("Seçileni varsayı_lana döndür", () =>
        {
            if (_kisayolListesi.SelectedItem is not KisayolSatiri s) return;
            var eski = _kisayollar.GetValueOrDefault(s.Komut.Name);
            if (!_kisayollar.Remove(s.Komut.Name)) { Soyle("Zaten varsayılan."); return; }
            var g = Gecerli();
            var dolu = Komutlar.Varsayilan[s.Komut.Name].Select(t => (Tus: t, Ad: KisayolCozucu.Kullanan(g, t))).FirstOrDefault(x => x.Ad is not null && x.Ad != s.Komut.Name);
            if (dolu is { Tus: { } kendi, Ad: { } ad })
            {
                _kisayollar[s.Komut.Name] = eski!;
                Soyle($"{Tus.Goster(kendi)} şu anda “{Komutlar.Ad(Komutlar.Tumu.First(x => x.Name == ad))}” için kullanılıyor. Önce onu değiştirin.");
                return;
            }
            KisayollariDoldur(_kisayolListesi.SelectedIndex);
            Soyle($"Varsayılana döndü: {_kisayolListesi.SelectedItem}");
        });
        var hepsi = Dugme("_Tümünü varsayılana döndür", () =>
        {
            _kisayollar.Clear();
            KisayollariDoldur(0);
            Soyle("Bütün kısayollar varsayılana döndü. Kalıcı olması için Kaydet'e basın.");
        });

        // Veriler
        var bilgi = new TextBox { IsReadOnly = true, Text = veri.KayitBilgisi(), TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetName(bilgi, "Kayıtlı yazılar");
        var yazilariSil = Dugme("Kayıtlı yazıları _sil…", () =>
        {
            if (!Emin("Bu bilgisayara kaydedilmiş yazılar silinsin mi? Yazılar siteden yeniden indirilebilir. Sık kullanılanlarınız ve geçmişiniz silinmez.")) return;
            Soyle(veri.KayitlilariSil());
            bilgi.Text = veri.KayitBilgisi();
        });
        var sesBilgi = new TextBox { IsReadOnly = true, Text = veri.SesBilgisi(), TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetName(sesBilgi, "İndirilen sesler");
        var sesleriSil = Dugme("İndirilen s_esleri sil…", () =>
        {
            if (!Emin("Uygulamayla indirdiğiniz bütün ses dosyaları, seçtiğiniz klasörlerden de silinsin mi? Klasörlerdeki başka dosyalara dokunulmaz. Sesler siteden yeniden indirilebilir.")) return;
            Soyle(veri.SesleriSil());
            sesBilgi.Text = veri.SesBilgisi();
        });
        var gecmisiSil = Dugme("Okuma _geçmişini temizle…", () =>
        {
            if (Emin("Son okunanlar listesi, yazılarda ve seslerde kaldığınız yerler silinsin mi? Bu işlem geri alınamaz.")) Soyle(veri.GecmisiTemizle());
        });
        const string suzgec = "İslami Bilgiler yedeği (*.json)|*.json";
        var yedekle = Dugme("_Yedekle…", () =>
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = suzgec, FileName = $"İslami Bilgiler yedek {DateTime.Now:yyyy-MM-dd}.json" };
            if (d.ShowDialog(this) == true) Soyle(veri.Yedekle(d.FileName));
        });
        var geri = Dugme("Ge_ri yükle…", () =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = suzgec };
            if (d.ShowDialog(this) != true) return;
            if (!Emin("Şimdiki ayarlarınızın, sık kullanılanlarınızın ve geçmişinizin yerine yedektekiler gelsin mi?")) return;
            var (oldu, sonuc) = veri.GeriYukle(d.FileName);
            if (oldu) DialogResult = false; // Eski değerler yedeğin üstüne yazılmasın diye pencere kapanır.
            else Soyle(sonuc);
        });

        var sekmeler = new TabControl();
        AutomationProperties.SetName(sekmeler, "Ayar bölümleri");
        void Sekme(string ad, params UIElement[] ogeler)
        {
            var p = new StackPanel { Margin = new(12) };
            foreach (var o in ogeler) { if (o is FrameworkElement f) f.Margin = new(0, 0, 0, 12); p.Children.Add(o); }
            sekmeler.Items.Add(new TabItem { Header = ad, Content = new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false } });
        }
        Sekme("Genel", tema.Panel, boyut.Panel, devam, yeniYazi, yeniSurum);
        Sekme("Bildirimler", new TextBlock { Text = "Kapattığınız bilgiler söylenmez, yalnız durum çubuğunda yazar. Hatalar her zaman söylenir.", TextWrapping = TextWrapping.Wrap },
            Grup("Konular ve yazılar", sesHaberi, bagHaberi, sualHaberi, yerImiHaberi, konuHaberi, aramaHaberi, takvimHaberi),
            Grup("Ses dinlerken", bolumHaberi, duraklatHaberi, bittiHaberi, duzeyHaberi),
            Grup("Genel bildirimler", gununYazisi, ilerlemeHaberi, indirmeHaberi, ipucuHaberi, kisayolHaberi));
        Sekme("Ses", atlama.Panel, duzey.Panel, sonraki, seste, oklar);
        Sekme("Kısayollar", _kisayolListesi, Yanyana(degistir, varsayilan, hepsi));
        Sekme("Veriler", bilgi, Yanyana(yazilariSil), sesBilgi, Yanyana(sesleriSil), Yanyana(gecmisiSil), Yanyana(yedekle, geri));

        var kaydet = Dugme("_Kaydet", () =>
        {
            k.Tema = (Tema)tema.Kutu.SelectedIndex;
            if (boyutDegisti) k.YaziBoyutu = boyutlar[boyut.Kutu.SelectedIndex];
            k.AcilistaDevam = devam.IsChecked == true;
            (k.SesHaberi, k.KonuSayisiHaberi, k.BaglantiHaberi) = (sesHaberi.IsChecked == true, konuHaberi.IsChecked == true, bagHaberi.IsChecked == true);
            k.SurumDenetimi = yeniSurum.IsChecked == true;
            k.SualHaberi = sualHaberi.IsChecked == true;
            (k.AtlamaSuresi, k.SesDuzeyi, k.SonrakineGec) = (sureler[atlama.Kutu.SelectedIndex], duzey.Kutu.SelectedIndex / 10.0, sonraki.IsChecked == true);
            (k.SesteDevam, k.YeniYaziDenetimi, k.GununYazisiHaberi) = (seste.IsChecked == true, yeniYazi.IsChecked == true, gununYazisi.IsChecked == true);
            (k.YerImiHaberi, k.AramaHaberi, k.TakvimHaberi) = (yerImiHaberi.IsChecked == true, aramaHaberi.IsChecked == true, takvimHaberi.IsChecked == true);
            (k.BolumHaberi, k.DuraklatHaberi, k.SesBittiHaberi, k.DuzeyHaberi) = (bolumHaberi.IsChecked == true, duraklatHaberi.IsChecked == true, bittiHaberi.IsChecked == true, duzeyHaberi.IsChecked == true);
            (k.IlerlemeHaberi, k.IndirmeHaberi, k.IpucuHaberi, k.KisayolHaberi) = (ilerlemeHaberi.IsChecked == true, indirmeHaberi.IsChecked == true, ipucuHaberi.IsChecked == true, kisayolHaberi.IsChecked == true);
            k.OkTuslariSes = oklar.IsChecked == true;
            k.Kisayollar = _kisayollar;
            DialogResult = true;
        });
        kaydet.IsDefault = true;
        var vazgec = new Button { Content = "_Vazgeç", IsCancel = true, Margin = new(8, 0, 0, 0) };
        var alt = Yanyana(kaydet, vazgec);
        alt.HorizontalAlignment = HorizontalAlignment.Right;
        alt.Margin = new(0, 12, 0, 0);

        var panel = new DockPanel { Margin = new(16) };
        DockPanel.SetDock(alt, Dock.Bottom);
        DockPanel.SetDock(_durum, Dock.Bottom);
        panel.Children.Add(alt);
        panel.Children.Add(_durum);
        panel.Children.Add(sekmeler);
        // Tab sırası görünüşe uysun: önce sekmeler, sonra düğmeler.
        System.Windows.Input.KeyboardNavigation.SetTabIndex(sekmeler, 0);
        System.Windows.Input.KeyboardNavigation.SetTabIndex(alt, 1);
        Content = panel;
        // Ctrl+Tab pencerenin her yerinde çalışır ve odağı sekme adına koyar ki ekran okuyucu yeni sekmeyi söylesin.
        PreviewKeyDown += (_, e) =>
        {
            var ek = System.Windows.Input.Keyboard.Modifiers;
            if (e.Key != System.Windows.Input.Key.Tab || !ek.HasFlag(System.Windows.Input.ModifierKeys.Control)) return;
            e.Handled = true;
            int n = sekmeler.Items.Count, yon = ek.HasFlag(System.Windows.Input.ModifierKeys.Shift) ? -1 : 1;
            sekmeler.SelectedIndex = (sekmeler.SelectedIndex + yon + n) % n;
            sekmeler.UpdateLayout();
            ((TabItem)sekmeler.SelectedItem).Focus();
        };
        Loaded += (_, _) => { sekmeler.UpdateLayout(); ((TabItem)sekmeler.Items[0]).Focus(); };
    }

    private Dictionary<string, string[]> Gecerli() => KisayolCozucu.Coz(Komutlar.Varsayilan, _kisayollar);

    private void KisayollariDoldur(int secili)
    {
        var g = Gecerli();
        _kisayolListesi.ItemsSource = Komutlar.Tumu.Select(k => new KisayolSatiri(k, Tus.Goster(g[k.Name]))).ToList();
        _kisayolListesi.SelectedIndex = secili;
    }

    private void KisayolDegistir()
    {
        if (_kisayolListesi.SelectedItem is not KisayolSatiri s) return;
        var p = new KisayolPenceresi(s.Komut, Gecerli()) { Owner = this };
        if (p.ShowDialog() == true)
        {
            _kisayollar[s.Komut.Name] = p.Secilen;
            KisayollariDoldur(_kisayolListesi.SelectedIndex);
            Soyle("Kalıcı olması için Kaydet'e basın.");
        }
        _kisayolListesi.UpdateLayout();
        _kisayolListesi.ScrollIntoView(_kisayolListesi.SelectedItem);
        (_kisayolListesi.ItemContainerGenerator.ContainerFromIndex(_kisayolListesi.SelectedIndex) as ListBoxItem)?.Focus();
    }

    private void Soyle(string metin) { _durum.Text = metin; Haber.Soyle(_durum, metin); }

    private bool Emin(string soru) =>
        Soru.Sor(this, soru);

    private static int EnYakin(double[] dizi, double deger) => Array.IndexOf(dizi, dizi.MinBy(x => Math.Abs(x - deger)));

    private static CheckBox Onay(string ad, bool deger) => new() { Content = ad, IsChecked = deger };

    /// <summary>Ekran okuyucu gruba girerken adını söyler.</summary>
    private static GroupBox Grup(string ad, params CheckBox[] kutular)
    {
        var p = new StackPanel { Margin = new(8) };
        foreach (var k in kutular) { k.Margin = new(0, 0, 0, 8); p.Children.Add(k); }
        return new GroupBox { Header = ad, Content = p };
    }

    private static Button Dugme(string ad, Action is_)
    {
        var d = new Button { Content = ad, Margin = new(0, 0, 8, 0) };
        d.Click += (_, _) => is_();
        return d;
    }

    private static WrapPanel Yanyana(params Button[] dugmeler)
    {
        var p = new WrapPanel();
        foreach (var d in dugmeler) p.Children.Add(d);
        return p;
    }

    private static (StackPanel Panel, ComboBox Kutu) Secim(string ad, string[] ogeler, int secili)
    {
        var kutu = new ComboBox { ItemsSource = ogeler, SelectedIndex = secili, MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(kutu, ad.Replace("_", "").TrimEnd(':'));
        var p = new StackPanel();
        p.Children.Add(new Label { Content = ad, Target = kutu, Padding = new(0, 0, 0, 4) });
        p.Children.Add(kutu);
        return (p, kutu);
    }
}
