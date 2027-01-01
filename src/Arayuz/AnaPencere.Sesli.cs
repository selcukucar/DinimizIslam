using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Sesli kitaplar ve seriler, çalan sesi yöneten ok tuşları, imsakiye.</summary>
public partial class AnaPencere
{
    // ---- Ses satırları ----

    private static Baglanti SesBaglantisi(Oge o) => new(BaglantiTuru.Ses, o.Baslik, o.Adres!);

    private static List<Baglanti> Sesleri(Konu k) => k.Ogeler.Where(o => o.Ses).Select(SesBaglantisi).ToList();

    /// <summary>Ses satırının içinde bulunduğu kitap ya da seri.</summary>
    private Konu? SesKonusu(Oge o) =>
        _listeTuru == ListeTuru.Konu && Agac.SelectedItem is KonuDugumu d && d.Konu.Ogeler.Contains(o) ? d.Konu
            : _dizin.Konular.Values.FirstOrDefault(k => k.Ogeler.Contains(o));

    private void SesSatiriniCal(Oge o)
    {
        if (SesKonusu(o) is { } k) KonununSesiniCal(k, o.Adres!);
    }

    /// <summary>Kitabı verilen bölümden çalar; sonraki ve önceki bölüm komutları kitabın içinde gezer.</summary>
    private void KonununSesiniCal(Konu k, string adres)
    {
        SirayiBitir();
        (_listeVideosu, _calanOge) = (true, null);
        var l = Sesleri(k);
        _ses.Cal(k.Id, l, l.FindIndex(b => b.Adres == adres), k.Baslik);
        CommandManager.InvalidateRequerySuggested();
    }

    private void SesliYayinlaraGit(object s, RoutedEventArgs e) => KonuyaGit(SesArsivi.Kok);

    // ---- Ses indirme ----

    private void SesleriIndir(object s, RoutedEventArgs e)
    {
        if (_sesIndirme is not null) { _sesIndirme.Cancel(); return; }
        if (Liste.IsKeyboardFocusWithin && Liste.SelectedItem is Satir { Oge: { Ses: true } o } && SesKonusu(o) is { } k)
            SesIndir(k.Id, $"{k.Baslik}, {o.Baslik}", [SesBaglantisi(o)]);
        else if (Agac.IsKeyboardFocusWithin && Agac.SelectedItem is KonuDugumu d && d.Konu.Ogeler.Any(x => x.Ses)) KonununSesleriniIndir(d.Konu);
        else if (_yazi is not { } yazi) Bildir("Önce sesini indirmek istediğiniz yazıyı ya da kitabı seçin.");
        else if (yazi.Baglantilar.Where(b => b.Tur == BaglantiTuru.Ses).ToList() is { Count: > 0 } sesler) SesIndir(yazi.Id, yazi.Baslik, sesler);
        else Bildir(yazi.Sesler.Count > 0 ? "Bu yazıdaki videolar indirilemez, yalnızca internetle izlenir." : "Bu yazıda ses yok.");
    }

    private void KonununSesleriniIndir(Konu k)
    {
        var sesler = Sesleri(k);
        int eksik = sesler.Count(b => _sesler.Yerel(k.Id, b) is null);
        if (_sesIndirme is null && eksik > 20 && !Soru.Sor(this, $"“{k.Baslik}” için {eksik} ses indirilecek. Uzun sürebilir ve diskte çok yer kaplayabilir. Başlansın mı?", varsayilanEvet: true)) return;
        SesIndir(k.Id, k.Baslik, sesler);
    }

