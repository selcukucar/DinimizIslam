using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Kullanıcının kendi listeleri ve seslerin art arda çalınması.</summary>
public partial class AnaPencere
{
    private const string YeniListe = "Yeni liste oluştur…";
    private KendiListe? _acikListe;

    private void ListelerimGoster(object s, RoutedEventArgs e) => ListeleriGoster(null);

    private void ListeleriGoster(KendiListe? secili)
    {
        ListeleriDoldur(secili);
        ListeyeOdaklan();
    }

    private void ListeleriDoldur(KendiListe? secili)
    {
        ListeyiDoldur(_kullanici.Listeler.Select(l => new Satir(new Oge(OgeTuru.Yazi, 0, l.Ad), $"{l.Yazilar.Count} yazı", Liste: l))
            .Append(new Satir(new Oge(OgeTuru.Yazi, 0, YeniListe))), "Listelerim", ListeTuru.Listeler);
        ListeBasligi.Text = $"Listelerim ({_kullanici.Listeler.Count})";
        if (secili is not null) Liste.SelectedIndex = Math.Max(0, _kullanici.Listeler.IndexOf(secili));
    }

    private void ListeyiAc(KendiListe l)
    {
        if (l.Yazilar.Count == 0) { Bildir($"{l.Ad} listesi boş.{Ipucu("Açık ya da seçili yazıyı eklemek", Komutlar.ListeyeEkle)}"); return; }
        _acikListe = l;
        ListeyiDoldur(l.Yazilar.Select(o => new Satir(o, _arama.KonuAdi(o.Id))), l.Ad, ListeTuru.Kendi);
        ListeyeOdaklan();
    }

    private KendiListe? ListeAdiSor(KendiListe? eski)
    {
        var p = new MetinSorPenceresi(eski is null ? "Yeni liste" : "Listeyi yeniden adlandır", "Listenin _adı:", eski?.Ad ?? "", "_Kaydet",
            ad => _kullanici.ListeAdiSorunu(ad, eski)) { Owner = this };
        if (p.ShowDialog() != true) return null;
        if (eski is not null) { eski.Ad = p.Metin; return eski; }
        var yeni = new KendiListe { Ad = p.Metin };
        _kullanici.Listeler.Add(yeni);
        return yeni;
    }

    private void YeniListeOlustur()
    {
        if (ListeAdiSor(null) is { } l) { ListelerKaydet($"Liste oluşturuldu: {l.Ad}."); ListeleriDoldur(l); }
        ListeyeOdaklan();
    }

    private void ListeAdiDegistir(KendiListe l)
    {
        if (ListeAdiSor(l) is not null) { ListelerKaydet($"Listenin yeni adı: {l.Ad}."); ListeleriDoldur(l); }
        ListeyeOdaklan();
    }

    private void ListeSil(KendiListe l)
    {
        if (l.Yazilar.Count == 0 || Soru.Sor(this, $"“{l.Ad}” listesi silinsin mi? İçindeki {l.Yazilar.Count} yazı yalnızca bu listeden çıkar."))
        {
            int sira = _kullanici.Listeler.IndexOf(l);
            _kullanici.Listeler.Remove(l);
            ListelerKaydet($"Liste silindi: {l.Ad}.");
            ListeleriDoldur(null);
            Liste.SelectedIndex = Math.Min(sira, Liste.Items.Count - 1);
        }
        ListeyeOdaklan();
    }

    private void ListelerKaydet(string sonuc) => Bildir(_kullanici.Kaydet(_kullaniciDosyasi) ? sonuc : "Listeler diske kaydedilemedi.");

    private Satir? ListedekiYazi => Liste.IsKeyboardFocusWithin && _listeTuru is not (ListeTuru.Listeler or ListeTuru.Imsakiye)
        && Liste.SelectedItem is Satir { Oge.Tur: OgeTuru.Yazi } r ? r : null;

    private void ListeyeEklenirMi(object s, CanExecuteRoutedEventArgs e) => e.CanExecute = _yazi is not null || ListedekiYazi is not null;

    private void ListeyeEkle(object s, RoutedEventArgs e)
    {
        if (ListedekiYazi is { } r) ListeyeEkle(r);
        else if (_yazi is not null) { ListeyeEkle(_yazi.Id, _yazi.Baslik); YaziMetni.Focus(); }
    }

    private void ListeyeEkle(Satir r)
    {
        // Yer imi satırında başlık yerine not yazar; yazının kendi adı saklanmalı.
        ListeyeEkle(r.Oge.Id, r.Imi?.Baslik ?? r.Baslik);
        if (Liste.Items.Count > 0) ListeyeOdaklan(); else AgacaOdaklan();
    }

