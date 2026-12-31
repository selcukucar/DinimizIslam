namespace IslamiBilgiler.Cekirdek;

/// <summary>Varsayılan kısayollarla kullanıcının seçtiklerini birleştirir. Kısayollar "Ctrl+Shift+F" biçimindedir.</summary>
public static class KisayolCozucu
{
    /// <param name="ozel">Komut adı ve seçilen kısayol; boş metin "kısayolu yok" demektir.</param>
    /// <returns>Her komutun geçerli kısayolları. Aynı tuş iki komuta verilmez; kullanıcının seçimi önceliklidir.</returns>
    public static Dictionary<string, string[]> Coz(IReadOnlyDictionary<string, string[]> varsayilan, IReadOnlyDictionary<string, string> ozel)
    {
        var alinan = new HashSet<string>();
        var sonuc = new Dictionary<string, string[]>();
        foreach (var ad in varsayilan.Keys)
            if (ozel.TryGetValue(ad, out var tus)) sonuc[ad] = tus.Length > 0 && alinan.Add(tus) ? [tus] : [];
        foreach (var (ad, tuslar) in varsayilan)
            if (!sonuc.ContainsKey(ad)) sonuc[ad] = tuslar.Where(alinan.Add).ToArray();
        return sonuc;
    }

    public static string? Kullanan(IReadOnlyDictionary<string, string[]> gecerli, string tus) =>
        gecerli.Where(g => g.Value.Contains(tus)).Select(g => g.Key).FirstOrDefault();
}
