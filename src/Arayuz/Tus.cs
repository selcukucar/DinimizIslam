using System.Runtime.InteropServices;
using System.Windows.Input;

namespace IslamiBilgiler.Arayuz;

/// <summary>
/// Tek harfli ses kısayolu ve Ctrl+Z. Windows'un kendi kısayol düzeni bunları kabul etmez ya da metin kutusuna ayırır;
/// bu nesne menüde görünmek içindir, tuşu ana pencere dinler.
/// </summary>
public sealed class SesHareketi(Key tus, ModifierKeys ek, string yazi) : KeyGesture(Key.None, ModifierKeys.None, yazi)
{
    public bool Uyar(Key k, ModifierKeys m) => k == tus && m == ek;
    public bool TekHarf => ek == ModifierKeys.None;
    public override bool Matches(object hedef, InputEventArgs e) => false;
}

/// <summary>Kısayolların yazılışı, okunuşu ve kullanılabilirliği.</summary>
public static class Tus
{
    public static string Yaz(Key tus, ModifierKeys ek) =>
        (ek.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (ek.HasFlag(ModifierKeys.Alt) ? "Alt+" : "")
        + (ek.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + tus;

    private static (Key Tus, ModifierKeys Ek)? Coz(string metin)
    {
        var p = metin.Split('+');
        if (!Enum.TryParse<Key>(p[^1], out var tus) || tus == Key.None) return null;
        var ek = ModifierKeys.None;
        foreach (var e in p[..^1])
            switch (e)
            {
                case "Ctrl": ek |= ModifierKeys.Control; break;
                case "Alt": ek |= ModifierKeys.Alt; break;
                case "Shift": ek |= ModifierKeys.Shift; break;
                default: return null;
            }
        return (tus, ek);
    }

    /// <summary>Tek başına harf ya da rakam; yalnız ses komutlarında kullanılabilir.</summary>
    public static bool TekHarf(Key k, ModifierKeys ek) => ek == ModifierKeys.None && (k is >= Key.A and <= Key.Z || k is >= Key.D0 and <= Key.D9);

    private static bool SesTusu(Key k, ModifierKeys ek) => TekHarf(k, ek) || k == Key.Z && ek == ModifierKeys.Control;

    /// <summary>Tanınmayan ya da kullanılamayan kısayol için boş döner.</summary>
    /// <param name="ses">Ses komutlarına tek harf de verilebilir; onları pencere kendisi dinler.</param>
    public static KeyGesture? Hareket(string metin, bool ses = false)
    {
        if (Coz(metin) is not { } t || Sorun(t.Tus, t.Ek, ses) is not null) return null;
        if (SesTusu(t.Tus, t.Ek)) return new SesHareketi(t.Tus, t.Ek, Goster(metin));
        try { return new KeyGesture(t.Tus, t.Ek, Goster(metin)); }
        catch (NotSupportedException) { return null; }
    }

    public static string Goster(string metin) => Coz(metin) is { } t
        ? metin[..(metin.LastIndexOf('+') + 1)] + TusAdi(t.Tus) : metin;

    /// <summary>Tek harfin yanında başka kısayol da varsa ikisini birlikte yazar: "B ya da Shift+F9".</summary>
    public static string Goster(string[] tuslar) => tuslar.Length == 0 ? "" : tuslar.Length > 1 && !tuslar[0].Contains('+')
        ? string.Join(" ya da ", tuslar.Select(Goster)) : Goster(tuslar[0]);

    private static string TusAdi(Key k) => k switch
    {
        >= Key.D0 and <= Key.D9 => ((int)(k - Key.D0)).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Sayısal " + (int)(k - Key.NumPad0),
        Key.Left => "Sol ok", Key.Right => "Sağ ok", Key.Up => "Yukarı ok", Key.Down => "Aşağı ok",
        Key.Home => "Home", Key.End => "End", Key.PageUp => "Page Up", Key.PageDown => "Page Down",
        Key.Add => "Artı", Key.Subtract => "Eksi", Key.Multiply => "Çarpı", Key.Divide => "Bölü",
        Key.OemComma => "Virgül", Key.OemPeriod => "Nokta",
        >= Key.Oem1 and <= Key.OemBackslash => KlavyedekiHarf(k),
        _ => k.ToString()
    };

    private static string KlavyedekiHarf(Key k)
    {
        char c = (char)(MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(k), 2) & 0x7FFF);
        return c switch { '\0' => k.ToString(), '-' => "Tire", '+' => "Artı", ',' => "Virgül", '.' => "Nokta", '*' => "Yıldız", '"' => "Tırnak", _ => c.ToString().ToUpper() };
    }

    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint kod, uint tur);

    /// <summary>Kısayol olamayacak tuşlar için nedenini söyler; uygunsa boş döner.</summary>
    public static string? Sorun(Key k, ModifierKeys ek, bool ses = false)
    {
        if (ses && SesTusu(k, ek)) return null;
        bool ctrl = ek.HasFlag(ModifierKeys.Control), alt = ek.HasFlag(ModifierKeys.Alt);
        bool islev = k is >= Key.F1 and <= Key.F24;
        bool gezinme = k is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown;

        if (ek.HasFlag(ModifierKeys.Windows)) return "Windows tuşu kullanılamaz.";
        if (k is Key.Enter or Key.Escape or Key.Tab or Key.Space or Key.Back or Key.Delete or Key.Insert or Key.CapsLock or Key.NumLock or Key.Scroll or Key.Apps or Key.PrintScreen or Key.Pause)
            return "Bu tuş uygulamada ya da ekran okuyucuda başka işe yarar.";
        if (k == Key.F10) return "F10 menüyü açar.";
        if (alt && k == Key.F4) return "Alt+F4 pencereyi kapatır.";
        if (ctrl && alt) return "Ctrl+Alt, klavyede AltGr ile aynıdır ve harf yazmak için gerekir.";
        if (gezinme) return alt ? null : "Yön tuşları metinde gezinmek için gerekir. Alt ile birlikte kullanabilirsiniz.";
        if (islev) return null;
        if (alt) return "Alt ile harfler menüleri açar.";
        if (!ctrl) return ses ? "Ses komutlarında tek başına A'dan Z'ye harfler ve rakamlar kullanılabilir. Öteki tuşlar Ctrl ile birlikte olmalıdır."
            : "Harf, rakam ve işaretler Ctrl ile birlikte kullanılmalıdır.";
        if ((k is Key.A or Key.C or Key.V or Key.X or Key.Y or Key.Z) && !ek.HasFlag(ModifierKeys.Shift)) return "Bu kısayol metin seçme ve kopyalama için gerekir.";
        return null;
    }

    public static bool YalnizEk(Key k) => k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System or Key.None or Key.DeadCharProcessed;
}
