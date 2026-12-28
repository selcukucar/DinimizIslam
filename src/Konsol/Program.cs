// Geliştirici aracı.  dizin <dosya>: konu ağacını siteden çıkarır.  sesler <dosya>: ses listelerini çıkarır.  yazi <no>: bir yazıyı gösterir.
using System.Diagnostics;
using DinimizIslam.Cekirdek;

Console.OutputEncoding = System.Text.Encoding.UTF8;
using var site = new SiteIstemcisi();
switch (args)
{
    case ["dizin", var dosya]:
        var sure = Stopwatch.StartNew();
        var d = await DizinServisi.SitedenOlustur(site.SayfaAl, new Progress<int>(n => Console.WriteLine($"{n} konu")));
        new DizinServisi(dosya).Kaydet(d);
        Console.WriteLine($"{d.Kokler.Count} ana konu, {d.Konular.Count} konu, {d.YaziSayisi} yazı, {sure.Elapsed.TotalSeconds:F0} sn");
        return 0;
    case ["sesler", var dosya]:
        var a = await SesTarama.Tara(site);
        new DizinServisi(dosya).Kaydet(a);
        Console.WriteLine($"{a.Konular.Count} konu, {a.Konular.Values.SelectMany(k => k.Ogeler).Count(o => o.Ses)} ses");
        return 0;
    case ["yazi", var no]:
        var y = Ayristirici.Yazi(await site.SayfaAl($"detay.asp?Aid={no}"), int.Parse(no), no);
        Console.WriteLine($"{y.KonuYolu}\n{y.Baslik}\n\n{y.Metin}\n");
        foreach (var b in y.Baglantilar) Console.WriteLine($"[{b.Tur}] {b.Metin} -> {b.Adres}");
        return 0;
    default:
        Console.WriteLine("Kullanım: dizin <dosya> | sesler <dosya> | yazi <no>");
        return 2;
}
