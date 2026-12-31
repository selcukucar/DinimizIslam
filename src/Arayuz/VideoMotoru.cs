using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using IslamiBilgiler.Cekirdek;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace IslamiBilgiler.Arayuz;

/// <summary>
/// YouTube ve Vimeo videolarını kendi resmî oynatıcılarıyla çalar. Oynatıcı pencerede görünür ama klavye odağı almaz;
/// denetim uygulamanın kısayollarındadır. İlk video açılana kadar hiçbir şey yüklenmez.
/// </summary>
public sealed class VideoMotoru(Border alan, string klasor, Action<string> tarayicidaAc) : ISesMotoru
{
    // YouTube, adresi olmayan sayfalarda çalmayı reddeder; sayfa bu yerel adla uygulamanın içinden sunulur.
    private const string Adres = "https://dinimizislam-masaustu.local/";
    private WebView2? _web;
    private Task? _hazirlik;
    private Baglanti? _acik;
    private double _duzey, _konum, _toplam;

    public event Action? Bitti;
    public event Action<string, bool>? Hata;
    public bool Caliyor { get; private set; }
    public TimeSpan Toplam => TimeSpan.FromSeconds(_toplam);
    public TimeSpan Konum
    {
        get => TimeSpan.FromSeconds(_konum);
        set { _konum = value.TotalSeconds; Calistir($"git({Sayi(_konum)})"); }
    }
    public double Duzey { set { _duzey = value; Calistir($"duzey({Sayi(value)})"); } }

    public async void Ac(Baglanti b, TimeSpan baslangic)
    {
        (_acik, _konum, _toplam, Caliyor) = (b, baslangic.TotalSeconds, 0, true);
        alan.Visibility = Visibility.Visible;
        try
        {
            await (_hazirlik ??= Hazirla());
            if (_acik != b || Ayristirici.Video(new Uri(b.Adres)) is not { } v) return;
            Calistir($"ac('{v.Site}','{v.Kod}',{Sayi(_duzey)},{Sayi(_konum)})");
        }
        catch (Exception)
        {
            _hazirlik = null;
            if (_web is not null) { _web.Dispose(); _web = null; alan.Child = null; }
            if (_acik == b) TarayicidaAc();
        }
    }

