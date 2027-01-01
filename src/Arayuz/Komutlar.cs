using System.Runtime.CompilerServices;
using System.Windows.Input;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

public static class Komutlar
{
    private static readonly Dictionary<string, string[]> _varsayilan = [];

    public static readonly RoutedUICommand
        Ara = Yap("Başlıklarda _ara", "Ctrl+F"),
        IcerikAra = Yap("Yazıların _içinde ara", "Ctrl+Shift+F"),
        Konular = Yap("_Konular", "Ctrl+D1"),
        Yazilar = Yap("Yazı _listesi", "Ctrl+D2"),
        Metin = Yap("Yazı _metni", "Ctrl+D3"),
        Listelerim = Yap("Lis_telerim", "Ctrl+D0"),
        SikListe = Yap("_Sık kullanılanlar", "Ctrl+D4"),
        Gecmis = Yap("Son _okunanlar", "Ctrl+D5"),
        YerImleri = Yap("Y_er imleri", "Ctrl+D6"),
        YeniYazilar = Yap("Yeni ya_zılar", "Ctrl+D7"),
        IndirilenSesler = Yap("İndirilen sesle_r", "Ctrl+D8"),
        Videolar = Yap("_Videolar", "Ctrl+D9"),
        SesliYayinlar = Yap("Sesli yayı_nlar", "Ctrl+H"),
        Imsakiye = Yap("İmsaki_ye", "Ctrl+M"),
        DiniGunler = Yap("Dini g_ünler", "Ctrl+N"),
        GununYazisi = Yap("_Günün yazısı", "Ctrl+G"),
        Devam = Yap("Kaldığım yerden _devam et", "Ctrl+R"),
        Geri = Yap("_Önceki yazıya dön", "Alt+Left"),
        SonrakiBolum = Yap("Sonraki alana geç", "F6"),
        OncekiBolum = Yap("Önceki alana geç", "Shift+F6"),
        SikDegistir = Yap("_Sık kullanılanlara ekle veya çıkar", "Ctrl+D"),
        ListeyeEkle = Yap("Listelerime ekle _veya çıkar…", "Ctrl+L"),
        YerImiEkle = Yap("Yer imi ekle veya _not yaz…", "Ctrl+F2"),
        SonrakiYerImi = Yap("Sonraki _yer imi", "F2"),
        OncekiYerImi = Yap("Önceki ye_r imi", "Shift+F2"),
        Baglantilar = Yap("Yazıdaki _bağlantılar ve sesler…", "Ctrl+K"),
        Kopyala = Yap("Yazının tamamını _kopyala", "Ctrl+Shift+C"),
        ParagrafKopyala = Yap("Bulunduğum _paragrafı kopyala", "Ctrl+Shift+P"),
        AdresKopyala = Yap("Yazının _adresini kopyala", "Ctrl+Shift+L"),
        ResimKopyala = Yap("Seçili bölümü res_im olarak kopyala", "Ctrl+Shift+R"),
        ResimKaydet = Yap("Seçili bölümü resim olarak kay_det…", "Ctrl+Shift+S"),
        Paylas = Yap("Pa_ylaş…", "Ctrl+Shift+Y"),
        MetinKaydet = Yap("Metin d_osyası olarak kaydet…", "Ctrl+Shift+T"),
        SeciliAra = Yap("Seçili metni başlıklarda a_ra", "Ctrl+E"),
        Tarayici = Yap("_Tarayıcıda aç", "Ctrl+T"),
        YazidaBul = Yap("Yazıda bu_l…", "Ctrl+Shift+B"),
        SonrakiSual = Yap("Sonraki s_ual", "F4"),
        OncekiSual = Yap("Önceki su_al", "Shift+F4"),
        SonrakiEslesme = Yap("Metinde sonraki _eşleşme", "F3"),
        OncekiEslesme = Yap("Metinde önceki e_şleşme", "Shift+F3"),
        Buyut = Yap("Metni b_üyüt", "Ctrl+Add", "Ctrl+OemPlus"),
        Kucult = Yap("Metni kü_çült", "Ctrl+Subtract", "Ctrl+OemMinus"),
        Oynat = Yap("Sesi _oynat veya duraklat", "F8"),
        SesDurdur = Yap("Sesi _durdur", "Shift+F8"),
        SesBilgi = Yap("Çalan ses ve _süresi", "Ctrl+F8"),
        SesGeri = Yap("Sesi _geri sar", "F7"),
        SesIleri = Yap("Sesi _ileri sar", "F9"),
        SesOnceki = Yap("_Önceki ses bölümü", "Z", "Shift+F7"),
        SesSonraki = Yap("So_nraki ses bölümü", "B", "Shift+F9"),
        SesIlk = Yap("İlk ses bölü_mü", "Ctrl+B"),
        SesSon = Yap("Son ses böl_ümü", "Ctrl+Z"),
        SesSure = Yap("Geçen ve kalan sü_re", "E"),
        Karisik = Yap("Karı_şık çal", "S"),
        Tekrarla = Yap("T_ekrarla", "R"),
        SesBasa = Yap("Sesi _baştan başlat", "Ctrl+Shift+F8"),
        ArtArda = Yap("Sesleri ar_t arda çal", "Ctrl+Shift+A"),
        Uyku = Yap("_Uyku zamanlayıcısı…", "Ctrl+U"),
        SesIndir = Yap("Ses_leri indir…", "Ctrl+S"),
        SesKis = Yap("Sesi _kıs", "Ctrl+F7"),
        SesAc = Yap("Sesi _aç", "Ctrl+F9"),
        OkTuslari = Yap("Ok tuşları _çalan sesi yönetsin ya da gezinsin", "Ctrl+Shift+O"),
        Yenile = Yap("Konu listesini siteden _yenile", "F5"),
        Ayarlar = Yap("_Ayarlar…", "Ctrl+OemComma"),
        Kilavuz = Yap("Kullanım _kılavuzu", "F1"),
        Kisayollar = Yap("Klavye kı_sayolları", "Ctrl+F1");

