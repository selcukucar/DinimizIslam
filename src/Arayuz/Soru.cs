using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace IslamiBilgiler.Arayuz;

/// <summary>
/// Onay ve bilgi penceresi. Windows'un ileti kutusunda bazı ekran okuyucular yalnızca düğmeyi okuyor;
/// burada metin açılınca duyuru olarak söylenir ve Shift+Tab ile yeniden okunabilir.
/// </summary>
public sealed class Soru : Window
{
    private Soru(Window? sahip, string metin, string evet, string? hayir, bool varsayilanEvet)
    {
        (Title, Width, SizeToContent, ResizeMode) = ("İslami Bilgiler", 480, SizeToContent.Height, ResizeMode.NoResize);
        (Owner, ShowInTaskbar, Topmost) = (sahip, sahip is null, sahip is null);
        WindowStartupLocation = sahip is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        var yazi = new TextBox { Text = metin, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new(0), MaxHeight = 400, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        AutomationProperties.SetName(yazi, "İleti");
        var tamam = new Button { Content = evet, IsDefault = varsayilanEvet, IsCancel = hayir is null };
        tamam.Click += (_, _) => DialogResult = true;
        var vazgec = hayir is null ? null : new Button { Content = hayir, IsCancel = true, IsDefault = !varsayilanEvet };
        Content = vazgec is null ? Dugmeli.Panel(yazi, tamam) : Dugmeli.Panel(yazi, tamam, vazgec);
        ContentRendered += (_, _) =>
        {
            if (sahip is null) OneGel();
            (varsayilanEvet || vazgec is null ? tamam : vazgec).Focus();
            // Ekran okuyucu önce pencereyi ve düğmeyi söyler; metin onların ardından gelir, araya girip kesilmez.
            var bekle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            bekle.Tick += (_, _) => { bekle.Stop(); if (IsVisible) Haber.Soyle(yazi, metin); };
            bekle.Start();
        };
    }

    /// <summary>Kaldırma, Ayarlar uygulamasından başlatılır; pencere onun arkasında kalmasın.</summary>
    private void OneGel()
    {
        Activate();
        if (GetForegroundWindow() == new WindowInteropHelper(this).Handle) return;
        WindowState = WindowState.Minimized;
        WindowState = WindowState.Normal;
        Activate();
    }

    public static bool Sor(Window? sahip, string metin, string evet = "_Evet", string hayir = "_Hayır", bool varsayilanEvet = false) =>
        new Soru(sahip, metin, evet, hayir, varsayilanEvet).ShowDialog() == true;

    public static void Bildir(Window? sahip, string metin) => new Soru(sahip, metin, "_Tamam", null, true).ShowDialog();

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
}
