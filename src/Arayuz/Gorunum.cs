using System.Collections.ObjectModel;
using System.ComponentModel;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Konu ağacındaki bir dal. Alt dallar ancak açılınca oluşturulur.</summary>
public sealed class KonuDugumu : INotifyPropertyChanged
{
    private readonly Dizin _dizin;
    private bool _acik, _secili;
    private ObservableCollection<KonuDugumu>? _altlar;

    public KonuDugumu(Dizin dizin, Konu konu, KonuDugumu? ust)
    {
        (_dizin, Konu, Ust) = (dizin, konu, ust);
    }

    public Konu Konu { get; }
    public KonuDugumu? Ust { get; }
    public string Baslik => Konu.Baslik;

    /// <summary>Üst dallardan biri tekrar alt konu olarak geçerse sonsuz derinlik oluşmasın diye atlanır.</summary>
    public ObservableCollection<KonuDugumu> Altlar => _altlar ??= new(Konu.Ogeler
        .Where(o => o.Tur == OgeTuru.Konu && !Atalar().Any(a => a.Konu.Id == o.Id))
        .Select(o => new KonuDugumu(_dizin, _dizin.Konular[o.Id], this)));

    /// <summary>Konu genişletilince seslendirilen özet; örneğin "8 alt konu, 3 yazı".</summary>
    public string Ozet
    {
        get
        {
            int yazi = Konu.Ogeler.Count(o => o.Tur == OgeTuru.Yazi),
                video = Konu.Ogeler.Count(o => o.Video), ses = Konu.Ogeler.Count(o => o.Ses), sehir = Konu.Ogeler.Count(o => o.Sehir),
                dis = Konu.Ogeler.Count(o => o.Tur == OgeTuru.Dis) - video - ses - sehir;
            if (sehir > 0) return $"{sehir} şehir";
            var l = new List<string> { Altlar.Count > 0 ? $"{Altlar.Count} alt konu" : "Alt konu yok" };
            if (yazi > 0) l.Add($"{yazi} yazı");
            if (ses > 0) l.Add($"{ses} ses");
            if (video > 0) l.Add($"{video} video");
            if (dis > 0) l.Add($"{dis} bağlantı");
            return string.Join(", ", l);
        }
    }

    private IEnumerable<KonuDugumu> Atalar()
    {
        for (var d = this; d is not null; d = d.Ust) yield return d;
    }

    public bool Acik { get => _acik; set { _acik = value; Bildir(nameof(Acik)); } }
    public bool Secili { get => _secili; set { _secili = value; Bildir(nameof(Secili)); } }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Bildir(string ad) => PropertyChanged?.Invoke(this, new(ad));
    public override string ToString() => Baslik;
}

/// <summary>Listedeki satır. Ekran okuyucu önce başlığı, sonra türü ve konuyu söyler.</summary>
public sealed class Satir(Oge oge, string konuAdi = "", int konum = 0, string? Sorgu = null, YerImi? Imi = null, KendiListe? Liste = null, ImsakiyeGunu? Gun = null) : INotifyPropertyChanged
{
    public Oge Oge => oge;
    public int Konum => konum;
    public string? Sorgu { get; } = Sorgu;
    public YerImi? Imi { get; } = Imi;
    public KendiListe? Liste { get; } = Liste;
    public ImsakiyeGunu? Gun { get; } = Gun;

    /// <summary>Dinleme durumu gibi sonradan değişen ek; örneğin "çalıyor".</summary>
    public string Not
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            PropertyChanged?.Invoke(this, new(nameof(Ek)));
            PropertyChanged?.Invoke(this, new(nameof(Okunus)));
        }
    } = "";
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Baslik => Oge.Baslik;
    public string Ek => string.Join(", ", new[]
    {
        Oge.Tur switch { OgeTuru.Konu => "alt konu", OgeTuru.Dis => Oge.Video ? "video" : Oge.Ses ? "ses" : Oge.SiteIci || Oge.Sehir ? "" : "tarayıcıda açılır", _ => "" }, konuAdi, Not
    }.Where(s => s.Length > 0));
    public string Okunus => Ek.Length > 0 ? $"{Baslik}, {Ek}" : Baslik;
    public override string ToString() => Okunus;
}

public sealed record BaglantiSatiri(Baglanti Baglanti)
{
    public string Okunus => Baglanti.Metin + Baglanti.Tur switch
    {
        BaglantiTuru.Ses => ", ses",
        BaglantiTuru.Video => ", video",
        BaglantiTuru.Dis => ", tarayıcıda açılır",
        BaglantiTuru.Konu => ", konu",
        _ => ", yazı"
    };
    public override string ToString() => Okunus;
}
