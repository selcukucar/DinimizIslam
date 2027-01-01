using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace IslamiBilgiler.Arayuz;

public static class Haber
{
    /// <summary>Odağı değiştirmeden ekran okuyucuya söyletir.</summary>
    /// <param name="yalnizSon">Art arda gelen haberlerden yalnızca sonuncusu söylensin; ses düzeyi böyledir.</param>
    public static void Soyle(UIElement kaynak, string metin, bool yalnizSon = false)
    {
        // Önde başka bir penceremiz varsa haber oradan verilir; ekran okuyucular arkadaki pencereyi dinlemeyebilir.
        if (Application.Current?.Windows.OfType<Window>().FirstOrDefault(p => p.IsActive) is { } on && on != Window.GetWindow(kaynak)) kaynak = on;
        (UIElementAutomationPeer.FromElement(kaynak) ?? UIElementAutomationPeer.CreatePeerForElement(kaynak))
        ?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, yalnizSon ? AutomationNotificationProcessing.MostRecent : AutomationNotificationProcessing.All, metin, yalnizSon ? "ses" : "durum");
    }
}