    /// <summary>Yeri sorar, sonra indirir. Tek ses seçilen dosyaya, birden çok ses seçilen yerde açılan kendi klasörüne iner.</summary>
    private void SesIndir(int id, string ad, List<Baglanti> sesler)
    {
        if (_sesIndirme is not null) return;
        var ilk = Directory.Exists(_kullanici.IndirmeKlasoru) ? _kullanici.IndirmeKlasoru : Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        string hedef, secilen;
        if (sesler.Count == 1)
        {
            var d = new Microsoft.Win32.SaveFileDialog { Title = "Ses nereye indirilsin?", InitialDirectory = ilk, FileName = SesDeposu.DosyaAdi(ad) + ".mp3", Filter = "MP3 ses dosyası (*.mp3)|*.mp3", DefaultExt = ".mp3" };
            if (d.ShowDialog(this) != true) { Bildir("İndirmekten vazgeçildi."); return; }
            (hedef, secilen) = (d.FileName, Path.GetDirectoryName(d.FileName)!);
        }
        else
        {
            var klasorAdi = SesDeposu.DosyaAdi(ad);
            var d = new Microsoft.Win32.OpenFolderDialog { Title = $"Nereye indirilsin? Seçtiğiniz yerde “{klasorAdi}” klasörü açılır.", InitialDirectory = ilk };
            if (d.ShowDialog(this) != true) { Bildir("İndirmekten vazgeçildi."); return; }
            secilen = d.FolderName;
            // Yarım kalan kitap için doğrudan kendi klasörü seçildiyse içine bir klasör daha açılmaz.
            hedef = string.Equals(Path.GetFileName(secilen), klasorAdi, StringComparison.OrdinalIgnoreCase) ? secilen : Path.Combine(secilen, klasorAdi);
            if (hedef == secilen) secilen = Path.GetDirectoryName(secilen) ?? secilen;
        }
        _kullanici.IndirmeKlasoru = secilen;
        _kullanici.Kaydet(_kullaniciDosyasi);
        _sesIndirGorevi = SesIndir(id, ad, sesler, hedef);
    }

    private async Task SesIndir(int id, string ad, List<Baglanti> sesler, string hedef)
    {
        bool tek = sesler.Count == 1;
        int eksik = tek ? 1 : sesler.Count(b => !_sesler.Var(id, b, hedef));
        if (eksik == 0) { Bildir("Hepsi bu klasöre zaten indirilmiş."); return; }
        var iptal = _sesIndirme = new CancellationTokenSource();
        Bildir($"{eksik} ses indiriliyor.{Ipucu("Durdurmak", Komutlar.SesIndir)}");
        var son = Durum.Text;
        UyanikTut();
        try
        {
            var ilerleme = new Progress<(int Sira, int Yuzde)>(i =>
            {
                // Bu sırada başka bir bildirim yazıldıysa üstüne yazılmaz.
                if (_sesIndirme == iptal && i.Yuzde % 10 == 0 && Durum.Text == son) Durum.Text = son = $"Ses indiriliyor: {i.Sira} / {sesler.Count}, yüzde {i.Yuzde}";
            });
            int atlanan = 0;
            if (tek) await _sesler.Indir(id, sesler[0], hedef, ilerleme, iptal.Token);
            else atlanan = await _sesler.Indir(id, sesler, hedef, ilerleme, iptal.Token);
            _sesIndirme = null;
            Bildir(atlanan == eksik ? "Ses indirilemedi. Dosya sitede yok."
                : $"İndirildi: {ad}. Yeri: {(tek ? Path.GetDirectoryName(hedef) : hedef)}. Uygulamada internetsiz de çalar.{(atlanan > 0 ? $" {atlanan} ses sitede bulunamadı." : "")}", _kullanici.IndirmeHaberi || atlanan > 0);
        }
        catch (OperationCanceledException) when (iptal.IsCancellationRequested)
        {
            if (!_kapanis.IsCancellationRequested) Bildir("Ses indirme durduruldu. İnen bölümler duruyor.");
        }
        catch (SayfaYokException) { Bildir("Ses indirilemedi. Dosya sitede yok."); }
        catch (UnauthorizedAccessException) { Bildir("Bu klasöre yazma izni yok. Başka bir yer seçin."); }
        catch (IOException) { Bildir("Ses kaydedilemedi. Boş yer kalmamış, sürücü çıkarılmış ya da dosya başka bir programda açık olabilir."); }
        catch (Exception h) { Bildir((tek ? "Ses indirilemedi. " : "İndirme yarıda kaldı. Aynı yeri seçerseniz kaldığı yerden sürer. ") + HataMetni(h)); }
        finally { _sesIndirme = null; UyanikTut(); }
    }