    /// <summary>Yazıyı seçilen listeye ekler; zaten oradaysa çıkarır.</summary>
    private void ListeyeEkle(int id, string baslik)
    {
        KendiListe? l;
        if (_kullanici.Listeler.Count == 0) l = ListeAdiSor(null);
        else
        {
            var p = new SecimPenceresi("Listeye ekle veya çıkar", [.. _kullanici.Listeler.Select(x =>
                $"{x.Ad}, {x.Yazilar.Count} yazı{(x.Var(id) ? ", bu yazı ekli" : "")}"), YeniListe], 0) { Owner = this };
            if (p.ShowDialog() != true || p.Secilen < 0) return;
            l = p.Secilen < _kullanici.Listeler.Count ? _kullanici.Listeler[p.Secilen] : ListeAdiSor(null);
        }
        if (l is null) return;
        bool eklendi = l.Degistir(id, baslik);
        if (_listeTuru == ListeTuru.Listeler) ListeleriDoldur(l);
        else if (_listeTuru == ListeTuru.Kendi && _acikListe == l)
        {
            int sira = Liste.SelectedIndex;
            ListeyiDoldur(l.Yazilar.Select(o => new Satir(o, _arama.KonuAdi(o.Id))), l.Ad, ListeTuru.Kendi);
            Liste.SelectedIndex = Math.Min(sira, Liste.Items.Count - 1);
        }
        ListelerKaydet(eklendi ? $"{l.Ad} listesine eklendi." : $"{l.Ad} listesinden çıkarıldı.");
    }

    // ---- Sesleri art arda çalma ----

    private SesSirasi? _sira;
    private CancellationTokenSource? _siraArama;

    private static bool Sesli(Oge o) => o.Tur == OgeTuru.Yazi || o.Video || o.Ses || o.SiteIci;

    /// <summary>Ağaçta seçili konuyu, başka yerde listeyi seçili satırdan başlayarak çalar.</summary>
    private void ArtArda(object s, RoutedEventArgs e)
    {
        if (Agac.IsKeyboardFocusWithin && Agac.SelectedItem is KonuDugumu d) KonuyuCal(d.Konu.Id);
        else ListeyiCal();
    }

    private void KonuyuCal(int konu)
    {
        var k = _dizin.Konular[konu];
        if (k.Ogeler.Count > 0 && k.Ogeler.All(o => o.Ses))
        {
            // Bütünüyle sesten oluşan kitapta aranacak bir şey yoktur; kaldığı bölümden sürer.
            KonununSesiniCal(k, k.Ogeler[Math.Max(0, _kullanici.KalinanSatir(k.Ogeler))].Adres!);
            _ses.Surekli = true;
        }
        else SirayiBaslat(k.Baslik, _dizin.AltOgeler(konu).Where(Sesli).ToList());
    }

    private void ListeyiCal()
    {
        if (Liste.SelectedItem is not Satir r || _listeTuru == ListeTuru.Imsakiye) { Bildir("Önce bir konu ya da yazı seçin."); return; }
        if (_listeTuru == ListeTuru.Listeler) SirayiBaslat(r.Baslik, r.Liste?.Yazilar.ToList() ?? []);
        else if (r.Oge.Tur == OgeTuru.Konu) KonuyuCal(r.Oge.Id);
        else if (r.Oge.Ses && _listeTuru == ListeTuru.Konu) { SesSatiriniCal(r.Oge); _ses.Surekli = true; }
        else SirayiBaslat(System.Windows.Automation.AutomationProperties.GetName(Liste),
            Liste.Items.Cast<Satir>().Skip(Liste.SelectedIndex).Select(x => x.Imi is { } i ? x.Oge with { Baslik = i.Baslik } : x.Oge).Where(Sesli).ToList());
    }

    private void SirayiBaslat(string ad, List<Oge> ogeler)
    {
        SirayiBitir();
        if (ogeler.Count == 0) { Bildir("Burada çalınacak yazı yok."); return; }
        _sira = new SesSirasi(ogeler, SesleriAl);
        if (_karisik) _sira.Karistir(true);
        KipleriIsle();
        Bildir($"{ad}: sesli yazı aranıyor…");
        _ = SiradakiniCal(1);
    }

    /// <summary>Sırayı unutur; o anda çalan ses sürer.</summary>
    private void SirayiBitir()
    {
        _siraArama?.Cancel();
        (_sira, _siraArama, _ses.Surekli) = (null, null, false);
        KipleriIsle();
    }

    private bool _karisik, _tekrarla;
    private int _siraYonu = 1;

    /// <summary>Art arda çalarken karıştırma ve tekrarlama sıranın işidir; yazının kendi bölümleri sırayla çalar.</summary>
    private void KipleriIsle() => (_ses.Karisik, _ses.Tekrarla) = (_karisik && _sira is null, _tekrarla && _sira is null);

    private void KarisikDegistir(object s, RoutedEventArgs e)
    {
        KarisikMenu.IsChecked = _karisik = !_karisik;
        KipleriIsle();
        if (_sira is not null)
        {
            bool araniyor = _siraArama is not null;
            _siraArama?.Cancel();
            _sira.Karistir(_karisik);
            if (araniyor) _ = SiradakiniCal(_siraYonu);
        }
        Bildir(_karisik ? "Karışık çalma açık." : "Karışık çalma kapalı.");
    }

