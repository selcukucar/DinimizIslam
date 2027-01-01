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
    private List<int> _duzen = [];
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
                (BolumSonundaDur, Ilerledi, _yon) = (false, true, 1);
                // "Sonrakine geç" kapalıyken tekrarlama, biten bölümün kendisini yineler.
                if (!dur && Tekrarla && !SonrakineGec && !Surekli) { Baslat(_sira); return; }
                var yeni = Siradaki(1, Tekrarla);
                // Uyku zamanlayıcısı bölüm sonunda durdurunca kitap sonraki bölümden sürsün.
                if (yeni is { } y && y != _sira) _kullanici().SesBasladi(_liste[y].Adres);
                if (!dur && (SonrakineGec || Surekli) && yeni is { } s) Baslat(s);
                else { Kapat(); if (!dur && SiraDisi?.Invoke(1) != true) Haber(_kullanici().SesBittiHaberi, "Ses bitti."); }
            };
            m.Hata += (metin, dosyaYok) =>
            {
                if (m != _motor || !Yuklu) return;
                if (!dosyaYok) { Kapat(); _bildir(metin); return; }
                // Kitabın ölü bir bölümü gerisini dinlemeye engel olmasın; gidilen yönde atlanır.
                var ad = _liste[_sira].Metin;
                _kullanici().SesYeriSil(_liste[_sira].Adres);
                _bitti = true;
                // Bütün bölümler ölüyse tekrarlama boşuna dönüp durmasın; başa ancak arada bir ses çaldıysa dönülür.
                var yeni = Siradaki(_yon, false);
                if (yeni is null && Tekrarla && Ilerledi) { Ilerledi = false; yeni = Siradaki(_yon, true); }
                if (yeni is { } s) Baslat(s, $"{ad}: bu ses sitede yok, atlandı. ");
                else { int yon = _yon; Kapat(); if (SiraDisi?.Invoke(yon) != true) _bildir($"{ad}: bu ses sitede yok."); }
            };
        }
    }

    /// <summary>Tuşa basılı tutulunca art arda gelen kısa haberler; verilmezse ötekiler gibi söylenir.</summary>
    public Action<string>? Anlik { get; set; }
    /// <summary>Kullanıcının Ayarlar'dan kapattığı haber buraya gelir; yalnız yazılır, söylenmez.</summary>
    public Action<string>? Sessiz { get; set; }
    private void Haber(bool soylensin, string metin) { if (soylensin) _bildir(metin); else Sessiz?.Invoke(metin); }
    public int AtlamaSuresi { get; set; } = 10;
    public bool SonrakineGec { get; set; } = true;
    /// <summary>Art arda çalma açıkken yazının bölümleri, ayar ne olursa olsun birbirini izler.</summary>
    public bool Surekli { get; set; }
    /// <summary>Yazının ilk ya da son bölümünün dışına çıkılınca sorulur; art arda çalma bunu üstlenirse doğru döner.</summary>
    public Func<int, bool>? SiraDisi { get; set; }
    /// <summary>Uyku zamanlayıcısının "bu bölüm bitince" seçeneği. O zaman kimse uyandırılmasın diye haber de verilmez.</summary>
    public bool BolumSonundaDur { get; set; }
    /// <summary>Bölümler rastgele sırayla, her biri bir kez çalar.</summary>
    public bool Karisik { get; set { if (field == value) return; field = value; DuzenKur(); } }
    /// <summary>Son bölümden sonra başa dönülür; tek ses yeniden çalar.</summary>
    public bool Tekrarla { get; set; }
    /// <summary>Son denetimden beri bir ses sonuna kadar çaldı ya da kullanıcı bölüm değiştirdi. Çalınamayan seslerde sonsuz tekrarı önler.</summary>
    public bool Ilerledi { get; set; }
    /// <summary>Başlayan bölümü uzun ve kısa biçimde haber verir; verilmezse uzunu söylenir.</summary>
    public Action<string, string, string>? BolumHaberi { get; set; }
    public string? Adres => Yuklu ? _liste[_sira].Adres : null;
    public int Adet => _liste.Count;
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
        (_yon, _sira) = (1, sira);
        DuzenKur();
        Baslat(sira, ilk: true);
    }

    /// <summary>Çalma sırası. Karışıkta o anki bölüm başta, ötekiler rastgeledir.</summary>
    private void DuzenKur()
    {
        if (!Karisik) { _duzen = [.. Enumerable.Range(0, _liste.Count)]; return; }
        var d = Enumerable.Range(0, _liste.Count).Where(i => i != _sira).ToArray();
        Random.Shared.Shuffle(d);
        _duzen = Yuklu ? [_sira, .. d] : [];
    }

    /// <summary>Verilen yönde çalınacak bölüm; sona gelinmişse ve başa dönülmeyecekse boş.</summary>
    private int? Siradaki(int yon, bool sar)
    {
        int y = _duzen.IndexOf(_sira) + yon;
        if (y >= 0 && y < _duzen.Count) return _duzen[y];
        if (!sar) return null;
        if (Karisik && yon > 0 && _duzen.Count > 1)
        {
            // Yeni tur yeniden karıştırılır; az önce biten ses en sona kalır.
            DuzenKur();
            _duzen.RemoveAt(0);
            _duzen.Add(_sira);
        }
        return yon > 0 ? _duzen[0] : _duzen[^1];
    }

    private void Baslat(int sira, string once = "", bool ilk = false)
    {
        bool ayni = !ilk && sira == _sira;
        YeriSakla();
        _motor.Kapat();
        (_sira, _bitti) = (sira, false);
        _motor = _liste[sira].Tur == BaglantiTuru.Video ? _video : _mp3;
        var b = _liste[sira];
        var bas = TimeSpan.FromSeconds(_kullanici().SesteDevam ? _kullanici().SesinYeri(b.Adres) : 0);
        if (_liste.Count > 1) _kullanici().SesBasladi(b.Adres);
        var yerel = _yerel(YaziId, b);
        string yer = bas > TimeSpan.Zero ? $", kaldığı yerden, {Sure(bas)}" : "", uzun = $"{once}Çalıyor: {Ad}{yer}";
        // Tekrarlanan tek ses her dönüşte kendini haber vermez; dinlemeyi böler.
        if (!ayni || once.Length > 0)
        {
            if (BolumHaberi is null) _bildir(uzun);
            else BolumHaberi(uzun, ilk ? uzun : once + BolumAdi + yer, once + yer.TrimStart(',', ' '));
        }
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

    private string BolumAdi => _liste[_sira].Metin + (_liste.Count > 1 ? $", {_sira + 1} / {_liste.Count}" : "");
    private string Ad => (_baslik is null || _baslik == _liste[_sira].Metin ? "" : $"{_baslik}, ") + BolumAdi;

    public void OynatDuraklat()
    {
        if (_motor.Caliyor) { _motor.Duraklat(); YeriSakla(); Haber(_kullanici().DuraklatHaberi, "Duraklatıldı."); }
        else { _motor.Oynat(); Haber(_kullanici().DuraklatHaberi, "Devam ediyor."); }
    }

    public void BolumDegistir(int yon)
    {
        Ilerledi = true;
        var yeni = Siradaki(yon, Tekrarla && _liste.Count > 1);
        if (yeni is null && SiraDisi?.Invoke(yon) == true) return;
        if (yeni is { } s) { _yon = yon; Baslat(s); }
        else if (_liste.Count == 1) _bildir("Başka bölüm yok.");
        else if (Karisik) _bildir(yon < 0 ? "Karışık çalmada ilk bölümdesiniz." : "Karışık çalmada bütün bölümler çalındı.");
        else _bildir(yon < 0 ? "İlk bölümdesiniz." : "Son bölümdesiniz.");
    }

    /// <summary>Listenin ilk ya da son bölümüne gider.</summary>
    public void UcaGit(bool son)
    {
        int hedef = son ? _liste.Count - 1 : 0;
        if (_liste.Count == 1) { _bildir("Başka bölüm yok."); return; }
        if (hedef == _sira) { _bildir(son ? "Son bölümdesiniz." : "İlk bölümdesiniz."); return; }
        (Ilerledi, _yon) = (true, son ? -1 : 1); // Uçtaki bölüm sitede yoksa içeri doğru atlanır.
        Baslat(hedef);
        DuzenKur();
    }

    /// <summary>"Geçen 14 saniye, kalan 7 dakika 44 saniye." Süre henüz bilinmiyorsa yalnız geçen söylenir.</summary>
    public void GecenKalan()
    {
        var (gecen, toplam) = (TimeSpan.FromSeconds((int)_motor.Konum.TotalSeconds), TimeSpan.FromSeconds((int)_motor.Toplam.TotalSeconds));
        _bildir($"Geçen {Sure(gecen)}" + (toplam > TimeSpan.Zero ? $", kalan {Sure(toplam > gecen ? toplam - gecen : TimeSpan.Zero)}." : ", toplam süre bilinmiyor."));
    }

    public void Durdur() { Kapat(); Haber(_kullanici().DuraklatHaberi, "Ses durduruldu."); }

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
