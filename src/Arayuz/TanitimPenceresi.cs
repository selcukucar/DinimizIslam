using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace IslamiBilgiler.Arayuz;

/// <summary>Yeni kullanıcı için beş kısa adım. İlk açılışta bir kez önerilir, sonra Yardım menüsünden açılır.</summary>
public sealed class TanitimPenceresi : Window
{
    /// <summary>Kısayollar, kullanıcının o anki seçimiyle yazılır.</summary>
    public static string[] Adimlar() => [.. new[]
    {
        "Pencerede dört alan vardır: arama kutusu, konular ağacı, yazı listesi ve yazı metni. Alanlar arasında {SonrakiBolum} ile ileri, {OncekiBolum} ile geri gidersiniz.",
        "Uygulama konular ağacında açılır. Yukarı ve aşağı okla konu seçin, sağ okla konuyu genişletin. Enter o konunun yazı listesine geçer.",
        "Listede bir yazı seçip Enter'a basın; yazı açılır ve ok tuşlarıyla satır satır okunur. Escape bir adım geri götürür: metinden listeye, listeden konulara.",
        "Yazıda ses varsa boşluk tuşu başlatır, duraklatır ve sürdürür. Çok bölümlü seste {SesSonraki} sonraki, {SesOnceki} önceki bölüme geçer. Sesli kitaplar için {SesliYayinlar}, başlıklarda aramak için {Ara} kullanın.",
        "Bir satırda ya da yazıda neler yapabileceğinizi görmek için Uygulama tuşuna veya Shift+F10'a basın. Bütün özellikler kullanım kılavuzunda anlatılır: {Kilavuz}. Bu tanıtımı Yardım menüsünden yeniden açabilirsiniz."
    }.Select(Kilavuz.KisayollariYaz)];

    private readonly string[] _adimlar = Adimlar();
    private int _adim;

    public TanitimPenceresi()
    {
        (Width, SizeToContent, ResizeMode, ShowInTaskbar) = (560, SizeToContent.Height, ResizeMode.NoResize, false);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var yazi = new TextBox { IsReadOnly = true, IsReadOnlyCaretVisible = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new(0), FontSize = 18, MinHeight = 150 };
        var geri = new Button { Content = "_Geri" };
        var ileri = new Button { IsDefault = true };
        var kapat = new Button { Content = "_Kapat", IsCancel = true };

        void Goster()
        {
            bool son = _adim == _adimlar.Length - 1;
            Title = $"Kısa tanıtım, {_adim + 1} / {_adimlar.Length}";
            yazi.Text = _adimlar[_adim];
            AutomationProperties.SetName(yazi, $"Adım {_adim + 1}");
            ileri.Content = son ? "_Bitir" : "_İleri";
            // Odaktaki düğme kapanırsa klavye odağı kaybolur; önce taşınır.
            if (_adim == 0 && geri.IsKeyboardFocused) ileri.Focus();
            geri.IsEnabled = _adim > 0;
        }
        void Git(int yon)
        {
            if (_adim + yon >= _adimlar.Length) { DialogResult = true; return; }
            _adim += yon;
            Goster();
            Haber.Soyle(yazi, $"{_adim + 1} / {_adimlar.Length}. {yazi.Text}");
        }
        ileri.Click += (_, _) => Git(1);
        geri.Click += (_, _) => Git(-1);
        Goster();
        Content = Dugmeli.Panel(yazi, geri, ileri, kapat);
        ContentRendered += (_, _) =>
        {
            ileri.Focus();
            // Ekran okuyucu önce pencereyi ve düğmeyi söyler; metin onların ardından gelir.
            var bekle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            bekle.Tick += (_, _) => { bekle.Stop(); if (IsVisible && _adim == 0) Haber.Soyle(yazi, yazi.Text); };
            bekle.Start();
        };
    }
}