    public static readonly (string Ad, RoutedUICommand[] Komutlar)[] Gruplar =
    [
        ("Arama", [Ara, IcerikAra, YazidaBul, SonrakiEslesme, OncekiEslesme]),
        ("Gezinme", [Konular, Yazilar, Metin, SonrakiSual, OncekiSual, SikListe, Listelerim, Gecmis, YerImleri, YeniYazilar, IndirilenSesler, Videolar, SesliYayinlar, Imsakiye, DiniGunler, GununYazisi, Devam, Geri, SonrakiBolum, OncekiBolum]),
        ("Yazı", [SikDegistir, ListeyeEkle, YerImiEkle, SonrakiYerImi, OncekiYerImi, Baglantilar, Kopyala, ParagrafKopyala, AdresKopyala, ResimKopyala, ResimKaydet, MetinKaydet, Paylas, SeciliAra, Tarayici, Buyut, Kucult]),
        ("Ses", [Oynat, SesDurdur, SesSure, SesBilgi, SesGeri, SesIleri, SesOnceki, SesSonraki, SesIlk, SesSon, SesBasa, Karisik, Tekrarla, ArtArda, Uyku, SesIndir, SesKis, SesAc, OkTuslari]),
        ("Uygulama", [Yenile, Ayarlar, Kilavuz, Kisayollar])
    ];

    /// <summary>Çalan sesi yöneten komutlar. Yalnız bunlara tek harfli kısayol verilebilir.</summary>
    public static bool SesMi(RoutedUICommand k) => Gruplar.Single(g => g.Ad == "Ses").Komutlar.Contains(k);

    public static IEnumerable<RoutedUICommand> Tumu => Gruplar.SelectMany(g => g.Komutlar);
    public static IReadOnlyDictionary<string, string[]> Varsayilan => _varsayilan;

    public static string Ad(RoutedUICommand k) => k.Text.Replace("_", "").TrimEnd('…');

    /// <summary>Komutun geçerli kısayolunun okunuşu; yoksa boş metin.</summary>
    public static string Tusu(RoutedUICommand k)
    {
        var l = k.InputGestures.OfType<KeyGesture>().Select(h => h.DisplayString).ToArray();
        return l.Length == 0 ? "" : k.InputGestures[0] is SesHareketi ? string.Join(" ya da ", l) : l[0];
    }

    /// <summary>Tek harf ve Ctrl+Z gibi, pencerenin kendisinin dinlediği kısayolun komutu.</summary>
    public static (RoutedUICommand Komut, bool TekHarf)? Dinlenen(Key tus, ModifierKeys ek)
    {
        foreach (var k in Tumu)
            if (k.InputGestures.OfType<SesHareketi>().FirstOrDefault(h => h.Uyar(tus, ek)) is { } h) return (k, h.TekHarf);
        return null;
    }

    /// <summary>Kullanıcının kısayollarını bütün komutlara uygular.</summary>
    public static void Uygula(IReadOnlyDictionary<string, string> ozel)
    {
        var gecerli = KisayolCozucu.Coz(_varsayilan, ozel);
        foreach (var k in Tumu)
        {
            k.InputGestures.Clear();
            foreach (var t in gecerli[k.Name])
                if (Tus.Hareket(t, SesMi(k)) is { } h) k.InputGestures.Add(h);
        }
    }

    // Alanın adı komutun kimliğidir ve kullanıcı dosyasına yazılır; değiştirilirse eski seçimler kaybolur.
    private static RoutedUICommand Yap(string metin, string tus, string? ikinci = null, [CallerMemberName] string ad = "")
    {
        _varsayilan[ad] = ikinci is null ? [tus] : [tus, ikinci];
        return new RoutedUICommand(metin, ad, typeof(Komutlar),
            new InputGestureCollection(_varsayilan[ad].Select(t => Tus.Hareket(t, true)!).ToList()));
    }
}
