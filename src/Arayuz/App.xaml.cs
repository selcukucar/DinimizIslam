using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DinimizIslam.Arayuz;

public partial class App : Application
{
    private static void Kaldir()
    {
        if (MessageBox.Show("Dinimiz İslam bu bilgisayardan kaldırılsın mı? Ayarlarınız, yer imleriniz ve indirdikleriniz silinmez.", "Dinimiz İslam",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            Kurulum.Varsayilan.Kaldir();
            MessageBox.Show("Dinimiz İslam kaldırıldı.", "Dinimiz İslam");
        }
        catch (Exception h) when (h is System.IO.IOException or UnauthorizedAccessException)
        { MessageBox.Show("Kaldırılamadı. Uygulama açıksa kapatıp yeniden deneyin.", "Dinimiz İslam"); }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = tr;
        // Bazı bilgisayarlarda ekran kartıyla çizimde pencere boş kalıyor; metin için yazılımla çizim yeterli.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        if (e.Args.Contains("--kaldir")) { StartupUri = null; Kaldir(); Shutdown(); return; }
        base.OnStartup(e);
    }
}
