using System.Security.Cryptography;
using System.Text;

namespace DinimizIslam.Cekirdek;

/// <summary>İndirilen MP3'ler. Her yazının sesleri kendi numarasını taşıyan klasördedir.</summary>
public sealed class SesDeposu(SiteIstemcisi istemci, string klasor)
{
    private string Klasor(int yaziId) => Path.Combine(klasor, yaziId.ToString());

    private string Dosya(int yaziId, Baglanti b) => Path.Combine(Klasor(yaziId),
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.Adres)))[..24] + ".mp3");

    public string? Yerel(int yaziId, Baglanti b) =>
        b.Tur == BaglantiTuru.Ses && Dosya(yaziId, b) is var d && File.Exists(d) ? d : null;

    /// <returns>Sitede bulunamadığı için atlanan ses sayısı. Bir ölü dosya, kitabın geri kalanını durdurmaz.</returns>
    public async Task<int> Indir(int yaziId, IReadOnlyList<Baglanti> sesler, IProgress<(int Sira, int Yuzde)>? ilerleme, CancellationToken iptal)
    {
        int atlanan = 0;
        for (int i = 0; i < sesler.Count; i++)
        {
            if (Yerel(yaziId, sesler[i]) is not null) continue;
            int sira = i + 1;
            try { await istemci.DosyaIndir(new Uri(sesler[i].Adres), Dosya(yaziId, sesler[i]), y => ilerleme?.Report((sira, y)), iptal); }
            catch (SayfaYokException) { atlanan++; }
        }
        return atlanan;
    }

    public List<int> Yazilar() => Klasorler().Where(k => k.Dizin.EnumerateFiles("*.mp3").Any())
        .OrderByDescending(k => k.Dizin.LastWriteTimeUtc).Select(k => k.Id).ToList();

    public (int Adet, long Boyut) Bilgi()
    {
        var l = Klasorler().SelectMany(k => k.Dizin.EnumerateFiles("*.mp3")).ToList();
        return (l.Count, l.Sum(f => f.Length));
    }

    /// <summary>Yalnızca bu uygulamanın indirdiği sesleri siler.</summary>
    /// <returns>Silinen ve kullanımda olduğu için silinemeyen ses sayısı.</returns>
    public (int Silinen, int Kalan) Sil(int? yaziId = null)
    {
        int silinen = 0, kalan = 0;
        foreach (var (id, d) in Klasorler().Where(k => yaziId is null || k.Id == yaziId).ToList())
        {
            foreach (var f in d.GetFiles("*.mp3"))
                try { f.Delete(); silinen++; }
                catch (Exception h) when (h is IOException or UnauthorizedAccessException) { kalan++; }
            try { d.Delete(false); } catch (Exception h) when (h is IOException or UnauthorizedAccessException) { }
        }
        return (silinen, kalan);
    }

    private IEnumerable<(int Id, DirectoryInfo Dizin)> Klasorler()
    {
        var k = new DirectoryInfo(klasor);
        if (!k.Exists) yield break;
        foreach (var d in k.EnumerateDirectories())
            if (int.TryParse(d.Name, out int id)) yield return (id, d);
    }
}
