using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace DinimizIslam.Arayuz;

public static class Haber
{
    /// <summary>Odağı değiştirmeden ekran okuyucuya söyletir.</summary>
    public static void Soyle(UIElement kaynak, string metin) =>
        (UIElementAutomationPeer.FromElement(kaynak) ?? UIElementAutomationPeer.CreatePeerForElement(kaynak))
        ?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.All, metin, "durum");
}