    private async Task Hazirla()
    {
        _web = new WebView2 { Focusable = false };
        System.Windows.Input.KeyboardNavigation.SetIsTabStop(_web, false);
        alan.Child = _web;
        var secenek = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
        await _web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, Path.Combine(klasor, "video"), secenek));
        var c = _web.CoreWebView2;
        c.Settings.AreDevToolsEnabled = c.Settings.AreDefaultContextMenusEnabled = c.Settings.IsStatusBarEnabled = false;
        c.NewWindowRequested += (_, e) => { e.Handled = true; tarayicidaAc(e.Uri); };
        c.WebMessageReceived += (_, e) => { if (e.Source.StartsWith(Adres, StringComparison.Ordinal)) Mesaj(e.WebMessageAsJson); };
        c.ProcessFailed += (_, e) =>
        {
            // Ekran kartı gibi yardımcı süreçler kendiliğinden toparlanır; yalnızca oynatıcının kendisi çökerse yeniden kurulur.
            if (e.ProcessFailedKind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)) return;
            alan.Dispatcher.BeginInvoke(() =>
            {
                if (_web is null) return;
                _web.Dispose();
                (_web, _hazirlik, alan.Child) = (null, null, null);
                if (_acik is not null) TarayicidaAc();
            });
        };
        c.AddWebResourceRequestedFilter(Adres + "*", CoreWebView2WebResourceContext.All);
        c.WebResourceRequested += (_, e) => e.Response = c.Environment.CreateWebResourceResponse(
            new MemoryStream(Encoding.UTF8.GetBytes(Sayfa)), 200, "OK",
            "Content-Type: text/html; charset=utf-8\r\nReferrer-Policy: strict-origin-when-cross-origin");
        var yuklendi = new TaskCompletionSource<bool>();
        void Bitince(object? s, CoreWebView2NavigationCompletedEventArgs e) => yuklendi.TrySetResult(e.IsSuccess);
        c.NavigationCompleted += Bitince;
        c.Navigate(Adres);
        if (!await yuklendi.Task) throw new InvalidOperationException("Oynatıcı sayfası açılamadı.");
        c.NavigationCompleted -= Bitince;
    }

    private void Mesaj(string json)
    {
        if (_acik is null) return;
        var m = JsonDocument.Parse(json).RootElement;
        switch (m.GetProperty("tur").GetString())
        {
            case "konum":
                _konum = m.GetProperty("konum").GetDouble();
                _toplam = m.GetProperty("toplam").GetDouble();
                break;
            case "durum": Caliyor = m.GetProperty("caliyor").GetBoolean(); break;
            case "bitti": Caliyor = false; Bitti?.Invoke(); break;
            case "ag": Hata?.Invoke("Video açılamadı. İnternet bağlantınızı denetleyin.", false); break;
            case "hata": TarayicidaAc(); break;
        }
    }

    private void TarayicidaAc()
    {
        var adres = _acik!.Adres;
        Hata?.Invoke("Bu video uygulama içinde çalınamıyor, tarayıcıda açılıyor.", false);
        tarayicidaAc(adres);
    }

    public void Oynat() { Caliyor = true; Calistir("oynat()"); }
    public void Duraklat() { Caliyor = false; Calistir("duraklat()"); }

    public void Kapat()
    {
        if (_acik is null) return;
        (_acik, Caliyor) = (null, false);
        Calistir("kapat()");
        alan.Visibility = Visibility.Collapsed;
    }

    private void Calistir(string js)
    {
        if (_web?.CoreWebView2 is { } c && _hazirlik is { IsCompletedSuccessfully: true }) _ = c.ExecuteScriptAsync(js);
    }

    private static string Sayi(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);

    private const string Sayfa = """
        <!DOCTYPE html><html lang="tr"><head><meta charset="utf-8"><title>Video oynatıcı</title>
        <style>html,body,#yer,#yer>*{margin:0;width:100%;height:100%;border:0;background:#000}</style></head><body><div id="yer"></div><script>
        let yt=null,vm=null,sira=0,saat=0;
        const yolla=o=>chrome.webview.postMessage(o), sayi=x=>Number.isFinite(x)?x:0;
        const kitaplik={};
        const yukle=u=>kitaplik[u]??=new Promise((t,h)=>{const s=document.createElement('script');s.src=u;s.onload=t;s.onerror=()=>{delete kitaplik[u];h()};document.head.append(s)});
        function kapat(){sira++;clearInterval(saat);try{yt&&yt.destroy()}catch{}try{vm&&vm.destroy()}catch{}yt=vm=null;document.getElementById('yer').innerHTML=''}
        async function ac(site,kod,ses,bas){
          kapat();const ben=sira,gecerli=()=>ben===sira,g=o=>{if(gecerli())yolla(o)};
          const kap=document.createElement('div');document.getElementById('yer').append(kap);
          try{
            if(site==='youtube'){
              if(!window.YT||!YT.Player){const hazir=new Promise(t=>window.onYouTubeIframeAPIReady=t);await yukle('https://www.youtube.com/iframe_api');await hazir}
              if(!gecerli())return;
              const p=new YT.Player(kap,{host:'https://www.youtube-nocookie.com',videoId:kod,width:'100%',height:'100%',
                playerVars:{autoplay:1,rel:0,playsinline:1,start:Math.floor(bas),origin:location.origin},
                events:{onReady:()=>{if(!gecerli())return;yt=p;duzey(ses);p.playVideo();saat=setInterval(()=>g({tur:'konum',konum:sayi(p.getCurrentTime()),toplam:sayi(p.getDuration())}),250)},
                  onStateChange:e=>{if(e.data===0)g({tur:'bitti'});else if(e.data===1||e.data===2)g({tur:'durum',caliyor:e.data===1})},
                  onError:()=>g({tur:'hata'})}});
            }else{
              await yukle('https://player.vimeo.com/api/player.js');if(!gecerli())return;
              const p=new Vimeo.Player(kap,{id:+kod,autoplay:true});vm=p;
              p.on('timeupdate',d=>g({tur:'konum',konum:sayi(d.seconds),toplam:sayi(d.duration)}));
              p.on('play',()=>g({tur:'durum',caliyor:true}));p.on('pause',()=>g({tur:'durum',caliyor:false}));p.on('ended',()=>g({tur:'bitti'}));
              await p.ready();if(!gecerli())return;await p.setVolume(ses);if(bas>0)await p.setCurrentTime(bas);await p.play();
            }
          }catch(e){g({tur:site==='vimeo'&&window.Vimeo?'hata':'ag'})}
        }
        function oynat(){yt&&yt.playVideo();vm&&vm.play()}
        function duraklat(){yt&&yt.pauseVideo();vm&&vm.pause()}
        function git(s){yt&&yt.seekTo(s,true);vm&&vm.setCurrentTime(s)}
        function duzey(d){if(yt){d>0?yt.unMute():yt.mute();yt.setVolume(d*100)}vm&&vm.setVolume(d)}
        </script></body></html>
        """;
}
