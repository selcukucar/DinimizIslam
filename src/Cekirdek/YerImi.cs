namespace IslamiBilgiler.Cekirdek;

/// <summary>Yazıda işaretlenen yer. Alıntı, yazı sitede değişirse yerin yeniden bulunmasını sağlar.</summary>
public sealed record YerImi(int YaziId, string Baslik, int Konum, string Alinti, string Not, DateTime Tarih)
{
    public const int AlintiBoyu = 80;

    public static YerImi Yap(int yaziId, string baslik, string metin, int konum, string not = "")
    {
        konum = Math.Clamp(konum, 0, metin.Length);
        // İmleç satır sonundaysa ya da kelimenin ortasındaysa kelimenin başına alınır.
        while (konum > 0 && (konum == metin.Length || metin[konum] == '\n') && metin[konum - 1] != '\n') konum--;
        while (konum > 0 && !char.IsWhiteSpace(metin[konum - 1])) konum--;
        int son = metin.IndexOf('\n', konum) is var n and >= 0 ? n : metin.Length;
        if (son - konum > AlintiBoyu) son = metin.LastIndexOf(' ', konum + AlintiBoyu) is var b && b > konum ? b : konum + AlintiBoyu;
        return new(yaziId, baslik, konum, metin[konum..son].Trim(), not.Trim(), DateTime.UtcNow);
    }

    /// <summary>Yer iminin bugünkü metindeki yeri.</summary>
    public int Yer(string metin)
    {
        if (Alinti.Length == 0 || (Konum <= metin.Length && metin.AsSpan(Konum).StartsWith(Alinti, StringComparison.Ordinal)))
            return Math.Clamp(Konum, 0, metin.Length);
        int enYakin = -1;
        for (int i = metin.IndexOf(Alinti, StringComparison.Ordinal); i >= 0; i = metin.IndexOf(Alinti, i + 1, StringComparison.Ordinal))
            if (enYakin < 0 || Math.Abs(i - Konum) < Math.Abs(enYakin - Konum)) enYakin = i;
        return enYakin >= 0 ? enYakin : Math.Clamp(Konum, 0, metin.Length);
    }
}
