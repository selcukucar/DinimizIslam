using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Konu ağacının ve yazı listesinin sağ tık menüleri. Bütün seçenekler seçili satır içindir.</summary>
public partial class AnaPencere
{
    private Paylasim? _paylasim;

    private static void Ekle(ContextMenu m, string ad, Action is_, string tus = "")
    {
        var o = new MenuItem { Header = ad, InputGestureText = tus };
        o.Click += (_, _) => is_();
        m.Items.Add(o);
    }

    private static string AdresiNe(Oge o) => o.Tur switch
    {
        OgeTuru.Yazi => EkBolum.Adres(o.Id),
        OgeTuru.Konu => $"{Ayristirici.Kok}detay.asp?id={o.Id}",
        _ => o.Adres!
    };

    // ---- Paylaşma ----

    private void Paylas(object s, RoutedEventArgs e)
    {
        if (_yazi is null) return;
        Paylas(_yazi.Baslik, YaziMetni.SelectionLength > 0
            ? $"{YaziMetni.SelectedText.Trim().ReplaceLineEndings()}\r\n\r\n{_yazi.Baslik}\r\nKaynak: {YaziAdresi}" : KaynakliMetin());
    }

    private void Paylas(string baslik, string metin)
    {
        try { (_paylasim ??= new Paylasim(this)).Ac(baslik, metin); }
        catch (Exception) { Bildir("Windows'un paylaşma penceresi açılamadı."); } // Windows'un bu parçası kapatılmış olabilir.
    }

    // ---- Yazı listesi ----

    private void ListeMenusu(object s, ContextMenuEventArgs e)
    {
        if (Liste.SelectedItem is not Satir r) { e.Handled = true; return; }
        var (m, o) = (Liste.ContextMenu!, r.Oge);
        AutomationProperties.SetName(m, "Satır seçenekleri");
        m.Items.Clear();
        if (_listeTuru == ListeTuru.Listeler)
        {
            Ekle(m, r.Liste is null ? "_Oluştur…" : "_Aç", SeciliyiAc, "Enter");
            if (r.Liste is not { } l) return;
            Ekle(m, "Seslerini ar_t arda çal", ListeyiCal, Komutlar.Tusu(Komutlar.ArtArda));
            Ekle(m, "_Yeniden adlandır…", () => ListeAdiDegistir(l));
            Ekle(m, "Listeyi si_l…", SeciliyiCikar, "Delete");
            return;
        }
        if (_listeTuru == ListeTuru.Imsakiye) { ImsakiyeMenusu(m, r); return; }
        if (_listeTuru == ListeTuru.DiniGun) Ekle(m, "_Günü kopyala", () => Panoya(() => Clipboard.SetText(r.Okunus), "Kopyalandı."));
        Ekle(m, o.Tur == OgeTuru.Konu ? "Konuya _git" : o.Video || o.Ses ? "_Oynat" : "_Aç", SeciliyiAc, "Enter");
        if (Sesli(o)) Ekle(m, "_Buradan başlayarak sesleri art arda çal", ListeyiCal, Komutlar.Tusu(Komutlar.ArtArda));
        if (_sesIndirme is not null && (o.Ses || o.Tur == OgeTuru.Konu)) Ekle(m, "Ses indirmeyi durd_ur", () => _sesIndirme?.Cancel(), Komutlar.Tusu(Komutlar.SesIndir));
        else if (o.Ses && SesKonusu(o) is { } sk)
        {
            Ekle(m, "Bu sesi _indir…", () => SesIndir(sk.Id, $"{sk.Baslik}, {o.Baslik}", [SesBaglantisi(o)]), Komutlar.Tusu(Komutlar.SesIndir));
            if (_sesler.Yerel(sk.Id, SesBaglantisi(o)) is { } yerel) Ekle(m, "Bulunduğu _klasörü aç", () => KlasoruAc(yerel));
        }
        if (_listeTuru == ListeTuru.Indirilen && _sesler.SonDosya(o.Id) is { } inen) Ekle(m, "Bulunduğu _klasörü aç", () => KlasoruAc(inen));
        if (o.Tur == OgeTuru.Yazi)
        {
            bool sik = _kullanici.SikMi(o.Id);
            if (_listeTuru != ListeTuru.Sik) Ekle(m, sik ? "_Sık kullanılanlardan çıkar" : "_Sık kullanılanlara ekle", () => ListedenSikDegistir(r));
            Ekle(m, "Listelerime ekle _veya çıkar…", () => ListeyeEkle(r), Komutlar.Tusu(Komutlar.ListeyeEkle));
            if (_listeTuru == ListeTuru.YerImi) m.Items.Add(new MenuItem { Command = Komutlar.YerImiEkle, CommandTarget = Liste, Header = "Yer iminin _notunu düzenle…" });
            if (_yazilar.Kayitli(o.Id) is null) Ekle(m, "İnternetsiz okumak için _indir", () => _ = YaziyiIndir(o));
        }
        if (o.Tur == OgeTuru.Konu && _dizin.Konular.ContainsKey(o.Id)) { SesEkle(m, o.Id); KonuIndirEkle(m, o.Id); }
        if (_listeTuru is ListeTuru.Sik or ListeTuru.Gecmis or ListeTuru.YerImi or ListeTuru.Indirilen or ListeTuru.Kendi)
            Ekle(m, _listeTuru == ListeTuru.Indirilen ? "İndirilen sesleri si_l…" : "_Listeden çıkar", SeciliyiCikar, "Delete");
        if (o is { Id: < 0, Tur: OgeTuru.Konu }) return;
        m.Items.Add(new Separator());
        AdresEkle(m, o);
    }

