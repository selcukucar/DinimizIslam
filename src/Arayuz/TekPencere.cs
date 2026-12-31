using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;

namespace IslamiBilgiler.Arayuz;

/// <summary>
/// Aynı veri klasörünü iki pencere birden kullanmasın: sonra kapanan, ötekinde eklenen yer imlerinin ve listelerin
/// üstüne yazardı. İkinci açılışta yeni pencere yerine açık olan öne gelir.
/// </summary>
public sealed class TekPencere : IDisposable
{
    private readonly EventWaitHandle _cagri;
    private RegisteredWaitHandle? _bekleyen;

    /// <summary>Bu klasörü kullanan ilk uygulama bu mu?</summary>
    public bool Ilk { get; }

    public TekPencere(string klasor)
    {
        var ad = Adi("IslamiBilgiler", klasor);
        // Adlı nesne, onu açan son süreç kapanınca Windows tarafından silinir; çökmeden sonra kilit kalmaz.
        _cagri = new EventWaitHandle(false, EventResetMode.AutoReset, ad, out bool ilk);
        Ilk = ilk;
    }

    /// <summary>Uygulamanın önceki adlı sürümü bu klasörle açık mı?</summary>
    public static bool EskisiAcik(string klasor)
    {
        if (!EventWaitHandle.TryOpenExisting(Adi("DinimizIslam", klasor), out var h)) return false;
        h.Dispose();
        return true;
    }

    private static string Adi(string uygulama, string klasor) =>
        $@"Local\{uygulama}-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(System.IO.Path.GetFullPath(klasor).ToUpperInvariant())))[..24];

    /// <summary>Uygulama yeniden açılmak istenince çağrılır; başka iş parçacığından gelir.</summary>
    public void Dinle(Action cagrilinca) =>
        _bekleyen = ThreadPool.RegisterWaitForSingleObject(_cagri, (_, _) => cagrilinca(), null, Timeout.Infinite, false);

    /// <summary>Verilen süreç kendi penceresini öne getirebilsin.</summary>
    public static void OneGecebilir(int surec) => AllowSetForegroundWindow(surec);

    public void OtekiniCagir()
    {
        AllowSetForegroundWindow(-1);
        _cagri.Set();
    }

    /// <summary>Açık olan, bilgisayardaki başka bir kopya mı? Örneğin eski sürüm açıkken yenisi başlatılmıştır.</summary>
    public static bool BaskaKopyaAcik()
    {
        using var ben = Process.GetCurrentProcess();
        foreach (var p in Process.GetProcessesByName(ben.ProcessName))
            using (p)
                try { if (p.Id != ben.Id && string.Equals(p.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) return false; }
                catch (Exception h) when (h is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        return true;
    }

    public void Dispose() { _bekleyen?.Unregister(null); _cagri.Dispose(); }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int surec);
}
