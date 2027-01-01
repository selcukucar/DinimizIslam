using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using IslamiBilgiler.Cekirdek;

namespace IslamiBilgiler.Arayuz;

/// <summary>Bir komut için yeni kısayolu tuşlara basılarak alır.</summary>
public sealed class KisayolPenceresi : Window
{
    /// <summary>Seçilen kısayol; boş metin kısayolun kaldırıldığını gösterir.</summary>
    public string Secilen { get; private set; } = "";

    public KisayolPenceresi(RoutedUICommand komut, IReadOnlyDictionary<string, string[]> gecerli)
    {
        Title = $"Kısayolu değiştir: {Komutlar.Ad(komut)}";
        (Width, SizeToContent, ResizeMode, ShowInTaskbar) = (560, SizeToContent.Height, ResizeMode.NoResize, false);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var simdiki = Tus.Goster(gecerli[komut.Name]) is { Length: > 0 } s ? s : "yok";
        var aciklama = new TextBlock { Text = $"Şimdiki kısayol: {simdiki}. Yeni kısayolun tuşlarına basın, sonra Enter ile kaydedin.{(Komutlar.SesMi(komut) ? " Bu komuta tek başına bir harf ya da rakam da verebilirsiniz." : "")}", TextWrapping = TextWrapping.Wrap };
        var kutu = new TextBox { IsReadOnly = true, IsReadOnlyCaretVisible = true, Margin = new(0, 12, 0, 0), FontSize = 18 };
        AutomationProperties.SetName(kutu, "Yeni kısayol");
        AutomationProperties.SetHelpText(kutu, aciklama.Text);
        InputMethod.SetIsInputMethodEnabled(kutu, false);
        var durum = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 0), MinHeight = 40 };

        var kaydet = new Button { Content = "_Kaydet", IsDefault = true };
        var kaldir = new Button { Content = "Kı_sayolu kaldır", Margin = new(8, 0, 0, 0) };
        var vazgec = new Button { Content = "_Vazgeç", IsCancel = true, Margin = new(8, 0, 0, 0) };
        void Soyle(string m) { durum.Text = m; Haber.Soyle(durum, m); }

        kutu.PreviewKeyDown += (_, e) =>
        {
            var tus = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, _ => e.Key };
            var ek = Keyboard.Modifiers;
            // Bu tuşlar pencerede gezinmek içindir.
            if (tus is Key.Enter or Key.Escape or Key.Tab || (tus == Key.F4 && ek == ModifierKeys.Alt)) return;
            e.Handled = true;
            if (Tus.YalnizEk(tus)) return;
            var metin = Tus.Yaz(tus, ek);
            var sorun = Tus.Sorun(tus, ek, Komutlar.SesMi(komut));
            if (sorun is null && KisayolCozucu.Kullanan(gecerli, metin) is { } ad && ad != komut.Name)
                sorun = $"{Tus.Goster(metin)} şu anda “{Komutlar.Ad(Komutlar.Tumu.First(k => k.Name == ad))}” için kullanılıyor. Başka bir kısayol deneyin.";
            Secilen = sorun is null ? metin : "";
            kutu.Text = sorun is null ? Tus.Goster(metin) : "";
            Soyle(sorun ?? $"{kutu.Text} uygun.{(Tus.TekHarf(tus, ek) ? " Tek harf, bir ses açıkken yazı metninde ve çalan sesin listesinde çalışır." : "")} Kaydetmek için Enter.");
        };
        kaydet.Click += (_, _) =>
        {
            if (Secilen.Length == 0) { Soyle("Önce uygun bir kısayola basın."); kutu.Focus(); }
            else DialogResult = true;
        };
        kaldir.Click += (_, _) => { Secilen = ""; DialogResult = true; };

        var dugmeler = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 12, 0, 0) };
        foreach (var d in new[] { kaydet, kaldir, vazgec }) dugmeler.Children.Add(d);
        var panel = new StackPanel { Margin = new(16) };
        foreach (var u in new UIElement[] { aciklama, kutu, durum, dugmeler }) panel.Children.Add(u);
        Content = panel;
        FocusManager.SetFocusedElement(this, kutu);
    }
}