    private void TekrarlaDegistir(object s, RoutedEventArgs e)
    {
        TekrarlaMenu.IsChecked = _tekrarla = !_tekrarla;
        KipleriIsle();
        Bildir(!_tekrarla ? "Tekrarlama kapalı."
            : _sira is null && _ses.Yuklu && (_ses.Adet == 1 || !_ses.SonrakineGec && !_ses.Surekli) ? "Tekrarlama açık. Bu ses bitince yeniden çalar."
            : "Tekrarlama açık. Liste bitince baştan başlar.");
    }

    private void SiraninUcuna(bool son)
    {
        _siraArama?.Cancel();
        _sira!.Uca(son);
        _ = SiradakiniCal(son ? -1 : 1);
    }

    /// <summary>Oynatıcı bir yazının bölümlerinin dışına çıkınca çağırır.</summary>
    private bool SiraDisi(int yon)
    {
        if (_sira is null) return false;
        _ = SiradakiniCal(yon);
        return true;
    }

    private async Task SiradakiniCal(int yon)
    {
        _siraArama?.Cancel();
        _siraYonu = yon;
        var (sira, iptal) = (_sira!, _siraArama = CancellationTokenSource.CreateLinkedTokenSource(_kapanis.Token));
        CommandManager.InvalidateRequerySuggested();
        try
        {
            void Bakilan(int n)
            {
                // Uzun süren sessiz aramada uygulama takılmış sanılmasın.
                if (n % 25 == 0) Bildir($"{n} yazıda ses yok, aranıyor…{Ipucu("Durdurmak", Komutlar.SesDurdur)}", _kullanici.IlerlemeHaberi);
            }
            var bulunan = await sira.Gec(yon, Bakilan, iptal.Token);
            if (bulunan is null && yon > 0 && _tekrarla && _ses.Ilerledi && !iptal.IsCancellationRequested)
            {
                _ses.Ilerledi = false; // Hiçbiri çalınamıyorsa dönüp durmasın.
                sira.Uca(false);
                bulunan = await sira.Gec(1, Bakilan, iptal.Token);
            }
            if (iptal.IsCancellationRequested) return;
            if (bulunan is var (oge, id, sesler))
            {
                (_listeVideosu, _ses.Surekli, _calanOge) = (true, true, oge);
                _ses.Cal(id, sesler, yon < 0 ? sesler.Count - 1 : 0, oge.Baslik);
            }
            else if (sira.Basladi && _ses.Yuklu) Bildir(yon > 0 ? "Sırada başka ses yok." : "Öncesinde ses yok.");
            else { SirayiBitir(); Bildir(sira.Basladi ? "Sıradaki seslerin hepsi bitti." : "Burada sesli yazı bulunamadı.", _kullanici.SesBittiHaberi || !sira.Basladi); }
        }
        catch (Exception h)
        {
            if (iptal.IsCancellationRequested) return;
            SirayiBitir();
            Bildir("Art arda çalma durdu. " + HataMetni(h));
        }
        finally
        {
            if (_siraArama == iptal) _siraArama = null;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private async Task<SatirSesi> SesleriAl(Oge o, CancellationToken iptal)
    {
        if (o.Tur == OgeTuru.Yazi) return await YaziSesleri(o.Id, iptal);
        if (o.Ses) return new(SesKonusu(o)?.Id ?? 0, [SesBaglantisi(o)]);
        if (VideoArsivi.ArsivMi(o.Adres!))
            return new(0, VideoArsivi.Video(await _site.SayfaAl(o.Adres!, TimeSpan.FromSeconds(8), iptal), o.Adres!) is { } v ? [v] : []);
        await Task.Delay(250, iptal);
        var hedef = await _site.HedefBul(o.Adres!, iptal);
        if (Ayristirici.Video(hedef) is not null) return new(0, [new(BaglantiTuru.Video, o.Baslik, hedef.AbsoluteUri)]);
        var yerel = Ayristirici.YerelSayfa(hedef);
        var sesli = SesArsivi.KonuNo(hedef) is { } n && _dizin.Konular.ContainsKey(n) ? n : (int?)null;
        if (sesli is null && yerel is { Tur: OgeTuru.Yazi } y) return await YaziSesleri(y.Id, iptal);
        int? konu = sesli ?? yerel?.Id ?? VideoArsivi.KonuNo(hedef);
        return new(0, [], konu is { } k && _dizin.Konular.ContainsKey(k) ? _dizin.AltOgeler(k).Where(Sesli).ToList() : null);
    }

    private async Task<SatirSesi> YaziSesleri(int id, CancellationToken iptal)
    {
        // Kayıtlı yazı doğrudan okunur; YaziAl eskileri tazelerken bir konu dolusu isteği birden gönderirdi.
        if (await Task.Run(() => _yazilar.Kayitli(id), iptal) is { } kayitli) return new(id, kayitli.Sesler);
        await Task.Delay(250, iptal);
        return new(id, (await _yazilar.YaziAl(id, iptal)).Sesler);
    }

    private void SesDurdurulurMu(object s, CanExecuteRoutedEventArgs e) => e.CanExecute = _ses?.Yuklu == true || _siraArama is not null;

    private void SesDurdur(object s, RoutedEventArgs e)
    {
        SirayiBitir();
        if (_ses.Yuklu) _ses.Durdur(); else Bildir("Arama durduruldu.");
    }
}
