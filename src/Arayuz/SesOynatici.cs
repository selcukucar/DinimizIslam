using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Bir ses türünü çalan altyapı. Bütün üyeler arayüz iş parçacığında kullanılır.</summary>
public interface ISesMotoru
{
    event Action? Bitti;
    /// <summary>Neden ve dosyanın sitede hiç bulunmadığı.</summary>
    event Action<string, bool>? Hata;
    bool Caliyor { get; }
    TimeSpan Konum { get; set; }
    TimeSpan Toplam { get; }
    double Duzey { set; }
    void Ac(Baglanti b, TimeSpan baslangic);
    void Oynat();
    void Duraklat();
    void Kapat();
}

/// <summary>Yazılardaki sesleri ve videoları çalar. Bir bölüm bitince aynı yazıdaki sonrakine geçer.</summary>
public sealed class SesOynatici
{
    private readonly ISesMotoru _mp3, _video;
    private readonly Action<string> _bildir;
    private readonly Func<Kullanici> _kullanici;
    private readonly Func<int, Baglanti, string?> _yerel;
    private ISesMotoru _motor;
    private List<Baglanti> _liste = [];
    private int _sira, _yon = 1;
    private bool _bitti;
    private string? _baslik;

    /// <param name="kullanici">Yedek geri yüklenince nesne değiştiği için her seferinde sorulur.</param>
    /// <param name="yerel">Ses indirilmişse dosyasını verir.</param>
    public SesOynatici(ISesMotoru mp3, ISesMotoru video, double duzey, Action<string> bildir,
        Func<Kullanici> kullanici, Func<int, Baglanti, string?> yerel)
    {
        (_mp3, _video, _motor, _bildir, _kullanici, _yerel) = (mp3, video, mp3, bildir, kullanici, yerel);
        Duzey = _mp3.Duzey = _video.Duzey = duzey;
        foreach (var m in new[] { mp3, video })
        {
            m.Bitti += () =>
            {
                if (m != _motor || !Yuklu) return;
                _kullanici().SesYeriSil(_liste[_sira].Adres);
                _bitti = true; // Kapanırken "kaldığı yer" olarak yeniden yazılmasın.
                bool dur = BolumSonundaDur;
                BolumSonundaDur = false;
                // Uyku zamanlayıcısı bölüm sonunda durdurunca kitap sonraki bölümden sürsün.
                if (_sira + 1 < _liste.Count) _kullanici().SesBasladi(_liste[_sira + 1].Adres);
                if (!dur && (SonrakineGec || Surekli) && _sira + 1 < _liste.Count) { _yon = 1; Baslat(_sira + 1); }
                else { Kapat(); if (!dur && SiraDisi?.Invoke(1) != true) _bildir("Ses bitti."); }
            };
            m.Hata += (metin, dosyaYok) =>
            {
                if (m != _motor || !Yuklu) return;
                if (!dosyaYok) { Kapat(); _bildir(metin); return; }
                // Kitabın ölü bir bölümü gerisini dinlemeye engel olmasın; gidilen yönde atlanır.
                var ad = _liste[_sira].Metin;
                _kullanici().SesYeriSil(_liste[_sira].Adres);
                _bitti = true;
                int yeni = _sira + _yon;
                if (yeni >= 0 && yeni < _liste.Count) Baslat(yeni, $"{ad}: bu ses sitede yok, atlandı. ");
                else { int yon = _yon; Kapat(); if (SiraDisi?.Invoke(yon) != true) _bildir($"{ad}: bu ses sitede yok."); }
            };
        }
    }

    /// <summary>Tuşa basılı tutulunca art arda gelen kısa haberler; verilmezse ötekiler gibi söylenir.</summary>
    public Action<string>? Anlik { get; set; }
    public int AtlamaSuresi { get; set; } = 10;
    public bool SonrakineGec { get; set; } = true;
    /// <summary>Art arda çalma açıkken yazının bölümleri, ayar ne olursa olsun birbirini izler.</summary>
    public bool Surekli { get; set; }
    /// <summary>Yazının ilk ya da son bölümünün dışına çıkılınca sorulur; art arda çalma bunu üstlenirse doğru döner.</summary>
    public Func<int, bool>? SiraDisi { get; set; }
    /// <summary>Uyku zamanlayıcısının "bu bölüm bitince" seçeneği. O zaman kimse uyandırılmasın diye haber de verilmez.</summary>
    public bool BolumSonundaDur { get; set; }
    public bool Caliyor => Yuklu && _motor.Caliyor;
    public bool Yuklu => _liste.Count > 0;
    public int YaziId { get; private set; }
    /// <summary>Bu sesin kitabı ya da listesi açıksa doğru.</summary>
    public bool Icinde(string? adres) => adres is not null && _liste.Exists(b => b.Adres == adres);
    public double Duzey { get; private set; }

