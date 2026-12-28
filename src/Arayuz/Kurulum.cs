using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32;

namespace DinimizIslam.Arayuz;

/// <summary>
/// Uygulamayı yalnızca bu kullanıcı için kurar: dosyayı kendi klasörüne kopyalar, kısayolları ve Windows'un
/// "Yüklü uygulamalar" kaydını oluşturur. Yönetici izni gerekmez.
/// </summary>
public sealed class Kurulum(string programlar, string baslatMenusu, string masaustu, string kayitAnahtari)
{
    private const string Ad = "Dinimiz İslam";

    public static Kurulum Varsayilan { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "DinimizIslam"),
        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DinimizIslam");

    public string Hedef => Path.Combine(programlar, "DinimizIslam.exe");
    private string[] Kisayollar => [Path.Combine(baslatMenusu, Ad + ".lnk"), Path.Combine(masaustu, Ad + ".lnk")];

    public bool KuruluMu => File.Exists(Hedef);
    public bool KuruludanCalisiyor => string.Equals(Path.GetFullPath(Environment.ProcessPath!), Path.GetFullPath(Hedef), StringComparison.OrdinalIgnoreCase);

    public void Kur(string kaynak, string surum)
    {
        Directory.CreateDirectory(programlar);
        var gecici = Hedef + ".yeni";
        File.Copy(kaynak, gecici, true);
        try { File.Move(gecici, Hedef, true); }
        catch { File.Delete(gecici); throw; }
        foreach (var k in Kisayollar) KisayolYap(k, Hedef);
        using var a = Registry.CurrentUser.CreateSubKey(kayitAnahtari);
        a.SetValue("DisplayName", Ad);
        a.SetValue("DisplayVersion", surum);
        a.SetValue("Publisher", "Selçuk Uçar");
        a.SetValue("DisplayIcon", Hedef);
        a.SetValue("InstallLocation", programlar);
        a.SetValue("UninstallString", $"\"{Hedef}\" --kaldir");
        a.SetValue("NoModify", 1);
        a.SetValue("NoRepair", 1);
        a.SetValue("EstimatedSize", (int)(new FileInfo(Hedef).Length / 1024));
    }

    /// <summary>Kısayolları ve kaydı siler. Çalışan dosya kendini silemediği için o iş kapanıştan sonraya bırakılır.</summary>
    public void Kaldir()
    {
        if (Process.GetProcessesByName("DinimizIslam").Length > (KuruludanCalisiyor ? 1 : 0)) throw new IOException("Uygulama açık.");
        foreach (var k in Kisayollar) File.Delete(k);
        Registry.CurrentUser.DeleteSubKeyTree(kayitAnahtari, false);
        if (!KuruludanCalisiyor) { File.Delete(Hedef); KlasoruSil(); return; }
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        Process.Start(new ProcessStartInfo(cmd, $"/d /c \"ping -n 4 127.0.0.1 >nul & del /q \"{Hedef}\" & rd \"{programlar}\"\"")
        { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }

    // Yalnızca boşsa silinir; kullanıcının oraya koyduğu bir şey varsa kalır.
    private void KlasoruSil() { try { Directory.Delete(programlar, false); } catch (IOException) { } }

    private static void KisayolYap(string dosya, string hedef)
    {
        var b = (IShellLinkW)new ShellLink();
        b.SetPath(hedef);
        b.SetWorkingDirectory(Path.GetDirectoryName(hedef)!);
        b.SetDescription("dinimizislam.com yazılarını okur ve seslerini çalar");
        ((IPersistFile)b).Save(dosya, true);
        Marshal.FinalReleaseComObject(b);
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath(nint a, int b, nint c, uint d);
        void GetIDList(out nint a);
        void SetIDList(nint a);
        void GetDescription(nint a, int b);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetWorkingDirectory(nint a, int b);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetArguments(nint a, int b);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetHotkey(out short a);
        void SetHotkey(short a);
        void GetShowCmd(out int a);
        void SetShowCmd(int a);
        void GetIconLocation(nint a, int b, out int c);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string a, int b);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string a, uint b);
        void Resolve(nint a, uint b);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string a);
    }
}
