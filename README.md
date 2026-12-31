# İslami Bilgiler

dinimizislam.com sitesindeki yazıları, sesleri ve videoları Windows'ta klavyeyle ve ekran okuyucuyla rahatça kullanmak için hazırlanmış masaüstü uygulaması.

Geliştiren: Selçuk Uçar

Bu, resmî bir uygulama değildir. dinimizislam.com ya da TGRT FM tarafından hazırlanmamış ve onaylanmamıştır. Yazılar dinimizislam.com sitesinden alınır ve değiştirilmeden gösterilir. Yazıların, seslerin ve videoların hakları kendi sahiplerine aittir.

## İndirme

1. [Son sürümün sayfasını](https://github.com/selcukucar/IslamiBilgiler/releases/latest) açın ve `IslamiBilgiler.exe` dosyasını indirin.
2. Dosyayı açın. Uygulama kurulmadan çalışır; isterseniz Dosya menüsünden "Bu bilgisayara kur"u seçin. Klasörü ve kısayolları siz seçersiniz; varsayılan yer `C:\Program Files\İslami Bilgiler` klasörüdür.

Uygulama dijital olarak imzalı olmadığından Windows ilk açılışta "Windows bilgisayarınızı korudu" uyarısı gösterebilir. Dosyayı bu sayfadan indirdiyseniz "Ek bilgi"yi, sonra "Yine de çalıştır"ı seçin.

Sonraki sürümler uygulamanın içinden kurulur: Yardım menüsünden "Güncellemeleri denetle"yi seçin.

64 bit Windows gerekir. Windows 11'de denenmiştir.

## Neler yapabilirsiniz?

- Konular ağacında gezinme, başlıklarda ve yazıların içinde arama
- Suallerin arasında tek tuşla gezinme ve yazının içinde bulma
- Sesleri ve videoları uygulamanın içinde, kaldığı yerden ya da art arda çalma
- Sesli kitaplar (Tam İlmihâl, İslâm Ahlâkı ve ötekiler), sesli dini konular, soru ve cevaplar
- 81 il için satır satır okunan imsakiye
- Kandiller, bayramlar ve öteki mübarek günler; sıradakine kaç gün kaldığı
- Her gün değişen Günün Sohbeti
- 2016'dan bugüne Huzura Doğru, İslam ve Toplum, Gönül Pınarı arşivi
- Yer imleri, notlar, sık kullanılanlar ve kendi listeleriniz
- Yazıları ve sesleri internetsiz kullanmak için indirme
- Değiştirilebilen kısayollar

Kullanım kılavuzu uygulamanın içindedir: F1. İlk açılışta beş adımlık kısa bir tanıtım önerilir.

## Sık sorulan sorular

### Uygulamayı kurmakla doğrudan çalıştırmak arasındaki fark nedir?

Uygulama iki durumda da aynıdır, bütün özellikleri çalışır. Kurunca şunlar eklenir:

- Uygulama kalıcı bir klasöre kopyalanır; indirdiğiniz dosyayı sonra silebilirsiniz.
- İsterseniz Başlat menüsüne ve masaüstüne kısayol konur.
- Windows'un "Yüklü uygulamalar" listesinde görünür ve oradan kaldırılabilir.

Kurmadan kullanmak için dosyayı açmanız yeterlidir. USB bellekten de çalışır. Yalnız ayarlarınız ve yer imleriniz bellekte değil, kullandığınız bilgisayarda kalır. Sonradan kurarsanız aynı bilgisayardaki ayarlarınız ve yer imleriniz korunur.

### Kurulu klasörde neden yalnız bir dosya var?

Eksik bir şey yoktur. Birçok program, parçalarını klasöre ayrı dosyalar olarak koyar. İslami Bilgiler'de konu listesi, kılavuz ve uygulamanın çalışması için gereken .NET tek dosyanın içindedir.

### Ayarlarım, yer imlerim ve indirdiğim yazılar nerede durur?

Kendi kullanıcı klasörünüzde: `%LocalAppData%\IslamiBilgiler`. Bu yüzden uygulama güncellenince ya da kaldırılınca silinmezler. Aynı bilgisayarda ayrı Windows hesabı kullanan herkesin ayarları da ayrıdır.

## Sorun bildirme

Uygulamanın Yardım menüsünden "Sorun bildir"i seçin ya da [buradan yazın](https://github.com/selcukucar/IslamiBilgiler/issues/new). Bildirimler herkese açıktır.

## Gizlilik

Okuma geçmişi, yer imleri, notlar ve listeler yalnızca bilgisayarınızda, `%LocalAppData%\IslamiBilgiler` klasöründe durur.

## Geliştiriciler için

.NET 10 SDK gerekir.

- `src/Cekirdek`: siteyi okuma, konu dizini, arama ve çevrimdışı kayıt
- `src/Arayuz`: WPF arayüzü
- `src/Konsol`: geliştirici aracı (`dizin <dosya>`, `sesler <dosya>`, `yazi <no>`, `denetle <klasör> <parça> <toplam>`)
- `src/Testler`: otomatik testler

Testler: `dotnet test src/Testler`

Çalıştırılabilir dosya:
`dotnet publish src/Arayuz -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o yayin`

Uygulamayla gelen konu dizinini yenileme:
`dotnet run --project src/Konsol -- dizin src/Cekirdek/Veri/dizin.json`

Ses listesini yenileme:
`dotnet run --project src/Konsol -- sesler src/Cekirdek/Veri/sesler.json`

Yeni sürüm: `src/Arayuz/IslamiBilgiler.Arayuz.csproj` içindeki sürümü artırın, `notlar/v<sürüm>.md` dosyasını yazın, sonra `v<sürüm>` etiketini gönderin. Gerisini GitHub yapar.