    public void Cal(int yaziId, List<Baglanti> sesler, int sira, string? baslik = null)
    {
        YeriSakla();
        YaziId = yaziId;
        (_liste, _baslik) = (sesler, baslik);
        _bitti = true; // Önceki listenin yeri yukarıda saklandı.
        _yon = 1;
        Baslat(sira);
    }

    private void Baslat(int sira, string once = "")
    {
        YeriSakla();
        _motor.Kapat();
        (_sira, _bitti) = (sira, false);
        _motor = _liste[sira].Tur == BaglantiTuru.Video ? _video : _mp3;
        var b = _liste[sira];
        var bas = TimeSpan.FromSeconds(_kullanici().SesteDevam ? _kullanici().SesinYeri(b.Adres) : 0);
        if (_liste.Count > 1) _kullanici().SesBasladi(b.Adres);
        var yerel = _yerel(YaziId, b);
        _bildir($"{once}Çalıyor: {Ad}{(bas > TimeSpan.Zero ? $", kaldığı yerden, {Sure(bas)}" : "")}");
        _motor.Ac(yerel is null ? b : b with { Adres = new Uri(yerel).AbsoluteUri }, bas);
    }

    /// <summary>Çalan sesin yerini kullanıcı bilgisine yazar; diske kaydetmez.</summary>
    public void YeriSakla()
    {
        if (Yuklu && !_bitti) _kullanici().SesYeriYaz(_liste[_sira].Adres, _motor.Konum.TotalSeconds, _motor.Toplam.TotalSeconds);
    }

    public void BasaAl()
    {
        _kullanici().SesYeriSil(_liste[_sira].Adres);
        _motor.Konum = TimeSpan.Zero;
        if (!_motor.Caliyor) _motor.Oynat();
        _bildir($"Baştan çalıyor: {Ad}");
    }

    /// <summary>Uyku zamanlayıcısı dolunca sessizce duraklatır.</summary>
    public bool SessizDuraklat()
    {
        if (!Caliyor) return false;
        _motor.Duraklat();
        YeriSakla();
        return true;
    }

    private string Ad => (_baslik is null || _baslik == _liste[_sira].Metin ? "" : $"{_baslik}, ") + _liste[_sira].Metin + (_liste.Count > 1 ? $", {_sira + 1} / {_liste.Count}" : "");

    public void OynatDuraklat()
    {
        if (_motor.Caliyor) { _motor.Duraklat(); YeriSakla(); _bildir("Duraklatıldı."); }
        else { _motor.Oynat(); _bildir("Devam ediyor."); }
    }

    public void BolumDegistir(int yon)
    {
        int yeni = _sira + yon;
        if ((yeni < 0 || yeni >= _liste.Count) && SiraDisi?.Invoke(yon) == true) return;
        if (yeni < 0) _bildir("İlk bölümdesiniz.");
        else if (yeni >= _liste.Count) _bildir("Son bölümdesiniz.");
        else { _yon = yon; Baslat(yeni); }
    }

    public void Durdur() { Kapat(); _bildir("Ses durduruldu."); }

    private void Kapat() { YeriSakla(); _liste = []; YaziId = 0; BolumSonundaDur = false; _motor.Kapat(); }

    public void Atla(int yon, string ek = "")
    {
        var yeni = _motor.Konum + TimeSpan.FromSeconds(yon * AtlamaSuresi);
        if (yeni < TimeSpan.Zero) yeni = TimeSpan.Zero;
        if (_motor.Toplam > TimeSpan.Zero && yeni > _motor.Toplam) yeni = _motor.Toplam;
        _motor.Konum = yeni;
        (Anlik ?? _bildir)(Sure(yeni) + ek);
    }

    public void DuzeyKoy(double duzey) => Duzey = _mp3.Duzey = _video.Duzey = Math.Clamp(Math.Round(duzey, 1), 0, 1);

    public void SesAyarla(double fark, string ek = "")
    {
        DuzeyKoy(Duzey + fark);
        (Anlik ?? _bildir)($"Ses düzeyi yüzde {Duzey * 100:F0}{ek}");
    }

    public void Bilgi(string ek) => _bildir($"{Ad}, {Sure(_motor.Konum)}"
        + (_motor.Toplam > TimeSpan.Zero ? $" / {Sure(_motor.Toplam)}" : "") + (_motor.Caliyor ? "" : ", duraklatıldı") + ek);

    public static string Sure(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours} saat {t.Minutes} dakika {t.Seconds} saniye"
        : t.Minutes > 0 ? $"{t.Minutes} dakika {t.Seconds} saniye" : $"{t.Seconds} saniye";
}
