using System.IO;
using System.Windows.Threading;
using DinimizIslam.Cekirdek;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace DinimizIslam.Arayuz;

/// <summary>WPF'in kendi MediaPlayer'ı sitenin https adreslerini açamadığı için Windows'un oynatıcısı kullanılır.</summary>
public sealed class Mp3Motoru : ISesMotoru
{
    private readonly MediaPlayer _oynatici = new();
    private MediaSource? _kaynak;
    private FileStream? _dosya;
    private TimeSpan? _baslangic; // Ses açılana kadar gidilecek yer; oynatıcı daha önce konum kabul etmez.
    private bool _calsin;
    private volatile int _no; // Her açılan sesin numarası; öncekinden geç gelen olaylar böyle ayıklanır.
    public event Action? Bitti;
    public event Action<string>? Hata;

    public Mp3Motoru()
    {
        // Olaylar başka iş parçacığından gelir.
        var arayuz = Dispatcher.CurrentDispatcher;
        _oynatici.MediaOpened += (_, _) => arayuz.BeginInvoke(() =>
        {
            if (_kaynak is not { IsOpen: true } || _baslangic is not { } b) return;
            _baslangic = null;
            _oynatici.PlaybackSession.Position = b;
            if (_calsin) _oynatici.Play();
        });
        _oynatici.MediaEnded += (_, _) => { int no = _no; arayuz.BeginInvoke(() => { if (no == _no) Bitti?.Invoke(); }); };
        _oynatici.MediaFailed += (_, _) => { int no = _no; arayuz.BeginInvoke(() => { if (no == _no) Hata?.Invoke("Ses açılamadı. İnternet bağlantınızı denetleyin."); }); };
    }

    public bool Caliyor => _baslangic is not null ? _calsin
        : _oynatici.PlaybackSession.PlaybackState switch { MediaPlaybackState.Paused => false, MediaPlaybackState.None => _calsin, _ => true };
    public TimeSpan Konum
    {
        get => _baslangic ?? _oynatici.PlaybackSession.Position;
        set { if (_baslangic is not null) _baslangic = value; else _oynatici.PlaybackSession.Position = value; }
    }
    public TimeSpan Toplam => _oynatici.PlaybackSession.NaturalDuration;
    public double Duzey { set => _oynatici.Volume = value; }

    public void Ac(Baglanti b, TimeSpan baslangic)
    {
        Kapat();
        (_calsin, _baslangic) = (true, baslangic > TimeSpan.Zero ? baslangic : null);
        var adres = new Uri(b.Adres);
        if (adres.IsFile)
        {
            // Oynatıcı "file:" adreslerini açamıyor; dosya akış olarak verilir.
            try { _dosya = File.OpenRead(adres.LocalPath); }
            catch (Exception h) when (h is IOException or UnauthorizedAccessException) { Hata?.Invoke("İndirilmiş ses dosyası açılamadı."); return; }
            _kaynak = MediaSource.CreateFromStream(_dosya.AsRandomAccessStream(), "audio/mpeg");
        }
        else _kaynak = MediaSource.CreateFromUri(adres);
        _oynatici.Source = _kaynak;
        if (_baslangic is null) _oynatici.Play();
    }

    public void Oynat() { _calsin = true; if (_baslangic is null) _oynatici.Play(); }
    public void Duraklat() { _calsin = false; if (_baslangic is null) _oynatici.Pause(); }

    public void Kapat()
    {
        _no++;
        (_calsin, _baslangic) = (false, null);
        _oynatici.Source = null;
        _kaynak?.Dispose(); // İndirilmiş dosya kilitli kalmasın.
        _dosya?.Dispose();
        (_kaynak, _dosya) = (null, null);
    }
}