    /// <summary>Dosya Gezgini'ni ses dosyası seçili olarak açar.</summary>
    private void KlasoruAc(string dosya) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{dosya}\""))?.Dispose();

    private void IndirilenleriGoster(object s, RoutedEventArgs e)
    {
        var l = _sesler.Yazilar();
        if (l.Count == 0) { Bildir("İndirilmiş ses yok." + Ipucu("Açık yazının ya da seçili kitabın seslerini indirmek", Komutlar.SesIndir)); return; }
        ListeyiDoldur(l.Select(id => id < 0
            ? new Satir(new Oge(OgeTuru.Konu, id, _dizin.Konular.GetValueOrDefault(id)?.Baslik ?? "Listeden kalkmış sesler"))
            : new Satir(new Oge(OgeTuru.Yazi, id, _yazilar.Kayitli(id)?.Baslik ?? $"{id} numaralı yazı"), _arama.KonuAdi(id))), "İndirilen sesler", ListeTuru.Indirilen);
        ListeyeOdaklan();
    }

    // ---- Ok tuşları ----

    private bool _okIpucuVerildi;

    /// <summary>
    /// Ses çalarken yukarı ve aşağı ok sesi açıp kısar, sağ ve sol ok ileri geri sarar. Bu yalnız çalan sesin
    /// listesinde ve çalan yazının metnindedir: konular ağacına ya da başka bir listeye geçen kişi gezinmek istiyordur.
    /// Ses duraklatılınca ya da ayar kapatılınca oklar orada da gezinir.
    /// </summary>
    private void OkTusu(KeyEventArgs e)
    {
        if (e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right) || Keyboard.Modifiers != ModifierKeys.None) return;
        if (!_kullanici.OkTuslariSes || !_ses.Caliyor) return;
        if (!CalaninYerinde()) return;
        e.Handled = true;
        // Gezinmek isterken şaşırılmasın diye her açılışta bir kez açıklanır.
        var ek = _okIpucuVerildi || !_kullanici.IpucuHaberi ? "" : $". Ses çalarken oklar sesi yönetir. Gezinmek için boşlukla duraklatın.{Ipucu("Okları hep gezinmeye ayırmak", Komutlar.OkTuslari)}";
        _okIpucuVerildi = true;
        if (e.Key is Key.Up or Key.Down) _ses.SesAyarla(e.Key == Key.Up ? 0.1 : -0.1, ek);
        else _ses.Atla(e.Key == Key.Right ? 1 : -1, ek);
    }

    /// <summary>Listeden ya da sırayla çalınan, kendi yazı numarası olmayan videonun satırı.</summary>
    private Oge? _calanOge;

    private bool CalaninYerinde() =>
        Keyboard.FocusedElement == YaziMetni ? _yazi is { } y && y.Id == _ses.YaziId
            : Liste.IsKeyboardFocusWithin && Liste.Items.Cast<Satir>().Any(r => r.Oge == _calanOge || _ses.Icinde(r.Oge.Adres)
                || r.Oge.Tur == OgeTuru.Yazi && r.Oge.Id != 0 && r.Oge.Id == _ses.YaziId);

    /// <summary>
    /// Tek harfli ses kısayolları. Ses açıkken yazı metninde ve çalan sesin listesinde çalışır; duraklatılmış olsa da geçerlidir.
    /// Konular ağacında ve başka listelerde harfler adıyla bulmaya, arama kutusunda yazmaya yarar.
    /// </summary>
    private void SesTusu(KeyEventArgs e)
    {
        if (e.Handled || Komutlar.Dinlenen(e.Key, Keyboard.Modifiers) is not var (komut, tekHarf)) return;
        if (tekHarf ? !_ses.Yuklu || Keyboard.FocusedElement != YaziMetni && !CalaninYerinde() : Keyboard.FocusedElement is TextBox { IsReadOnly: false }) return;
        e.Handled = true;
        if (e.IsRepeat) return;
        if (komut.CanExecute(null, this)) komut.Execute(null, this); else Bildir(NedenCalismaz(komut), _kullanici.KisayolHaberi);
    }

    /// <summary>Ayarlar gibi öteki pencereler açıkken de ses denetlenebilsin. Yeni pencere açan ya da metinle ilgili komutlar burada çalışmaz.</summary>
    private void OtekiPenceredeSes(object s, KeyEventArgs e)
    {
        if (e.Handled || s == this || s is KisayolPenceresi || !_ses.Yuklu) return;
        RoutedUICommand[] komutlar = [Komutlar.Oynat, Komutlar.SesDurdur, Komutlar.SesGeri, Komutlar.SesIleri, Komutlar.SesOnceki, Komutlar.SesSonraki, Komutlar.SesKis, Komutlar.SesAc, Komutlar.SesBilgi];
        if (komutlar.FirstOrDefault(k => k.InputGestures.OfType<KeyGesture>().Any(h => h.Matches(s, e))) is not { } komut) return;
        e.Handled = true;
        if (komut == Komutlar.Oynat) _ses.OynatDuraklat(); // Açık yazının sesine geçmesin; çalmakta olanı yönetir.
        else if (komut.CanExecute(null, this)) komut.Execute(null, this);
    }

    /// <summary>Çalışamayan kısayol sessiz kalmasın; nedeni söylenir.</summary>
    private void CalismayanKisayol(KeyEventArgs e)
    {
        if (e.Handled || e.IsRepeat) return;
        foreach (var k in Komutlar.Tumu)
            if (k.InputGestures.OfType<KeyGesture>().Any(h => h.Matches(this, e)) && !k.CanExecute(null, this))
            {
                e.Handled = true;
                Bildir(NedenCalismaz(k), _kullanici.KisayolHaberi);
                return;
            }
    }

    private string NedenCalismaz(RoutedUICommand k) =>
        Komutlar.SesMi(k) ? "Çalan ses yok."
        : k == Komutlar.Geri ? "Dönülecek önceki yazı yok."
        : k == Komutlar.Yenile ? "Konu listesi zaten yenileniyor."
        : _yazi is not null && (k == Komutlar.SeciliAra || k == Komutlar.ResimKopyala || k == Komutlar.ResimKaydet) ? "Önce metinden bir bölüm seçin. Seçmek için Shift ile ok tuşlarını kullanın."
        : "Önce bir yazı açın.";

    // ---- Listede çalanı izleme ----

    private Oge? _izlenen;

    private Satir? CalaninSatiri() => _ses.Yuklu
        ? Liste.Items.Cast<Satir>().FirstOrDefault(r => r.Oge.Ses && r.Oge.Adres == _ses.Adres || _calanOge is not null && r.Oge == _calanOge) : null;

    /// <summary>
    /// Yeni bölüm başlayınca liste seçimi onu izler; kullanıcı başka bir satıra geçmişse yerinden oynatılmaz.
    /// Odak da taşındıysa ekran okuyucu satırı zaten okur, bölümün adı ikinci kez söylenmez.
    /// </summary>
    private void BolumBasladi(string uzun, string kisa, string satirda)
    {
        var (onceki, yeni) = (_izlenen, CalaninSatiri());
        _izlenen = yeni?.Oge;
        bool tasindi = false;
        if (yeni is not null)
        {
            if (!Ustunde(yeni)) yeni.Not = "çalıyor";
            if (Liste.SelectedItem is Satir secili && secili != yeni && secili.Oge == onceki)
            {
                bool odakta = Liste.IsKeyboardFocusWithin;
                Liste.SelectedItem = yeni;
                Liste.ScrollIntoView(yeni);
                if (odakta)
                {
                    Liste.UpdateLayout();
                    tasindi = (Liste.ItemContainerGenerator.ContainerFromItem(yeni) as ListBoxItem)?.Focus() == true;
                }
            }
        }
        NotlariYenile(yeni);
        Durum.Text = uzun;
        // Haber kapalıyken de atlanan ölü bölüm söylenir; o bir sorundur.
        var soz = !_kullanici.BolumHaberi && uzun.StartsWith("Çalıyor") ? "" : tasindi ? satirda : kisa;
        if (soz.Length > 0) Haber.Soyle(Durum, soz, kisa != uzun);
    }

    /// <summary>Uygulama arkadayken bölüm değiştiyse Windows odağı eski satıra verir; seçili satıra alınır.</summary>
    private void OdakSecileneGelsin()
    {
        if (Keyboard.FocusedElement is ListBoxItem o && ItemsControl.ItemsControlFromItemContainer(o) == Liste && o.DataContext != Liste.SelectedItem) ListeyeOdaklan();
    }

    /// <summary>"çalıyor", "3 dakika 20 saniyede kaldınız" ya da yeni başlayıp bırakılmış bölüm için "son dinlediğiniz".</summary>
    private string Notu(Satir r, bool caliyor)
    {
        if (caliyor) return "çalıyor";
        if (_kullanici.SesYerleri.Find(y => y.Adres == r.Oge.Adres) is not { } yer) return "";
        return yer.Saniye > 0 ? $"{SesOynatici.Sure(TimeSpan.FromSeconds(yer.Saniye))}de kaldınız" : "son dinlediğiniz";
    }

    private static bool Ustunde(Satir r) => Keyboard.FocusedElement is ListBoxItem o && o.DataContext == r;

    /// <param name="baslayan">Motoru daha açılmadığı için çalıyor görünmeyen yeni bölüm.</param>
    private void NotlariYaz(List<Satir> satirlar, Satir? baslayan = null)
    {
        if (_listeTuru != ListeTuru.Konu) return;
        var sesler = satirlar.Where(r => r.Oge.Ses).ToList();
        if (sesler.Count == 0) return;
        var son = sesler.Count(r => _kullanici.SesinYeri(r.Oge.Adres!) == 0) > 0 ? _kullanici.KalinanSatir([.. sesler.Select(r => r.Oge)]) : -1;
        for (int i = 0; i < sesler.Count; i++)
        {
            var r = sesler[i];
            if (r == baslayan || Ustunde(r)) continue;
            var not = Notu(r, _ses.Caliyor && r.Oge.Adres == _ses.Adres);
            // Eskiden açılıp kapanmış bölümlerin hepsi değil, yalnız sonuncusu "son dinlediğiniz"dir.
            r.Not = not == "son dinlediğiniz" && i != son ? "" : not;
        }
    }

    /// <summary>Üzerinde durulan satırın adı değişirse ekran okuyucu onu yeniden okur; o satır ancak odak ayrılınca yenilenir.</summary>
    private void NotlariYenile(Satir? baslayan = null) => NotlariYaz([.. Liste.Items.Cast<Satir>()], baslayan);

    private void ListeOdagiCikti(object s, KeyboardFocusChangedEventArgs e) => NotlariYenile();

    private void OkTuslariDegistir(object s, RoutedEventArgs e)
    {
        _kullanici.OkTuslariSes = !_kullanici.OkTuslariSes;
        _okIpucuVerildi = true;
        _kullanici.Kaydet(_kullaniciDosyasi);
        Bildir(_kullanici.OkTuslariSes ? "Çalan sesin listesinde ve yazısında ok tuşları sesi yönetecek." : "Ok tuşları ses çalarken de her yerde gezinecek.");
    }

    // ---- Dini günler ----

    /// <summary>Bu yılın ve sitede yayımlandıysa gelecek yılın günleri; sıradaki gün seçili gelir.</summary>
    private async void DiniGunleriGoster(object s, RoutedEventArgs e)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Now);
        var takvimler = new[] { bugun.Year, bugun.Year + 1 }.Select(y => DiniGun.Takvim(_dizin, y)).OfType<int>().ToList();
        if (takvimler.Count == 0) { Bildir($"Bu yılın takvimi konu listesinde yok.{Ipucu("Listeyi siteden yenilemek", Komutlar.Yenile)}"); return; }
        _acilan?.Cancel();
        var iptal = _acilan = new CancellationTokenSource();
        Durum.Text = "Dini günler açılıyor…";
        var haber = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        haber.Tick += (_, _) => { haber.Stop(); Bildir("Dini günler açılıyor…", _kullanici.IlerlemeHaberi); };
        haber.Start();
        try
        {
            var gunler = new List<DiniGun>();
            Exception? hata = null;
            foreach (int no in takvimler)
                try { gunler.AddRange(DiniGun.Coz(await _yazilar.YaziAl(no, iptal.Token))); }
                catch (Exception h) when (!iptal.IsCancellationRequested) { hata = h; }
            if (iptal.IsCancellationRequested) return;
            if (gunler.Count == 0) { Bildir(HataMetni(hata!)); return; }
            gunler = [.. gunler.OrderBy(g => g.Tarih)];
            ListeyiDoldur(gunler.Select(g => new Satir(new Oge(OgeTuru.Yazi, g.Yazi, g.Ad), g.Aciklama(bugun))), "Dini günler", ListeTuru.DiniGun);
            int sira = gunler.FindIndex(g => g.Tarih >= bugun);
            Liste.SelectedIndex = sira >= 0 ? sira : gunler.Count - 1;
            Bildir((sira >= 0 ? "Sıradaki gün seçili. Enter o günün yazısını açar." : "Bu yılın günleri geride kaldı. Yeni takvim sitede yayımlanınca burada görünür.")
                + (hata is null ? "" : " Takvimlerden biri açılamadı, liste eksik olabilir."), _kullanici.TakvimHaberi || sira < 0 || hata is not null);
            ListeyeOdaklan();
        }
        catch (Exception h) { if (!iptal.IsCancellationRequested) Bildir(HataMetni(h)); }
        finally { haber.Stop(); }
    }

    // ---- İmsakiye ----

    private Imsakiye? _imsakiye;
    private Satir? _vakitSatiri;
    private int _vakit;

    /// <summary>Daha önce şehir seçildiyse doğrudan onun imsakiyesini, yoksa şehir listesini açar.</summary>
    private void ImsakiyeyeGit(object s, RoutedEventArgs e)
    {
        if (Imsakiye.Sehirler.Any(x => x.No == _kullanici.ImsakiyeSehri)) _ = ImsakiyeAc(_kullanici.ImsakiyeSehri);
        else SehirleriGoster();
    }

    private void SehirleriGoster()
    {
        if (Kokler.FirstOrDefault(k => k.Konu.Id == Imsakiye.Kok) is not { } d) return;
        if (d.Secili) KonuyuListele(d); else d.Secili = true;
        ListeyeOdaklan();
    }

    private async Task ImsakiyeAc(int il)
    {
        _acilan?.Cancel();
        var iptal = _acilan = new CancellationTokenSource();
        Durum.Text = "İmsakiye açılıyor…";
        var haber = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        haber.Tick += (_, _) => { haber.Stop(); Bildir("İmsakiye açılıyor…", _kullanici.IlerlemeHaberi); };
        haber.Start();
        try
        {
            var (i, kayitli) = await _imsakiyeler.Al(il, iptal.Token);
            if (iptal.IsCancellationRequested) return;
            _imsakiye = i;
            _kullanici.ImsakiyeSehri = il;
            _kullanici.Kaydet(_kullaniciDosyasi);
            var gun = DateOnly.FromDateTime(DateTime.Now);
            ListeyiDoldur(i.Gunler.Select(g => new Satir(new Oge(OgeTuru.Yazi, 0, g.Baslik), g.Saatler, Gun: g))
                .Concat(i.Notlar.Select(n => new Satir(new Oge(OgeTuru.Yazi, 0, n)))), i.Ad, ListeTuru.Imsakiye);
            ListeBasligi.Text = i.Ad;
            int bugun = i.GunSirasi(gun);
            if (bugun >= 0) Liste.SelectedIndex = bugun;
            Bildir($"{i.Ad}, {i.Gunler.Count} gün.{(bugun >= 0 ? " Bugün seçili." : i.Gecmis(gun) ? " Bu ramazan geride kaldı. Yeni imsakiye sitede yayımlanınca burada görünür." : "")}"
                + $"{(kayitli ? " Siteye ulaşılamadı, daha önce kaydedilen gösteriliyor." : "")} Vakitleri tek tek dinlemek için sağ ve sol ok.", _kullanici.TakvimHaberi || kayitli || bugun < 0 && i.Gecmis(gun));
            ListeyeOdaklan();
        }
        catch (Exception h) { if (!iptal.IsCancellationRequested) Bildir(h is SayfaYokException ? "İmsakiye sitede bulunamadı." : HataMetni(h)); }
        finally { haber.Stop(); }
    }

    /// <summary>Seçili günün vakitlerini tek tek söyler.</summary>
    private void VakitOku(int yon)
    {
        if (Liste.SelectedItem is not Satir { Gun: { } g } r) return;
        if (_vakitSatiri != r) (_vakitSatiri, _vakit) = (r, yon > 0 ? -1 : g.Vakitler.Count);
        _vakit = Math.Clamp(_vakit + yon, 0, g.Vakitler.Count - 1);
        Bildir($"{g.Vakitler[_vakit].Ad} {g.Vakitler[_vakit].Saat}");
    }

    private void ImsakiyeMenusu(ContextMenu m, Satir r)
    {
        var i = _imsakiye!;
        Ekle(m, r.Gun is null ? "_Satırı kopyala" : "Bu _günü kopyala", () => Panoya(() => Clipboard.SetText(r.Gun is null ? r.Baslik : $"{i.Sehir}, {r.Baslik}: {r.Ek}"), "Kopyalandı."));
        Ekle(m, "_Bütün imsakiyeyi kopyala", () => Panoya(() => Clipboard.SetText(i.Metin()), "İmsakiye kopyalandı."));
        Ekle(m, "_Metin dosyası olarak kaydet…", () =>
        {
            var d = new Microsoft.Win32.SaveFileDialog { Filter = "Metin dosyası (*.txt)|*.txt", FileName = i.Ad + ".txt" };
            if (d.ShowDialog(this) == true) Diske(() => File.WriteAllText(d.FileName, i.Metin(), System.Text.Encoding.UTF8), "İmsakiye kaydedildi.");
        });
        Ekle(m, "_Paylaş…", () => Paylas(i.Ad, i.Metin()));
        Ekle(m, "Başka _şehir seç", SehirleriGoster, "Escape");
        Ekle(m, "_Tarayıcıda aç", () => Tarayici(Imsakiye.Taban + i.Il));
    }
}
