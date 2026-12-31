using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace IslamiBilgiler.Arayuz;

/// <summary>Yazıdan seçilen bölümü başlığı ve kaynağıyla, paylaşmaya uygun açık renkli resme çevirir. Metin değiştirilmez.</summary>
public static class YaziResmi
{
    private const double En = 1080, Kenar = 60, Ara = 18;
    private const double EnCokBoy = 1920;
    private static readonly Typeface Duz = new("Segoe UI"),
        Kalin = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private static FormattedText Yaz(string metin, Typeface tur, double boyut, Brush renk) =>
        new(metin, CultureInfo.GetCultureInfo("tr-TR"), FlowDirection.LeftToRight, tur, boyut, renk, 1) { MaxTextWidth = En - 2 * Kenar, LineHeight = boyut * 1.45 };

    /// <summary>Metin telefon ekranı boyunda tek resme sığmıyorsa boş döner.</summary>
    public static BitmapSource? Yap(string baslik, string metin, string kaynak)
    {
        List<FormattedText> yazilar = [Yaz(baslik, Kalin, 42, Brushes.Black), .. metin
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p => Yaz(p, Duz, 32, Brushes.Black))];
        var alt = Yaz(kaynak, Duz, 22, Brushes.DimGray);
        double altYer = Kenar + yazilar.Sum(f => f.Height + Ara) + Ara;
        int boy = (int)Math.Ceiling(altYer + alt.Height + Kenar / 2);
        if (boy > EnCokBoy) return null;
        var v = new DrawingVisual();
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(Brushes.White, null, new Rect(0, 0, En, boy));
            double y = Kenar;
            foreach (var f in yazilar) { c.DrawText(f, new Point(Kenar, y)); y += f.Height + Ara; }
            c.DrawText(alt, new Point(Kenar, altYer));
        }
        var r = new RenderTargetBitmap((int)En, boy, 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        // Saydamlık bilgisi bazı programlarda resmi siyah gösterir.
        var b = new FormatConvertedBitmap(r, PixelFormats.Bgr24, null, 0);
        b.Freeze();
        return b;
    }

    public static void Kaydet(BitmapSource resim, string dosya)
    {
        var k = new PngBitmapEncoder();
        k.Frames.Add(BitmapFrame.Create(resim));
        using var f = File.Create(dosya);
        k.Save(f);
    }
}
