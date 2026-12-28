using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DinimizIslam.Cekirdek;

namespace DinimizIslam.Arayuz;

public partial class AnaPencere : Window, IVeriIslemleri
{
    private readonly SiteIstemcisi _site = new();
    private readonly DizinServisi _dizinServisi;
    private readonly YaziDeposu _yazilar;
    private readonly Stack<(int Id, int Konum)> _gecmis = new();
    private readonly CancellationTokenSource _kapanis = new();
    private Dizin _dizin = new();
    private Arama _arama = new(new Dizin());
    private Yazi? _yazi;
    private CancellationTokenSource? _acilan;
    private bool _yenileniyor;
    private readonly string _kullaniciDosyasi, _klasor;
    private Kullanici _kullanici;
    private readonly IcerikArama _icerik;
    private readonly SesOynatici _ses;
    private CancellationTokenSource? _indirme, _sesIndirme;
    private readonly SesDeposu _sesler;
    private readonly YeniYazilar _yeniler;
    private DateTime _yeniDenetimi;
    private readonly long _acilisAni = Environment.TickCount64;
    private bool _dokunuldu;
    private readonly DispatcherTimer _uyku = new(), _yerSakla = new() { Interval = TimeSpan.FromSeconds(30) };
    private DateTime _uykuBitis;
    private bool _listeVideosu; // Listeden açılan video, başka yazı açılana kadar oynatma tuşunun sahibidir.
    private ListeTuru _listeTuru;
    private string _sorgu = "";

    private enum ListeTuru { Konu, Arama, Sik, Gecmis, YerImi, Yeni, Indirilen, Listeler, Kendi }

