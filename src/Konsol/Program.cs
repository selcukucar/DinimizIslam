// Geliştirici aracı.  dizin <dosya>: konu ağacını siteden çıkarır.  sesler <dosya>: ses listelerini çıkarır.  yazi <no>: bir yazıyı gösterir.
using System.Diagnostics;
using IslamiBilgiler.Cekirdek;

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
    case ["denetle", var klasor, var parca, var toplam]:
        // Bütün yazıları indirir; açılamayanları ve metni de bağlantısı da olmayanları listeler.
        var hepsi = new DizinServisi("").Yukle();
        SesArsivi.Ekle(hepsi);
        EkBolum.Ekle(hepsi, DateOnly.FromDateTime(DateTime.Now));
        var nolar = hepsi.Konular.Values.SelectMany(k => k.Ogeler).Where(o => o.Tur == OgeTuru.Yazi).Select(o => o.Id).Distinct()
            .Order().Where((_, i) => i % int.Parse(toplam) == int.Parse(parca)).ToList();
        var depo = new YaziDeposu(site, klasor);
        Console.WriteLine(await depo.TumunuIndir(nolar, null, 100));
        foreach (int n in nolar)
            if (depo.Kayitli(n) is not { } k) Console.WriteLine($"ACILMADI {n}");
            else if (k.Metin.Length < 40) Console.WriteLine($"KISA {n} | {k.Baslik} | {k.Metin.ReplaceLineEndings(" ")} | {string.Join(", ", k.Baglantilar.Select(b => b.Tur + " " + b.Adres))}");
        Console.WriteLine("BITTI");
        return 0;
    default:
        Console.WriteLine("Kullanım: dizin <dosya> | sesler <dosya> | yazi <no> | denetle <klasör> <parça> <toplam>");
        return 2;
}