    private void AdresEkle(ContextMenu m, Oge o)
    {
        Ekle(m, "A_dresini kopyala", () => Panoya(() => Clipboard.SetText(AdresiNe(o)), "Adres kopyalandı."));
        Ekle(m, "_Paylaş…", () => Paylas(o.Baslik, $"{o.Baslik}\r\n{AdresiNe(o)}"));
        Ekle(m, "_Tarayıcıda aç", () => Tarayici(AdresiNe(o)));
    }

    private void ListedenSikDegistir(Satir r)
    {
        // Yer imi satırında başlık yerine not yazar; yazının kendi adı saklanmalı.
        bool eklendi = _kullanici.SikDegistir(r.Oge.Id, r.Imi?.Baslik ?? r.Baslik);
        Bildir(!_kullanici.Kaydet(_kullaniciDosyasi) ? "Sık kullanılanlar diske kaydedilemedi."
            : eklendi ? "Sık kullanılanlara eklendi." : "Sık kullanılanlardan çıkarıldı.");
    }

    private async Task YaziyiIndir(Oge o)
    {
        Bildir("İndiriliyor…");
        try { await _yazilar.YaziAl(o.Id, _kapanis.Token); Bildir($"İndirildi: {o.Baslik}", _kullanici.IndirmeHaberi); }
        catch (Exception h) { if (!_kapanis.IsCancellationRequested) Bildir(HataMetni(h)); }
    }

    // ---- Konular ağacı ----

    /// <summary>Sağ tıklanan konu seçilsin ki menü onun için açılsın.</summary>
    private void AgacSagTiklandi(object s, MouseButtonEventArgs e)
    {
        for (var o = e.OriginalSource as DependencyObject; o is Visual; o = VisualTreeHelper.GetParent(o))
            if (o is TreeViewItem t) { t.Focus(); return; }
    }

    private void AgacMenusu(object s, ContextMenuEventArgs e)
    {
        if (Agac.SelectedItem is not KonuDugumu d) { e.Handled = true; return; }
        var m = Agac.ContextMenu!;
        AutomationProperties.SetName(m, "Konu seçenekleri");
        m.Items.Clear();
        Ekle(m, "Yazı _listesine geç", () => { KonuyuListele(d); ListeyeOdaklan(); }, "Enter");
        if (d.Altlar.Count > 0) Ekle(m, d.Acik ? "Da_ralt" : "_Genişlet", () => { d.Acik = !d.Acik; AgacaOdaklan(); }, d.Acik ? "Sol ok" : "Sağ ok");
        if (_sesIndirme is not null) Ekle(m, "Ses indirmeyi durd_ur", () => _sesIndirme?.Cancel(), Komutlar.Tusu(Komutlar.SesIndir));
        SesEkle(m, d.Konu.Id);
        KonuIndirEkle(m, d.Konu.Id);
        if (d.Konu.Id < 0) return;
        m.Items.Add(new Separator());
        AdresEkle(m, new Oge(OgeTuru.Konu, d.Konu.Id, d.Baslik));
    }

    private void SesEkle(ContextMenu m, int konu)
    {
        if (_dizin.AltOgeler(konu).Any(Sesli)) Ekle(m, "Bütün _seslerini art arda çal", () => KonuyuCal(konu), Komutlar.Tusu(Komutlar.ArtArda));
        var k = _dizin.Konular[konu];
        if (_sesIndirme is null && k.Ogeler.Count(o => o.Ses) is var n and > 0) Ekle(m, $"Bütün seslerini _indir ({n} ses)…", () => KonununSesleriniIndir(k));
    }

    private void KonuIndirEkle(ContextMenu m, int konu)
    {
        if (_indirme is not null) { Ekle(m, "Yazı i_ndirmeyi durdur", () => _indirme?.Cancel()); return; }
        var nolar = _dizin.AltYazilar(konu);
        if (nolar.Count > 0) Ekle(m, $"Bütün ya_zılarını indir ({nolar.Count} yazı)", () => _ = YazilariIndir(nolar, _dizin.Konular[konu].Baslik));
    }
}