    public AnaPencere()
    {
        InitializeComponent();
        // Küçük ekranlarda pencere dışarı taşmasın.
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        var klasor = Environment.GetEnvironmentVariable("DINIMIZ_VERI") ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DinimizIslam");
        _klasor = klasor;
        _dizinServisi = new DizinServisi(Path.Combine(klasor, "dizin.json"));
        _yazilar = new YaziDeposu(_site, Path.Combine(klasor, "yazilar"));

        _icerik = new IcerikArama(_yazilar);
        _sesler = new SesDeposu(_site, Path.Combine(klasor, "sesler"));
        _kullaniciDosyasi = Path.Combine(klasor, "kullanici.json");
        _kullanici = Kullanici.Yukle(_kullaniciDosyasi);
        _ses = new SesOynatici(new Mp3Motoru(), new VideoMotoru(VideoAlani, klasor, Tarayici), _kullanici.SesDuzeyi, Bildir,
            () => _kullanici, _sesler.Yerel);
        _ses.SiraDisi = SiraDisi;
        _yeniler = new YeniYazilar(Path.Combine(klasor, "yeniler.json"));
        _uyku.Tick += (_, _) => UykuDoldu();
        // Elektrik kesilirse de seste kalınan yer en çok yarım dakika kaybolsun.
        _yerSakla.Tick += (_, _) => { if (_ses.Caliyor) { _ses.YeriSakla(); _kullanici.Kaydet(_kullaniciDosyasi); } };
        _yerSakla.Start();
        KurMenu.Visibility = Kurulum.Varsayilan.KuruludanCalisiyor ? Visibility.Collapsed : Visibility.Visible;
        AyarlariUygula();
        (Agac.ContextMenu, Liste.ContextMenu) = (new(), new());
        YaziMetni.ContextMenu = new ContextMenu(); // Boş da olsa bulunmalı; içi her açılışta doldurulur.
        PreviewKeyDown += (_, e) => { _dokunuldu = true; BoslukTusu(e); };
        PreviewMouseDown += (_, _) => _dokunuldu = true;

        DiziniGoster(_dizinServisi.Yukle());
        if (_kullanici.Gecmis.FirstOrDefault() is { } son)
            Durum.Text = $"Son okuduğunuz: {son.Baslik}.{Ipucu("Kaldığınız yerden devam etmek", Komutlar.Devam)}";
        Loaded += (_, _) =>
        {
            AgacaOdaklan();
            // Ağaca odaklanma sıraya girer; yazı ondan sonra açılmalı ki odak metinde kalsın.
            if (_kullanici.AcilistaDevam && _kullanici.Gecmis.FirstOrDefault() is { } g)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, () => _ = YaziAc(g.Id, g.Konum));
            else if (_kullanici.GununYazisiHaberi && GununYazisi() is { } o)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Bildir($"Günün yazısı: {o.Baslik}.{Ipucu("Açmak", Komutlar.GununYazisi)}"));
            if (_kullanici.YeniYaziDenetimi || _kullanici.SurumDenetimi) _ = AcilistaYenilereBak();
        };
        Closing += (_, _) => KonumuSakla();
        Closed += (_, _) => { _indirme?.Cancel(); _sesIndirme?.Cancel(); _kapanis.Cancel(); _acilan?.Cancel(); _siraArama?.Cancel(); };
    }

    // ---- Dizin ve ağaç ----

    private IEnumerable<KonuDugumu> Kokler => Agac.ItemsSource?.Cast<KonuDugumu>() ?? [];

    private void DiziniGoster(Dizin dizin)
    {
        VideoArsivi.Ekle(dizin, DateOnly.FromDateTime(DateTime.Now).AddDays(-1));
        _dizin = dizin;
        _arama = new Arama(dizin);
        Agac.ItemsSource = dizin.Kokler.Select(k => new KonuDugumu(dizin, dizin.Konular[k], null)).ToList();
        if (Kokler.FirstOrDefault() is { } ilk) ilk.Secili = true;
        Durum.Text = $"{dizin.Kokler.Count} ana konu, {dizin.YaziSayisi} yazı.{Ipucu("Kullanım kılavuzu", Komutlar.Kilavuz)}";
    }

    private void KonuSecildi(object s, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not KonuDugumu d) return;
        KonuyuListele(d);
        // Pencere açılırken seçim ara sıra kendiliğinden ikinci konuya kayıyor. Kullanıcı daha bir şeye dokunmadıysa geri alınır.
        if (!_dokunuldu && Environment.TickCount64 - _acilisAni < 20000 && Kokler.FirstOrDefault() is { } ilk && d != ilk)
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { if (!_dokunuldu) { ilk.Secili = true; AgacaOdaklan(); } });
    }

    private void KonuyuListele(KonuDugumu d)
    {
        ListeyiDoldur(d.Konu.Ogeler.Select(o => new Satir(o)), d.Baslik, ListeTuru.Konu);
    }

    private void ListeyiDoldur(IEnumerable<Satir> satirlar, string ad, ListeTuru tur)
    {
        _listeTuru = tur;
        var liste = satirlar.ToList();
        Liste.ItemsSource = liste;
        if (liste.Count > 0) { Liste.SelectedIndex = 0; Liste.ScrollIntoView(liste[0]); }
        ListeBasligi.Text = $"{ad} ({liste.Count})";
        AutomationProperties.SetName(Liste, ad);
    }

    private void KonuGenisledi(object s, RoutedEventArgs e)
    {
        // Yalnızca kullanıcının üzerinde durup açtığı konu seslendirilir; olay üst dallara da çıkar.
        if (e.OriginalSource == s && s is TreeViewItem { IsKeyboardFocused: true, DataContext: KonuDugumu d }
            && _kullanici.KonuSayisiHaberi) Bildir(d.Ozet);
    }

    private void AgacTusu(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Right && Keyboard.Modifiers == ModifierKeys.None && Agac.SelectedItem is KonuDugumu { Altlar.Count: 0 } yaprak)
        {
            e.Handled = true;
            Bildir(yaprak.Ozet);
            return;
        }
        if (e.Key != Key.Enter || Agac.SelectedItem is not KonuDugumu d) return;
        e.Handled = true;
        if (_listeTuru != ListeTuru.Konu) KonuyuListele(d); // Arama sonuçları gösteriliyorsa konuya geri döner.
        ListeyeOdaklan();
    }

    /// <summary>Ağaçta harfe basınca o harfle başlayan sonraki görünür konuya gider.</summary>
    private void AgacHarf(object s, TextCompositionEventArgs e)
    {
        var harf = Sade.Metin(e.Text);
        if (harf.Length == 0) return;
        var gorunen = new List<KonuDugumu>();
        void Topla(IEnumerable<KonuDugumu> l) { foreach (var d in l) { gorunen.Add(d); if (d.Acik) Topla(d.Altlar); } }
        Topla(Kokler);
        int simdi = Agac.SelectedItem is KonuDugumu k ? gorunen.IndexOf(k) : -1;
        var hedef = Enumerable.Range(1, gorunen.Count).Select(i => gorunen[(simdi + i) % gorunen.Count])
            .FirstOrDefault(d => Sade.Metin(d.Baslik).StartsWith(harf));
        if (hedef is null) return;
        e.Handled = true;
        hedef.Secili = true;
        AgacaOdaklan();
    }

    private void KonuyaGit(int id)
    {
        if (YolBul(Kokler, id, []) is not { } yol) { Bildir("Bu konu listede bulunamadı."); return; }
        foreach (var d in yol.SkipLast(1)) d.Acik = true;
        var hedef = yol[^1];
        bool ayni = hedef.Secili;
        hedef.Secili = true;
        if (ayni) KonuyuListele(hedef);
        AgacaOdaklan();
    }

    private static List<KonuDugumu>? YolBul(IEnumerable<KonuDugumu> liste, int id, List<KonuDugumu> yol)
    {
        foreach (var d in liste)
        {
            List<KonuDugumu> yeni = [.. yol, d];
            if (d.Konu.Id == id) return yeni;
            if (YolBul(d.Altlar, id, yeni) is { } bulunan) return bulunan;
        }
        return null;
    }

    // ---- Odak ----

    private void AgacaOdaklan() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (Agac.SelectedItem is not KonuDugumu d) { Agac.Focus(); return; }
        var yol = new Stack<KonuDugumu>();
        for (KonuDugumu? x = d; x is not null; x = x.Ust) yol.Push(x);
        ItemsControl kap = Agac;
        foreach (var x in yol)
        {
            kap.UpdateLayout();
            if (kap.ItemContainerGenerator.ContainerFromItem(x) is not TreeViewItem t) break;
            kap = t;
        }
        (kap as TreeViewItem)?.BringIntoView();
        kap.Focus();
    });

    private void ListeyeOdaklan() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (Liste.Items.Count == 0) { Bildir("Liste boş."); return; }
        if (Liste.SelectedIndex < 0) Liste.SelectedIndex = 0;
        Liste.ScrollIntoView(Liste.SelectedItem);
        Liste.UpdateLayout();
        if (Liste.ItemContainerGenerator.ContainerFromItem(Liste.SelectedItem) is ListBoxItem o) o.Focus();
        else Liste.Focus();
    });

    private void AramayaGit(object s, RoutedEventArgs e) { AramaKutusu.Focus(); AramaKutusu.SelectAll(); }
    private void KonularaGit(object s, RoutedEventArgs e) => AgacaOdaklan();
    private void YazilaraGit(object s, RoutedEventArgs e) => ListeyeOdaklan();
    private void MetneGit(object s, RoutedEventArgs e) => YaziMetni.Focus();
    private void SonrakiBolum(object s, RoutedEventArgs e) => BolumDegistir(1);
    private void OncekiBolum(object s, RoutedEventArgs e) => BolumDegistir(-1);

    private void BolumDegistir(int yon)
    {
        int hedef = (OdakAlani() + yon + 4) % 4;
        if (hedef == 2 && Liste.Items.Count == 0) hedef = (hedef + yon + 4) % 4;
        AlanaGit(hedef);
    }

    private int OdakAlani() =>
        AramaKutusu.IsKeyboardFocusWithin ? 0 : Agac.IsKeyboardFocusWithin ? 1 : Liste.IsKeyboardFocusWithin ? 2 : 3;

    private void AlanaGit(int alan)
    {
        if (alan == 0) AramayaGit(this, new());
        else if (alan == 1) AgacaOdaklan();
        else if (alan == 2 && Liste.Items.Count > 0) ListeyeOdaklan();
        else YaziMetni.Focus();
    }

    // ---- Arama ----

    private void AramaTusu(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; Ara(); }
    }

    private void AraTiklandi(object s, RoutedEventArgs e) => Ara();

    private void Ara()
    {
        var sorgu = AramaKutusu.Text.Trim();
        if (sorgu.Length == 0) { Bildir("Aranacak kelimeyi yazın."); AramaKutusu.Focus(); return; }
        _sorgu = sorgu;
        if (IcindeAra.IsChecked == true) { _ = IcerikteAra(sorgu); return; }
        var bulunan = _arama.Bul(sorgu);
        if (bulunan.Count == 0) { Bildir($"“{sorgu}” için sonuç bulunamadı."); return; }
        ListeyiDoldur(bulunan.Select(b => new Satir(b.Oge, b.KonuAdi)), "Arama sonuçları", ListeTuru.Arama);
        Bildir($"{bulunan.Count} sonuç bulundu.");
        ListeyeOdaklan();
    }

    private void IcerikAramayaGit(object s, RoutedEventArgs e)
    {
        IcindeAra.IsChecked = true;
        AramayaGit(s, e);
    }

    private void BaslikAramayaGit(object s, RoutedEventArgs e)
    {
        IcindeAra.IsChecked = false;
        AramayaGit(s, e);
    }

    /// <summary>Kutunun adı kipi söyler; ekran okuyucu kullanıcısı nerede arayacağını duyar.</summary>
    private void AramaKipiDegisti(object s, RoutedEventArgs e) => AutomationProperties.SetName(AramaKutusu,
        IcindeAra.IsChecked == true ? "Yazıların içinde ara" : "Başlıklarda ara");

    private async Task IcerikteAra(string sorgu)
    {
        Bildir("Aranıyor…");
        try
        {
            var (bulunan, taranan) = await Task.Run(() => _icerik.Bul(sorgu, _kapanis.Token));
            // Dizinde olmayan kayıtlar (örneğin eski sürümün indirdiği Azerice yazılar) gösterilmez.
            var dizindekiler = _arama.YaziNolari.ToHashSet();
            bulunan.RemoveAll(o => !dizindekiler.Contains(o.Id));
            if (_sorgu != sorgu) return; // Bu sırada başka bir arama başlatıldı.
            var kapsam = taranan < _arama.YaziNolari.Count * 0.95
                ? $" Yalnızca kayıtlı {taranan} yazıda arandı. Hepsinde aramak için Dosya menüsünden bütün yazıları indirin." : "";
            if (bulunan.Count == 0) { Bildir($"“{sorgu}” için sonuç bulunamadı.{kapsam}"); return; }
            ListeyiDoldur(bulunan.Select(o => new Satir(o, _arama.KonuAdi(o.Id), Sorgu: sorgu)), "Arama sonuçları", ListeTuru.Arama);
            Bildir($"{bulunan.Count} sonuç bulundu.{kapsam}");
            ListeyeOdaklan();
        }
        catch (OperationCanceledException) { }
        catch (Exception h) { Bildir(HataMetni(h)); }
    }

    private void SonrakiEslesme(object s, RoutedEventArgs e) => EslesmeyeGit(1);
    private void OncekiEslesme(object s, RoutedEventArgs e) => EslesmeyeGit(-1);

    private string? _metinSorgu; // Yazıda bulma penceresine yazılan; arama kutusu değişince geçersiz olur.

    private void AramaMetniDegisti(object s, TextChangedEventArgs e) => _metinSorgu = null;

    private string MetinSorgusu => _metinSorgu ?? AramaKutusu.Text.Trim();

    private void YazidaBul(object s, RoutedEventArgs e)
    {
        var secili = Ayristirici.Temizle(YaziMetni.SelectedText);
        var p = new MetinSorPenceresi("Yazıda bul", "_Aranan kelime:", secili.Length is > 0 and <= 100 ? secili : MetinSorgusu, "_Bul",
            m => Sade.Metin(m).Length == 0 ? "Aranacak kelimeyi yazın." : null) { Owner = this };
        bool tamam = p.ShowDialog() == true;
        YaziMetni.Focus();
        if (!tamam) return;
        _metinSorgu = p.Metin;
        EslesmeyeGit(1);
    }

    private void EslesmeyeGit(int yon)
    {
        var sorgu = MetinSorgusu;
        if (sorgu.Length == 0) { YazidaBul(this, new()); return; }
        YereGit(Sade.Yerler(YaziMetni.Text, sorgu), yon, $"“{sorgu}” bu yazıda geçmiyor.", Cevresi);
    }

    private void SonrakiSual(object s, RoutedEventArgs e) => SualeGit(1);
    private void OncekiSual(object s, RoutedEventArgs e) => SualeGit(-1);

    private void SualeGit(int yon) => YereGit(Sualler.Yerler(YaziMetni.Text), yon, "Bu yazı suallere ayrılmamış.", yer =>
    {
        var m = YaziMetni.Text;
        int son = m.IndexOf('\n', yer);
        return m[yer..(son < 0 ? m.Length : son)].Trim();
    });

    /// <summary>İmleçten sonraki ya da önceki yere gider ve orayı söyler; sona gelince başa döner.</summary>
    private void YereGit(List<int> yerler, int yon, string yoksa, Func<int, string> okunus)
    {
        if (yerler.Count == 0) { Bildir(yoksa); return; }
        int simdi = YaziMetni.SelectionStart;
        int sira = yon > 0 ? yerler.FindIndex(y => y > simdi) : yerler.FindLastIndex(y => y < simdi);
        bool basaDondu = sira < 0;
        if (basaDondu) sira = yon > 0 ? 0 : yerler.Count - 1;
        ImleciKoy(yerler[sira]);
        YaziMetni.Focus();
        Bildir($"{sira + 1} / {yerler.Count}{(basaDondu ? (yon > 0 ? ", baştan" : ", sondan") : "")}: {okunus(yerler[sira])}");
    }

    private string Cevresi(int yer)
    {
        var m = YaziMetni.Text;
        int bas = Math.Max(m.LastIndexOf('\n', Math.Max(yer - 1, 0)) + 1, yer - 60);
        if (bas > 0 && m[bas - 1] is not ('\n' or ' ')) bas = m.IndexOf(' ', bas) is var b and >= 0 && b < yer ? b + 1 : yer;
        int son = m.IndexOf('\n', yer) is var n and >= 0 ? n : m.Length;
        if (son > yer + 100) son = m.LastIndexOf(' ', yer + 100) is var x && x > yer ? x : yer + 100;
        return m[bas..son];
    }

    private void ImleciKoy(int yer)
    {
        YaziMetni.CaretIndex = Math.Min(yer, YaziMetni.Text.Length);
        YaziMetni.UpdateLayout();
        int satir = YaziMetni.GetLineIndexFromCharacterIndex(YaziMetni.CaretIndex);
        if (satir >= 0) YaziMetni.ScrollToLine(satir);
    }

    // ---- Sık kullanılanlar ve geçmiş ----

    private void SikGoster(object s, RoutedEventArgs e)
    {
        if (_kullanici.SikKullanilanlar.Count == 0) { Bildir("Sık kullanılan yazı yok." + Ipucu("Açık yazıyı eklemek", Komutlar.SikDegistir)); return; }
        SikDoldur();
        ListeyeOdaklan();
    }

    private void SikDoldur() => ListeyiDoldur(
        _kullanici.SikKullanilanlar.Select(o => new Satir(o, _arama.KonuAdi(o.Id))), "Sık kullanılanlar", ListeTuru.Sik);

    private void GecmisGoster(object s, RoutedEventArgs e)
    {
        KonumuSakla();
        if (_kullanici.Gecmis.Count == 0) { Bildir("Henüz yazı okunmadı."); return; }
        ListeyiDoldur(_kullanici.Gecmis.Select(g => new Satir(new Oge(OgeTuru.Yazi, g.Id, g.Baslik), _arama.KonuAdi(g.Id), g.Konum)),
            "Son okunanlar", ListeTuru.Gecmis);
        ListeyeOdaklan();
    }

    private void SikDegistir(object s, RoutedEventArgs e)
    {
        if (_yazi is null) return;
        bool eklendi = _kullanici.SikDegistir(_yazi.Id, _yazi.Baslik);
        if (_listeTuru == ListeTuru.Sik) SikDoldur();
        Bildir(!_kullanici.Kaydet(_kullaniciDosyasi) ? "Sık kullanılanlar diske kaydedilemedi."
            : eklendi ? "Sık kullanılanlara eklendi." : "Sık kullanılanlardan çıkarıldı.");
    }

    /// <summary>Kullanıcının kendi listelerinden seçili satırı çıkarır.</summary>
    private void SeciliyiCikar()
    {
        if (Liste.SelectedItem is not Satir r) return;
        if (_listeTuru == ListeTuru.Listeler) { if (r.Liste is not null) ListeSil(r.Liste); return; }
        if (_listeTuru == ListeTuru.Kendi) _acikListe!.Yazilar.RemoveAll(o => o.Id == r.Oge.Id);
        else if (_listeTuru == ListeTuru.Sik) _kullanici.SikKullanilanlar.RemoveAll(o => o.Id == r.Oge.Id);
        else if (_listeTuru == ListeTuru.Gecmis) _kullanici.Gecmis.RemoveAll(g => g.Id == r.Oge.Id);
        else if (_listeTuru == ListeTuru.YerImi) _kullanici.YerImleri.Remove(r.Imi!);
        else if (_listeTuru == ListeTuru.Indirilen)
        {
            if (_ses.Yuklu && _ses.YaziId == r.Oge.Id) { Bildir("Bu yazının sesi açık. Silmek için önce sesi durdurun."); return; }
            if (MessageBox.Show(this, $"“{r.Baslik}” yazısının indirilmiş sesleri silinsin mi? Yeniden indirilebilir.", "Dinimiz İslam",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) { ListeyeOdaklan(); return; }
            if (_sesler.Sil(r.Oge.Id).Kalan > 0) { Bildir("Seslerin bir kısmı kullanımda, silinemedi."); ListeyeOdaklan(); return; }
        }
        else return;
        _kullanici.Kaydet(_kullaniciDosyasi);
        int sira = Liste.SelectedIndex;
        var ad = AutomationProperties.GetName(Liste);
        ListeyiDoldur(Liste.Items.Cast<Satir>().Where(x => x != r).ToList(), ad, _listeTuru);
        Bildir($"Çıkarıldı: {r.Baslik}");
        if (Liste.Items.Count == 0) { if (_listeTuru == ListeTuru.Kendi) ListeleriGoster(_acikListe); else AgacaOdaklan(); return; }
        Liste.SelectedIndex = Math.Min(sira, Liste.Items.Count - 1);
        ListeyeOdaklan();
    }

    private void GecmisVarMi(object s, CanExecuteRoutedEventArgs e) => e.CanExecute = _kullanici.Gecmis.Count > 0;

    private void DevamEt(object s, RoutedEventArgs e)
    {
        if (_yazi is not null) { YaziMetni.Focus(); return; }
        if (_kullanici.Gecmis.FirstOrDefault() is { } g) _ = YaziAc(g.Id, g.Konum);
    }

    private void KonumuSakla()
    {
        if (_yazi is not null) _kullanici.Okundu(_yazi.Id, _yazi.Baslik, YaziMetni.CaretIndex);
        _kullanici.YaziBoyutu = YaziMetni.FontSize;
        _kullanici.SesDuzeyi = _ses.Duzey;
        _ses.YeriSakla();
        _kullanici.Kaydet(_kullaniciDosyasi);
    }

    // ---- Ses ----

    private void SesVarMi(object s, CanExecuteRoutedEventArgs e) => e.CanExecute = _ses?.Yuklu == true;

    private void Oynat(object s, RoutedEventArgs e)
    {
        // Açık yazının kendi sesi varsa öncelik onundur; yoksa çalmakta olan denetlenir.
        var ilk = _yazi?.Sesler.FirstOrDefault();
        if (_ses.Yuklu && (ilk is null || _listeVideosu || _ses.YaziId == _yazi!.Id)) _ses.OynatDuraklat();
        else if (ilk is not null) SesCal(_yazi!.Sesler[_kullanici.KalinanSes(_yazi.Sesler)]);
        else Bildir("Bu yazıda ses yok.");
    }

    /// <summary>Boşluk, çalmakta olanı duraklatır ve sürdürür; metindeyken yazının sesini de başlatır. Kutu ve düğmelerde kendi işini yapar.</summary>
    private void BoslukTusu(KeyEventArgs e)
    {
        if (e.Key != Key.Space || Keyboard.Modifiers != ModifierKeys.None) return;
        bool metinde = Keyboard.FocusedElement == YaziMetni;
        if (!metinde && Keyboard.FocusedElement is not (TreeViewItem or ListBoxItem)) return;
        if (!_ses.Yuklu && !(metinde && _yazi?.Sesler.Count > 0)) return;
        e.Handled = true;
        if (e.IsRepeat) return;
        if (_ses.Yuklu) _ses.OynatDuraklat(); else Oynat(this, e);
    }

    private void SesCal(Baglanti b)
    {
        SirayiBitir();
        var sesler = _yazi!.Sesler;
        _listeVideosu = false;
        _ses.Cal(_yazi.Id, sesler, sesler.IndexOf(b));
    }

    private void SesOnceki(object s, RoutedEventArgs e) => _ses.BolumDegistir(-1);
    private void SesSonraki(object s, RoutedEventArgs e) => _ses.BolumDegistir(1);

    private void SesBilgi(object s, RoutedEventArgs e) => _ses.Bilgi(_ses.BolumSonundaDur ? ". Bölüm bitince duracak" : _uyku.IsEnabled ? $". Uyku zamanlayıcısı: {KalanUyku()}" : "");
    private void SesGeri(object s, RoutedEventArgs e) => _ses.Atla(-1);
    private void SesIleri(object s, RoutedEventArgs e) => _ses.Atla(1);
    private void SesKis(object s, RoutedEventArgs e) => _ses.SesAyarla(-0.1);
    private void SesAc(object s, RoutedEventArgs e) => _ses.SesAyarla(0.1);

    private void SesBasa(object s, RoutedEventArgs e) => _ses.BasaAl();

    // ---- Uyku zamanlayıcısı ----

    private static readonly int[] UykuSureleri = [10, 15, 20, 30, 45, 60, 90, 120];

    private void UykuAyarla(object s, RoutedEventArgs e)
    {
        bool kurulu = _uyku.IsEnabled || _ses.BolumSonundaDur, yuklu = _ses.Yuklu;
        var secenekler = UykuSureleri.Select(d => $"{d} dakika sonra").ToList();
        if (yuklu) secenekler.Add("Bu bölüm bitince");
        if (kurulu) secenekler.Add("Zamanlayıcıyı kapat");
        var p = new SecimPenceresi(_uyku.IsEnabled ? $"Uyku zamanlayıcısı, {KalanUyku()}" : "Uyku zamanlayıcısı, ses ne zaman dursun?",
            secenekler, Math.Max(0, Array.IndexOf(UykuSureleri, _kullanici.UykuDakika))) { Owner = this };
        if (p.ShowDialog() != true || p.Secilen < 0) return;
        _uyku.Stop();
        _ses.BolumSonundaDur = false;
        if (p.Secilen < UykuSureleri.Length)
        {
            _kullanici.UykuDakika = UykuSureleri[p.Secilen];
            _kullanici.Kaydet(_kullaniciDosyasi);
            _uyku.Interval = TimeSpan.FromMinutes(_kullanici.UykuDakika);
            _uykuBitis = DateTime.UtcNow + _uyku.Interval;
            _uyku.Start();
            Bildir($"Ses {_kullanici.UykuDakika} dakika sonra duracak.");
        }
        else if (yuklu && p.Secilen == UykuSureleri.Length) { _ses.BolumSonundaDur = true; Bildir("Ses bu bölüm bitince duracak."); }
        else Bildir("Uyku zamanlayıcısı kapatıldı.");
    }

    private string KalanUyku() => $"{SesOynatici.Sure(TimeSpan.FromSeconds(Math.Max(0, Math.Round((_uykuBitis - DateTime.UtcNow).TotalSeconds))))} kaldı";

    private void UykuDoldu()
    {
        _uyku.Stop();
        if (!_ses.Caliyor && _siraArama is not null) { SirayiBitir(); Durum.Text = "Uyku zamanlayıcısı art arda çalmayı durdurdu."; return; }
        if (!_ses.SessizDuraklat()) return;
        _kullanici.Kaydet(_kullaniciDosyasi);
        Durum.Text = "Uyku zamanlayıcısı sesi duraklattı."; // Uyuyanı uyandırmamak için seslendirilmez.
    }

    // ---- Ses indirme ----

    private async void SesleriIndir(object s, RoutedEventArgs e)
    {
        if (_sesIndirme is not null) { _sesIndirme.Cancel(); return; }
        if (_yazi is not { } yazi) { Bildir("Önce sesini indirmek istediğiniz yazıyı açın."); return; }
        var sesler = yazi.Baglantilar.Where(b => b.Tur == BaglantiTuru.Ses).ToList();
        if (sesler.Count == 0) { Bildir(yazi.Sesler.Count > 0 ? "Bu yazıdaki videolar indirilemez, yalnızca internetle izlenir." : "Bu yazıda ses yok."); return; }
        int eksik = sesler.Count(b => _sesler.Yerel(yazi.Id, b) is null);
        if (eksik == 0) { Bildir("Bu yazının sesleri zaten indirilmiş."); return; }
        var iptal = _sesIndirme = new CancellationTokenSource();
        Bildir($"{eksik} ses indiriliyor.{Ipucu("Durdurmak", Komutlar.SesIndir)}");
        var son = Durum.Text;
        try
        {
            var ilerleme = new Progress<(int Sira, int Yuzde)>(i =>
            {
                // Bu sırada başka bir bildirim yazıldıysa üstüne yazılmaz.
                if (_sesIndirme == iptal && i.Yuzde % 10 == 0 && Durum.Text == son) Durum.Text = son = $"Ses indiriliyor: {i.Sira} / {sesler.Count}, yüzde {i.Yuzde}";
            });
            await _sesler.Indir(yazi.Id, sesler, ilerleme, iptal.Token);
            _sesIndirme = null;
            Bildir($"Sesler indirildi: {yazi.Baslik}. Artık internetsiz de çalar.");
        }
        catch (OperationCanceledException) when (iptal.IsCancellationRequested)
        {
            Bildir("Ses indirme durduruldu. İnen bölümler duruyor.");
        }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { Bildir("Ses diske kaydedilemedi. Boş yer kalmamış olabilir."); }
        catch (Exception h) { Bildir("Ses indirilemedi. " + (h is SayfaYokException ? "Dosya sitede yok." : HataMetni(h))); }
        finally { _sesIndirme = null; }
    }

    private void IndirilenleriGoster(object s, RoutedEventArgs e)
    {
        var l = _sesler.Yazilar();
        if (l.Count == 0) { Bildir("İndirilmiş ses yok." + Ipucu("Açık yazının seslerini indirmek", Komutlar.SesIndir)); return; }
        ListeyiDoldur(l.Select(id => new Satir(new Oge(OgeTuru.Yazi, id, _yazilar.Kayitli(id)?.Baslik ?? $"{id} numaralı yazı"), _arama.KonuAdi(id))),
            "İndirilen sesler", ListeTuru.Indirilen);
        ListeyeOdaklan();
    }

    // ---- Yer imleri ----

    private void YerImiOlurMu(object s, CanExecuteRoutedEventArgs e) =>
        e.CanExecute = _yazi is not null || (_listeTuru == ListeTuru.YerImi && Liste.IsKeyboardFocusWithin);

    private void YerImiEkle(object s, RoutedEventArgs e)
    {
        YerImi? eski;
        YerImi yeni;
        bool listede = _listeTuru == ListeTuru.YerImi && Liste.IsKeyboardFocusWithin;
        if (listede)
        {
            if (Liste.SelectedItem is not Satir { Imi: { } secili }) return;
            eski = yeni = secili;
        }
        else
        {
            if (_yazi is null) return;
            int satir = YaziMetni.GetLineIndexFromCharacterIndex(YaziMetni.CaretIndex);
            eski = _kullanici.YerImleri.Find(y => y.YaziId == _yazi.Id && YaziMetni.GetLineIndexFromCharacterIndex(y.Yer(YaziMetni.Text)) == satir);
            yeni = eski ?? YerImi.Yap(_yazi.Id, _yazi.Baslik, YaziMetni.Text, YaziMetni.CaretIndex);
        }
        var p = new YerImiPenceresi(yeni.Alinti, yeni.Not, eski is null) { Owner = this };
        bool tamam = p.ShowDialog() == true;
        if (tamam)
        {
            int sira = eski is null ? 0 : _kullanici.YerImleri.IndexOf(eski);
            if (eski is not null) _kullanici.YerImleri.RemoveAt(sira);
            if (!p.Silinsin) _kullanici.YerImleri.Insert(sira, yeni with { Not = p.Not });
            int secim = Liste.SelectedIndex;
            if (_listeTuru == ListeTuru.YerImi)
            {
                YerImleriniDoldur();
                if (Liste.Items.Count > 0) Liste.SelectedIndex = Math.Min(secim, Liste.Items.Count - 1);
            }
            Bildir(!_kullanici.Kaydet(_kullaniciDosyasi) ? "Yer imi diske kaydedilemedi."
                : p.Silinsin ? "Yer imi silindi." : eski is null ? "Yer imi eklendi." : "Yer imi kaydedildi.");
        }
        if (!listede) YaziMetni.Focus();
        else if (Liste.Items.Count > 0) ListeyeOdaklan();
        else AgacaOdaklan();
    }

    private void YerImleriGoster(object s, RoutedEventArgs e)
    {
        if (_kullanici.YerImleri.Count == 0) { Bildir("Yer imi yok." + Ipucu("Yazıda bulunduğunuz yeri işaretlemek", Komutlar.YerImiEkle)); return; }
        YerImleriniDoldur();
        ListeyeOdaklan();
    }

    private void YerImleriniDoldur() => ListeyiDoldur(_kullanici.YerImleri.Select(y =>
        new Satir(new Oge(OgeTuru.Yazi, y.YaziId, y.Not.Length > 0 ? y.Not : y.Alinti), y.Baslik, Imi: y)), "Yer imleri", ListeTuru.YerImi);

    private void SonrakiYerImi(object s, RoutedEventArgs e) => YerImineGit(1);
    private void OncekiYerImi(object s, RoutedEventArgs e) => YerImineGit(-1);

    private void YerImineGit(int yon)
    {
        var l = _kullanici.YerImleri.Where(y => y.YaziId == _yazi!.Id).Select(y => (Yer: y.Yer(YaziMetni.Text), Imi: y)).OrderBy(y => y.Yer).ToList();
        if (l.Count == 0) { Bildir("Bu yazıda yer imi yok." + Ipucu("Eklemek", Komutlar.YerImiEkle)); return; }
        int simdi = YaziMetni.CaretIndex;
        int sira = yon > 0 ? l.FindIndex(y => y.Yer > simdi) : l.FindLastIndex(y => y.Yer < simdi);
        if (sira < 0) sira = yon > 0 ? 0 : l.Count - 1;
        ImleciKoy(l[sira].Yer);
        YaziMetni.Focus();
        var imi = l[sira].Imi;
        Bildir($"{sira + 1} / {l.Count}: {(imi.Not.Length > 0 ? $"{imi.Not}. " : "")}{imi.Alinti}");
    }

    // ---- Yeni yazılar ve günün yazısı ----

    /// <returns>Yeni yazı sayısı; siteye ulaşılamazsa eksi bir.</returns>
    private async Task<int> YenilereBak()
    {
        using var iptal = CancellationTokenSource.CreateLinkedTokenSource(_kapanis.Token);
        iptal.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            int n = _yeniler.Ekle(Ayristirici.SonGuncellenenler(await _site.SayfaAl("", iptal.Token)), DateTime.UtcNow);
            _yeniDenetimi = DateTime.UtcNow;
            return n;
        }
        catch (Exception h) when (h is HttpRequestException or OperationCanceledException or SayfaYokException or DisAdresException) { return -1; }
    }

    /// <summary>Haberler art arda gelip birbirini kesmesin diye ikisi tek cümle dizisinde söylenir.</summary>
    private async Task AcilistaYenilereBak()
    {
        var surum = _kullanici.SurumDenetimi ? YeniSurum() : Task.FromResult<Version?>(null);
        int n = _kullanici.YeniYaziDenetimi ? await YenilereBak() : 0;
        var l = new List<string>();
        if (n > 0) l.Add($"Sitede {n} yeni yazı var.{Ipucu("Görmek", Komutlar.YeniYazilar)}");
        try { if (await surum is { } y) l.Add($"Uygulamanın {Guncelleme.Yaz(y)} sürümü çıktı. İndirmek için Yardım menüsünden “Güncellemeleri denetle”yi seçin."); }
        catch (Exception h) when (h is HttpRequestException or OperationCanceledException) { } // Açılışta sessiz kalınır.
        if (l.Count > 0 && !_kapanis.IsCancellationRequested) Bildir(string.Join(" ", l));
    }

    /// <returns>Yayımlanan sürüm bundan yeniyse numarası, değilse boş.</returns>
    private async Task<Version?> YeniSurum() =>
        await new Guncelleme().SonSurum(_kapanis.Token) is { } y && y > Guncelleme.Uclu(typeof(App).Assembly.GetName().Version!) ? y : null;

    private async void GuncellemeleriDenetle(object s, RoutedEventArgs e)
    {
        Bildir("Güncellemelere bakılıyor…");
        try
        {
            if (await YeniSurum() is not { } y) { Bildir($"Yeni sürüm yok. Kullandığınız sürüm: {Surum}."); return; }
            Durum.Text = $"Yeni sürüm: {Guncelleme.Yaz(y)}";
            if (MessageBox.Show(this, $"{Guncelleme.Yaz(y)} sürümü çıktı. Kullandığınız sürüm: {Surum}. İndirme sayfası tarayıcınızda açılsın mı?", "Dinimiz İslam",
                MessageBoxButton.OKCancel, MessageBoxImage.Information) == MessageBoxResult.OK) Tarayici(Guncelleme.IndirmeSayfasi);
        }
        catch (Exception h) when (h is HttpRequestException or OperationCanceledException)
        { if (!_kapanis.IsCancellationRequested) Bildir("Güncellemelere bakılamadı. İnternet bağlantınızı denetleyin."); }
    }

    private async void YenileriGoster(object s, RoutedEventArgs e)
    {
        bool ulasildi = true;
        if (DateTime.UtcNow - _yeniDenetimi > TimeSpan.FromMinutes(10)) { Bildir("Yeni yazılara bakılıyor…"); ulasildi = await YenilereBak() >= 0; }
        if (_yeniler.Liste.Count == 0) { Bildir(ulasildi ? "Yeni yazı bulunamadı." : "Siteye ulaşılamadı. İnternet bağlantınızı denetleyin."); return; }
        ListeyiDoldur(_yeniler.Liste.Select(y => new Satir(new Oge(OgeTuru.Yazi, y.Id, y.Baslik), $"{y.Tarih.ToLocalTime():d MMMM}")), "Yeni yazılar", ListeTuru.Yeni);
        Bildir($"{_yeniler.Liste.Count} yazı.{(ulasildi ? "" : " Siteye ulaşılamadı, eski liste gösteriliyor.")}");
        ListeyeOdaklan();
    }

    private Oge? GununYazisi()
    {
        var gun = DateOnly.FromDateTime(DateTime.Now);
        if (_kullanici.GununSecimi is { } g && g.Konum == gun.DayNumber) return new Oge(OgeTuru.Yazi, g.Id, g.Baslik);
        if (Cekirdek.YeniYazilar.GununYazisi(_dizin, gun, _kullanici.Gecmis.Select(x => x.Id).ToHashSet()) is not { } o) return null;
        _kullanici.GununSecimi = new(o.Id, o.Baslik, gun.DayNumber);
        return o;
    }

    private void VideolaraGit(object s, RoutedEventArgs e) => KonuyaGit(VideoArsivi.Kok);

    private void GununYazisiniAc(object s, RoutedEventArgs e) { if (GununYazisi() is { } o) _ = YaziAc(o.Id); }

    // ---- Kurulum ----

    private void KurTiklandi(object s, RoutedEventArgs e)
    {
        var k = Kurulum.Varsayilan;
        if (MessageBox.Show(this, (k.KuruluMu ? "Kurulu sürümün yerine bu sürüm konsun mu?" : "Uygulama bu bilgisayara kurulsun mu? Başlat menüsüne ve masaüstüne kısayol eklenir.")
            + " Ayarlarınız ve yer imleriniz değişmez.", "Dinimiz İslam", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        try
        {
            k.Kur(Environment.ProcessPath!, Surum);
            Bildir("Kuruldu. Uygulamayı artık Başlat menüsünden ya da masaüstünden açabilirsiniz.");
        }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException or COMException)
        { Bildir("Kurulamadı. Kurulu uygulama açıksa kapatıp yeniden deneyin."); }
    }

    private static string Surum => Guncelleme.Yaz(typeof(App).Assembly.GetName().Version!);

    // ---- Yönlenen adresler ----

    /// <summary>Sitenin yönlendirdiği satırı hedefine göre açar: yazı ve konu uygulamada, video oynatıcıda, gerisi tarayıcıda.</summary>
    private async Task AdresAc(string adres, string baslik)
    {
        bool arsiv = VideoArsivi.ArsivMi(adres);
        if (!arsiv && !Ayristirici.SiteIci(new Uri(adres))) { Tarayici(adres); return; }
        _acilan?.Cancel();
        var iptal = _acilan = new CancellationTokenSource();
        Durum.Text = "Açılıyor…";
        var haber = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        haber.Tick += (_, _) => { haber.Stop(); Bildir("Açılıyor…"); };
        haber.Start();
        try
        {
            if (arsiv)
            {
                var video = VideoArsivi.Video(await _site.SayfaAl(adres, TimeSpan.FromSeconds(8), iptal.Token), adres);
                if (iptal.IsCancellationRequested) return;
                if (video is null) Bildir("Bu tarihte yayımlanmış bölüm yok.");
                else ListeVideosuCal(video);
                return;
            }
            var hedef = await _site.HedefBul(adres, iptal.Token);
            if (iptal.IsCancellationRequested) return;
            if (Ayristirici.YerelSayfa(hedef) is { } y)
            {
                if (y.Tur == OgeTuru.Yazi) await YaziAc(y.Id);
                else if (_dizin.Konular.ContainsKey(y.Id)) { Durum.Text = "Konu açıldı."; KonuyaGit(y.Id); }
                else { Bildir("Bu konu tarayıcıda açılıyor."); Tarayici(hedef.AbsoluteUri); }
            }
            else if (VideoArsivi.KonuNo(hedef) is { } no && _dizin.Konular.ContainsKey(no)) { Durum.Text = "Konu açıldı."; KonuyaGit(no); }
            else if (Ayristirici.Video(hedef) is not null) ListeVideosuCal(new Baglanti(BaglantiTuru.Video, baslik, hedef.AbsoluteUri));
            else { Bildir("Bu sayfa tarayıcıda açılıyor."); Tarayici(hedef.AbsoluteUri); }
        }
        catch (Exception h) { if (!iptal.IsCancellationRequested) Bildir(HataMetni(h)); }
        finally { haber.Stop(); }
    }

    private void ListeVideosuCal(Baglanti b)
    {
        SirayiBitir();
        _listeVideosu = true;
        _ses.Cal(0, [b], 0);
        CommandManager.InvalidateRequerySuggested();
    }

    // ---- Toplu indirme ----

    private void TumunuIndirTiklandi(object s, RoutedEventArgs e)
    {
        if (_indirme is not null) _indirme.Cancel();
        else _ = YazilariIndir(_arama.YaziNolari.ToList());
    }

    /// <param name="konu">Yalnızca bir konu indiriliyorsa adı.</param>
    private async Task YazilariIndir(List<int> nolar, string? konu = null)
    {
        if (_indirme is not null) return;
        int eksik = nolar.Except(_yazilar.Kayitlilar().Select(k => k.Id)).Count();
        if (eksik == 0) { Bildir("Bu yazıların hepsi zaten kayıtlı."); return; }
        _indirme = new CancellationTokenSource();
        IndirMenu.Header = "İ_ndirmeyi durdur";
        Bildir($"{(konu is null ? "" : $"{konu}: ")}{eksik} yazı indiriliyor. Site yorulmasın diye yavaş iner; bu sırada okumaya devam edebilirsiniz.");
        try
        {
            var ilerleme = new Progress<(int Biten, int Toplam)>(i =>
            {
                if (_indirme is not null && i.Biten % 20 == 0) Durum.Text = $"Yazılar indiriliyor: {i.Biten} / {i.Toplam}";
            });
            var (indirilen, atlanan) = await _yazilar.TumunuIndir(nolar, ilerleme, iptal: _indirme.Token);
            Bildir($"İndirme bitti. {indirilen} yazı indirildi." + (atlanan > 0 ? $" {atlanan} yazı sitede açılamadı." : ""));
        }
        catch (OperationCanceledException) when (_indirme.IsCancellationRequested)
        {
            Bildir("İndirme durduruldu. Yeniden başlattığınızda kaldığı yerden sürer.");
        }
        catch (Exception h) { Bildir("İndirme yarıda kaldı, sonra kaldığı yerden sürdürebilirsiniz. " + HataMetni(h)); }
        finally { _indirme = null; IndirMenu.Header = "_Bütün yazıları indir"; }
    }

    // ---- Liste ve yazı ----

    private void ListeTusu(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; SeciliyiAc(); }
        else if (e.Key == Key.Escape) { e.Handled = true; if (_listeTuru == ListeTuru.Kendi) ListeleriGoster(_acikListe); else AgacaOdaklan(); }
        else if (e.Key == Key.Delete) { e.Handled = true; SeciliyiCikar(); }
    }

    private void ListeCift(object s, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && ItemsControl.ContainerFromElement(Liste, (DependencyObject)e.OriginalSource) is ListBoxItem)
            SeciliyiAc();
    }

    private void SeciliyiAc()
    {
        if (Liste.SelectedItem is not Satir { Oge: var o } satir) return;
        if (_listeTuru == ListeTuru.Listeler) { if (satir.Liste is { } l) ListeyiAc(l); else YeniListeOlustur(); return; }
        switch (o.Tur)
        {
            case OgeTuru.Konu: KonuyaGit(o.Id); break;
            case OgeTuru.Dis: _ = AdresAc(o.Adres!, o.Baslik); break;
            default: _ = YaziAc(o.Id, satir.Konum, sorgu: satir.Sorgu, imi: satir.Imi); break;
        }
    }

    private async Task YaziAc(int id, int konum = 0, bool geri = false, string? sorgu = null, YerImi? imi = null)
    {
        _acilan?.Cancel();
        var iptal = _acilan = new CancellationTokenSource();
        Durum.Text = "Yazı açılıyor…";
        // Kayıtlı yazılar anında açılır; yalnızca bekleme uzarsa sesli haber verilir.
        var haber = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        haber.Tick += (_, _) => { haber.Stop(); Bildir("Yazı açılıyor…"); };
        haber.Start();
        try
        {
            var yazi = await _yazilar.YaziAl(id, iptal.Token);
            if (iptal.IsCancellationRequested) return;

            if (geri) _gecmis.Pop();
            else if (_yazi is { } onceki && onceki.Id != id) _gecmis.Push((onceki.Id, YaziMetni.CaretIndex));
            KonumuSakla();
            _yazi = yazi;
            if (sorgu is not null) _metinSorgu = sorgu;
            _listeVideosu = false;
            YaziYolu.Text = yazi.KonuYolu.Length > 0 ? yazi.KonuYolu : "Yazı metni";
            YaziMetni.Text = yazi.Baslik + "\n" + yazi.Metin;
            Title = $"{yazi.Baslik} - Dinimiz İslam";
            if (imi is not null) konum = imi.Yer(YaziMetni.Text);
            List<int> yerler = sorgu is null ? [] : Sade.Yerler(YaziMetni.Text, sorgu);
            // Eşleşme varsa başlıktakine değil, metindeki ilkine git.
            if (yerler.Count > 0) konum = yerler.Find(y => y > yazi.Baslik.Length) is var y and > 0 ? y : yerler[0];
            if (konum == 0) { YaziMetni.CaretIndex = 0; YaziMetni.ScrollToHome(); }
            else ImleciKoy(konum);
            YaziMetni.Focus();
            KonumuSakla();
            var haberler = new List<string>();
            int ses = yazi.Sesler.Count, diger = yazi.Baglantilar.Count - ses;
            if (ses > 0 && _kullanici.SesHaberi) haberler.Add($"Ses mevcut{(ses > 1 ? $", {ses} bölüm" : "")}. Oynatmak için boşluk tuşu.");
            if (yerler.Count > 0) haberler.Add($"{yerler.Count} yerde geçiyor.{Ipucu("Sonraki", Komutlar.SonrakiEslesme)}");
            else if (diger > 0 && _kullanici.BaglantiHaberi) haberler.Add($"{diger} bağlantı var.{Ipucu("Açmak", Komutlar.Baglantilar)}");
            if (_kullanici.SualHaberi && Sualler.Yerler(YaziMetni.Text).Count is var sual and > 1) haberler.Add($"{sual} sual var.{Ipucu("Sonraki sual", Komutlar.SonrakiSual)}");
            if (_kullanici.YerImleri.Count(y => y.YaziId == id) is var isaret and > 0) haberler.Add($"{isaret} yer imi var.");
            if (ses > 0) YaziYolu.Text += " (ses mevcut)";
            if (haberler.Count > 0) Bildir(string.Join(" ", haberler));
            else Durum.Text = "Yazı açıldı.";
            CommandManager.InvalidateRequerySuggested();
        }
        catch (DisAdresException h)
        {
            if (iptal.IsCancellationRequested) return;
            Bildir("Bu sayfa tarayıcıda açılıyor.");
            Tarayici(h.Hedef.AbsoluteUri);
        }
        catch (Exception h)
        {
            if (iptal.IsCancellationRequested) return;
            Bildir(HataMetni(h));
        }
        finally { haber.Stop(); }
    }

    private static string HataMetni(Exception h) => h switch
    {
        SayfaYokException => "Bu yazı siteden kaldırılmış.",
        YapiDegismisException => "Sayfa okunamadı. Sitenin tasarımı değişmiş olabilir.",
        HttpRequestException or TaskCanceledException => "Siteye ulaşılamadı. İnternet bağlantınızı denetleyin.",
        _ => "Beklenmeyen bir hata oluştu: " + h.Message
    };

    private void MetinTusu(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; ListeyeOdaklan(); }
    }

    private void YaziVarMi(object s, CanExecuteRoutedEventArgs e) => e.CanExecute = _yazi is not null;
    private void GeriOlurMu(object s, CanExecuteRoutedEventArgs e) => e.CanExecute = _gecmis.Count > 0;

    private void GeriGit(object s, RoutedEventArgs e)
    {
        if (_gecmis.TryPeek(out var o)) _ = YaziAc(o.Id, o.Konum, geri: true);
    }

    private void BaglantilariAc(object s, RoutedEventArgs e)
    {
        if (_yazi is null) return;
        if (_yazi.Baglantilar.Count == 0) { Bildir("Bu yazıda bağlantı yok."); return; }
        var p = new BaglantiPenceresi(_yazi.Baglantilar) { Owner = this };
        if (p.ShowDialog() != true || p.Secilen is not { } b) return;
        switch (b.Tur)
        {
            case BaglantiTuru.Yazi: _ = YaziAc(b.Id); break;
            case BaglantiTuru.Konu: KonuyaGit(b.Id); break;
            case BaglantiTuru.Ses or BaglantiTuru.Video: SesCal(b); break;
            default: _ = AdresAc(b.Adres, b.Metin); break;
        }
    }

    private void TarayicidaAc(object s, RoutedEventArgs e)
    {
        if (_yazi is not null) Tarayici($"{Ayristirici.Kok}detay.asp?Aid={_yazi.Id}");
    }

    private void Tarayici(string adres)
    {
        // Yalnızca web adresleri açılır; siteden gelen başka tür adresler çalıştırılmaz.
        if (!Uri.TryCreate(adres, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) return;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { Bildir("Tarayıcı açılamadı."); }
    }

    private void YaziyiKopyala(object s, RoutedEventArgs e)
    {
        if (_yazi is null) return;
        Panoya(() => Clipboard.SetText(KaynakliMetin()), "Yazı kopyalandı.");
    }

    private string YaziAdresi => $"{Ayristirici.Kok}detay.asp?Aid={_yazi!.Id}";

    private string KaynakliMetin() => $"{YaziMetni.Text.ReplaceLineEndings()}\r\n\r\nKaynak: {YaziAdresi}";

    private void Panoya(Action koy, string sonuc)
    {
        try { koy(); Bildir(sonuc); }
        catch (ExternalException) { Bildir("Pano meşgul, kopyalanamadı. Yeniden deneyin."); }
    }

    // ---- Sağ tık menüsü ----

    /// <summary>Seçim yoksa imleci tıklanan yere alır; böylece paragraf ve yer imi seçenekleri orası için çalışır.</summary>
    private void SagTiklandi(object s, MouseButtonEventArgs e)
    {
        YaziMetni.Focus();
        if (YaziMetni.SelectionLength > 0) return;
        int yer = YaziMetni.GetCharacterIndexFromPoint(e.GetPosition(YaziMetni), true);
        if (yer >= 0) YaziMetni.CaretIndex = yer;
    }

    private void SagTikAciliyor(object s, ContextMenuEventArgs e)
    {
        if (_yazi is not { } yazi) { e.Handled = true; return; }
        var m = YaziMetni.ContextMenu!;
        AutomationProperties.SetName(m, "Yazı seçenekleri");
        m.Items.Clear();
        void Ekle(ICommand k, string? ad = null, string? tus = null)
        {
            var o = new MenuItem { Command = k, CommandTarget = YaziMetni };
            if (ad is not null) o.Header = ad;
            if (tus is not null) o.InputGestureText = tus;
            m.Items.Add(o);
        }
        bool secili = YaziMetni.SelectionLength > 0;
        string neyi = secili ? "Seçili bölümü" : "Yazıyı";
        if (secili)
        {
            Ekle(ApplicationCommands.Copy, "Seçili metni _kopyala", "Ctrl+C");
            Ekle(Komutlar.SeciliAra);
        }
        Ekle(Komutlar.ParagrafKopyala);
        Ekle(Komutlar.Kopyala, "Yazının _tamamını kopyala");
        Ekle(Komutlar.AdresKopyala);
        Ekle(ApplicationCommands.SelectAll, "Tümünü _seç", "Ctrl+A");
        m.Items.Add(new Separator());
        if (secili) { Ekle(Komutlar.ResimKopyala); Ekle(Komutlar.ResimKaydet); }
        Ekle(Komutlar.MetinKaydet);
        Ekle(Komutlar.YazidaBul);
        Ekle(Komutlar.Paylas, neyi + " pa_ylaş…");
        m.Items.Add(new Separator());
        Ekle(Komutlar.SikDegistir, _kullanici.SikMi(yazi.Id) ? "Sık kullanılanlardan çı_kar" : "Sık k_ullanılanlara ekle");
        Ekle(Komutlar.ListeyeEkle);
        Ekle(Komutlar.YerImiEkle);
        if (yazi.Baglantilar.Count > 0) Ekle(Komutlar.Baglantilar);
        if (yazi.Sesler.Count > 0) Ekle(Komutlar.Oynat);
        if (yazi.Baglantilar.Any(b => b.Tur == BaglantiTuru.Ses)) Ekle(Komutlar.SesIndir);
        Ekle(Komutlar.Tarayici, "Tarayıcıda a_ç");
    }

    private void SeciliMi(object s, CanExecuteRoutedEventArgs e) => e.CanExecute = _yazi is not null && YaziMetni.SelectionLength > 0;

    private void SeciliAra(object s, RoutedEventArgs e)
    {
        var secili = Ayristirici.Temizle(YaziMetni.SelectedText);
        if (secili.Length == 0) return;
        IcindeAra.IsChecked = false;
        AramaKutusu.Text = secili.Length > 100 ? secili[..100] : secili;
        Ara();
    }

    private void ParagrafKopyala(object s, RoutedEventArgs e)
    {
        var m = YaziMetni.Text;
        int yer = YaziMetni.SelectionStart;
        int bas = yer == 0 ? 0 : m.LastIndexOf('\n', yer - 1) + 1, son = m.IndexOf('\n', yer);
        var paragraf = m[bas..(son < 0 ? m.Length : son)].Trim();
        if (paragraf.Length == 0) { Bildir("Burada kopyalanacak metin yok."); return; }
        Panoya(() => Clipboard.SetText(paragraf), "Paragraf kopyalandı.");
    }

    private void AdresKopyala(object s, RoutedEventArgs e) => Panoya(() => Clipboard.SetText(YaziAdresi), "Yazının adresi kopyalandı.");

    /// <summary>Seçili bölümün resmi. Seçim yoksa ya da tek resme sığmıyorsa nedenini söyler ve boş döner.</summary>
    private System.Windows.Media.Imaging.BitmapSource? Resim()
    {
        if (YaziMetni.SelectedText.Trim().Length == 0) { Bildir("Önce resim yapılacak bölümü seçin. Seçmek için Shift ile ok tuşlarını kullanın."); return null; }
        var r = YaziResmi.Yap(_yazi!.Baslik, YaziMetni.SelectedText, "Kaynak: " + YaziAdresi.Replace("https://", ""));
        if (r is null) Bildir("Seçili bölüm tek resme sığmıyor. Daha kısa bir bölüm seçin.");
        return r;
    }

    private void ResimKopyala(object s, RoutedEventArgs e)
    {
        if (Resim() is { } r) Panoya(() => Clipboard.SetImage(r), "Seçili bölüm resim olarak kopyalandı.");
    }

    private string DosyaAdi()
    {
        var ad = string.Concat(_yazi!.Baslik.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c));
        return Ayristirici.Temizle(ad.Length > 80 ? ad[..80] : ad).TrimEnd('.');
    }

    private void ResimKaydet(object s, RoutedEventArgs e)
    {
        if (Resim() is not { } r) return;
        var d = new Microsoft.Win32.SaveFileDialog { Filter = "PNG resmi (*.png)|*.png", FileName = DosyaAdi() + ".png" };
        if (d.ShowDialog(this) == true) Diske(() => YaziResmi.Kaydet(r, d.FileName), "Resim kaydedildi.");
    }

    private void MetinKaydet(object s, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = "Metin dosyası (*.txt)|*.txt", FileName = DosyaAdi() + ".txt" };
        if (d.ShowDialog(this) == true) Diske(() => File.WriteAllText(d.FileName, KaynakliMetin(), System.Text.Encoding.UTF8), "Metin dosyası kaydedildi.");
    }

    private void Diske(Action yaz, string sonuc)
    {
        try { yaz(); Bildir(sonuc); }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { Bildir("Kaydedilemedi. Başka bir klasör deneyin."); }
    }

    private void Buyut(object s, RoutedEventArgs e) => Boyut(2);
    private void Kucult(object s, RoutedEventArgs e) => Boyut(-2);

    private void Boyut(int fark)
    {
        YaziMetni.FontSize = Math.Clamp(YaziMetni.FontSize + fark, 12, 60);
        Bildir($"Yazı boyutu {YaziMetni.FontSize}");
    }

    // ---- Dizin yenileme ----

    private void YenilenirMi(object s, CanExecuteRoutedEventArgs e) => e.CanExecute = !_yenileniyor;

    private async void DiziniYenile(object s, RoutedEventArgs e)
    {
        _yenileniyor = true;
        Bildir("Konu listesi yenileniyor. Birkaç dakika sürebilir, bu sırada okumaya devam edebilirsiniz.");
        try
        {
            var ilerleme = new Progress<int>(n => { if (_yenileniyor) Durum.Text = $"Konu listesi yenileniyor: {n} konu tamam."; });
            var yeni = await DizinServisi.SitedenOlustur(_site.SayfaAl, ilerleme, iptal: _kapanis.Token);
            int fark = _yeniler.Ekle(YeniYazilar.Fark(_dizin, yeni), DateTime.UtcNow);
            _dizinServisi.Kaydet(yeni);
            bool agacta = Agac.IsKeyboardFocusWithin, listede = Liste.IsKeyboardFocusWithin;
            DiziniGoster(yeni);
            if (agacta || listede) AgacaOdaklan();
            Bildir($"Konu listesi yenilendi: {yeni.YaziSayisi} yazı." + (fark > 0 ? $" {fark} yeni yazı var.{Ipucu("Görmek", Komutlar.YeniYazilar)}" : ""));
        }
        catch (Exception h)
        {
            if (!_kapanis.IsCancellationRequested) Bildir("Konu listesi yenilenemedi, eskisi kullanılıyor. " + HataMetni(h));
        }
        finally { _yenileniyor = false; CommandManager.InvalidateRequerySuggested(); }
    }

    // ---- Yardım ----

    private void KisayollariGoster(object s, RoutedEventArgs e) =>
        new MetinPenceresi("Klavye kısayolları", Kilavuz.KisayolMetni()) { Owner = this }.ShowDialog();

    /// <summary>Kılavuz tarayıcıda açılır; ekran okuyucuyla başlıklar arasında gezilebilir. Açılamazsa düz metin gösterilir.</summary>
    private void KilavuzuAc(object s, RoutedEventArgs e)
    {
        var dosya = Path.Combine(_klasor, "kilavuz.html");
        try
        {
            Directory.CreateDirectory(_klasor);
            File.WriteAllText(dosya, Kilavuz.Html(Surum));
            Process.Start(new ProcessStartInfo(dosya) { UseShellExecute = true });
            Bildir("Kılavuz tarayıcıda açılıyor.");
        }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            new MetinPenceresi("Kullanım kılavuzu", string.Join("\n\n", Kilavuz.Bolumler().Select(b => $"{b.Baslik}\n{b.Metin.Trim()}"))) { Owner = this }.ShowDialog();
        }
    }

    // ---- Ayarlar ----

    private void AyarlariAc(object s, RoutedEventArgs e)
    {
        KonumuSakla(); // Pencere güncel yazı boyutunu ve ses düzeyini göstersin.
        int alan = OdakAlani();
        bool kaydedildi = new AyarlarPenceresi(_kullanici, this) { Owner = this }.ShowDialog() == true;
        AlanaGit(alan); // Tema değişimi ve iç içe pencereler odağı düşürebiliyor.
        if (!kaydedildi) return;
        AyarlariUygula();
        Bildir(_kullanici.Kaydet(_kullaniciDosyasi) ? "Ayarlar kaydedildi." : "Ayarlar diske kaydedilemedi; uygulama kapanana kadar geçerli.");
    }

    private void AyarlariUygula()
    {
        var tema = _kullanici.Tema switch { Tema.Acik => ThemeMode.Light, Tema.Koyu => ThemeMode.Dark, _ => ThemeMode.System };
        if (Application.Current.ThemeMode != tema) Application.Current.ThemeMode = tema;
        YaziMetni.FontSize = _kullanici.YaziBoyutu;
        _ses.DuzeyKoy(_kullanici.SesDuzeyi);
        (_ses.AtlamaSuresi, _ses.SonrakineGec) = (_kullanici.AtlamaSuresi, _kullanici.SonrakineGec);
        Komutlar.Uygula(_kullanici.Kisayollar);
        // Menü, kısayol yazısını kendiliğinden yenilemez.
        foreach (var m in MenuCubugu.Items.OfType<MenuItem>().SelectMany(u => u.Items.OfType<MenuItem>()))
            m.CoerceValue(MenuItem.InputGestureTextProperty);
    }

    /// <summary>"Oynatmak için F8." gibi bir ipucu; komutun kısayolu yoksa boş metin.</summary>
    private static string Ipucu(string neIcin, RoutedUICommand k) => Komutlar.Tusu(k) is { Length: > 0 } t ? $" {neIcin} için {t}." : "";

    string IVeriIslemleri.KayitBilgisi()
    {
        var l = _yazilar.Kayitlilar().ToList();
        double mb = l.Sum(k => new FileInfo(k.Dosya).Length) / 1048576.0;
        return $"Bu bilgisayarda {l.Count} yazı kayıtlı, {mb:F1} MB.";
    }

    string IVeriIslemleri.KayitlilariSil() => _indirme is not null
        ? "Yazılar indirilirken silinemez. Önce Dosya menüsünden indirmeyi durdurun." : $"{_yazilar.KayitlilariSil()} kayıtlı yazı silindi.";

    string IVeriIslemleri.SesBilgisi() => _sesler.Bilgi() is var (adet, boyut) ? $"Bu bilgisayarda {adet} ses kayıtlı, {boyut / 1048576.0:F1} MB." : "";

    string IVeriIslemleri.SesleriSil()
    {
        if (_sesIndirme is not null) return "Ses indirilirken silinemez. Önce indirmenin bitmesini bekleyin ya da durdurun.";
        var (silinen, kalan) = _sesler.Sil();
        if (_listeTuru == ListeTuru.Indirilen && Agac.SelectedItem is KonuDugumu d) KonuyuListele(d);
        return $"{silinen} ses silindi." + (kalan > 0 ? $" {kalan} ses çalındığı için silinemedi." : "");
    }

    string IVeriIslemleri.GecmisiTemizle()
    {
        _kullanici.Gecmis.Clear();
        _kullanici.SesYerleri.Clear();
        _gecmis.Clear();
        if (_listeTuru == ListeTuru.Gecmis && Agac.SelectedItem is KonuDugumu d) KonuyuListele(d);
        return _kullanici.Kaydet(_kullaniciDosyasi) ? "Okuma geçmişi temizlendi." : "Okuma geçmişi diskten silinemedi.";
    }

    string IVeriIslemleri.Yedekle(string dosya) => _kullanici.Kaydet(dosya) ? "Yedek kaydedildi." : "Yedek kaydedilemedi. Başka bir klasör deneyin.";

    (bool Oldu, string Sonuc) IVeriIslemleri.GeriYukle(string dosya)
    {
        Kullanici yeni;
        try { yeni = Kullanici.YedektenOku(dosya); }
        catch (System.Text.Json.JsonException) { return (false, "Bu dosya Dinimiz İslam yedeği değil. Hiçbir şey değiştirilmedi."); }
        catch (Exception h) when (h is IOException or UnauthorizedAccessException) { return (false, "Dosya okunamadı. Hiçbir şey değiştirilmedi."); }
        _kullanici.Kaydet(_kullaniciDosyasi + ".onceki"); // Yanlış yedek seçilirse eldekiler kaybolmasın.
        _kullanici = yeni;
        AyarlariUygula();
        if (_listeTuru is ListeTuru.Sik or ListeTuru.Gecmis or ListeTuru.YerImi or ListeTuru.Listeler or ListeTuru.Kendi && Agac.SelectedItem is KonuDugumu d) KonuyuListele(d);
        var sonuc = _kullanici.Kaydet(_kullaniciDosyasi) ? "Yedek geri yüklendi." : "Yedek yüklendi ama diske kaydedilemedi.";
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Bildir(sonuc));
        return (true, sonuc);
    }

    private void HakkindaGoster(object s, RoutedEventArgs e) => new MetinPenceresi("Hakkında", $"""
        Dinimiz İslam
        Sürüm {Surum}
        Geliştiren: Selçuk Uçar

        Dinimiz İslam, dinimizislam.com sitesindeki yazıları, sesleri ve videoları Windows'ta klavyeyle ve ekran okuyucuyla rahatça kullanmak için hazırlanmış bir masaüstü uygulamasıdır.

        Kaynak
        Yazılar dinimizislam.com sitesinden alınır ve değiştirilmeden gösterilir. Sohbet programlarının bölümleri TGRT FM'in yayın arşivinden açılır.
        Bu, resmî bir uygulama değildir. dinimizislam.com ya da TGRT FM tarafından hazırlanmamış ve onaylanmamıştır.

        Gizlilik
        Okuma geçmişiniz, listeleriniz, yer imleriniz ve notlarınız yalnızca bu bilgisayarda durur.

        Proje sayfası: {Guncelleme.Proje.Replace("https://", "")}
        © 2026 Selçuk Uçar. Yazıların, seslerin ve videoların hakları kendi sahiplerine aittir.
        """) { Owner = this }.ShowDialog();

    private void Cikis(object s, RoutedEventArgs e) => Close();

    /// <summary>Durum çubuğuna yazar ve odağı değiştirmeden ekran okuyucuya söyletir.</summary>
    private void Bildir(string metin)
    {
        Durum.Text = metin;
        Haber.Soyle(Durum, metin);
    }
}
