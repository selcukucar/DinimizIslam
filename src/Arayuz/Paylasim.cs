using System.Windows;
using System.Windows.Interop;
using Windows.ApplicationModel.DataTransfer;

namespace IslamiBilgiler.Arayuz;

/// <summary>Windows'un paylaşma penceresi. Nereye gönderileceğini orada kullanıcı seçer.</summary>
public sealed class Paylasim(Window pencere)
{
    private DataTransferManager? _yonetici;
    private string _baslik = "", _metin = "";

    public void Ac(string baslik, string metin)
    {
        (_baslik, _metin) = (baslik, metin);
        var no = new WindowInteropHelper(pencere).Handle;
        if (_yonetici is null)
        {
            _yonetici = DataTransferManagerInterop.GetForWindow(no);
            _yonetici.DataRequested += (_, e) =>
            {
                e.Request.Data.Properties.Title = _baslik;
                e.Request.Data.SetText(_metin);
            };
        }
        DataTransferManagerInterop.ShowShareUIForWindow(no);
    }
}
