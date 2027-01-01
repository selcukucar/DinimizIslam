using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace IslamiBilgiler.Arayuz;

/// <summary>Kullanım kılavuzu. Süslü ayraç içindeki komut adlarının yerine kullanıcının o anki kısayolu yazılır.</summary>
public static partial class Kilavuz
{
    private static readonly (string Baslik, string Metin)[] Ham =
    [
        ("Başlarken", """
            Bu kılavuz başlıklara ayrılmıştır. Ekran okuyucunuzun başlık tuşuyla, çoğunda H ile, bölümler arasında gezebilir ya da İçindekiler listesinden bir bölüme gidebilirsiniz.
            İslami Bilgiler, dinimizislam.com sitesindeki yazıları, sesli kitapları, sohbetleri ve imsakiyeyi Windows'ta rahatça kullanmanız için hazırlanmıştır. Bütünüyle klavyeyle kullanılabilir ve ekran okuyucularla uyumlu olacak şekilde tasarlanmıştır.
            Pencerede dört alan vardır: arama kutusu, konular ağacı, yazı listesi ve yazı metni.
            Uygulama açılınca konular ağacında başlarsınız.
            Beş adımlık kısa tanıtım ilk açılışta önerilir. Yardım menüsündeki “Kısa tanıtım” ile istediğiniz zaman açabilirsiniz.
            Bir yazıyı okumanın en kısa yolu: Yukarı ve aşağı okla bir konu seçin, Enter'a basıp yazı listesine geçin, yazıyı seçip yeniden Enter'a basın.
            Escape sizi bir adım geri götürür: metinden listeye, listeden konulara.
            Alanlar arasında {SonrakiBolum} ile ileri, {OncekiBolum} ile geri gidersiniz. Doğrudan gitmek için: konular {Konular}, yazı listesi {Yazilar}, yazı metni {Metin}.
            """),
        ("Konular ağacı", """
            Sağ ok konuyu genişletir ve içinde kaç alt konu ve yazı olduğunu söyler. Sol ok konuyu daraltır ya da üst konuya gider.
            Bir harfe basınca o harfle başlayan sonraki konuya gidersiniz.
            Enter, seçili konunun yazı listesine geçer.
            Listedeki “alt konu” satırında Enter'a basarsanız ağaçta o konuya gidersiniz. “Video” denen satırlar, örneğin Huzura Doğru sohbetleri, Enter'a basınca uygulamanın içinde çalar. “Tarayıcıda açılır” denen satırlar internet tarayıcınızda açılır.
            """),
        ("Yazı okuma", """
            Yazı açılınca imleç başlıkta durur. Ok tuşlarıyla satır satır, Ctrl ile sağ ve sol okla kelime kelime okuyabilirsiniz.
            Metni {Buyut} ile büyütür, {Kucult} ile küçültürsünüz. Konular ve yazı listesi de metinle birlikte büyür.
            Birçok yazı suallere ayrılmıştır. {SonrakiSual} sonraki suale, {OncekiSual} önceki suale gider ve suali söyler. Cevabı okumak için aşağı oka basın.
            {YazidaBul} açık yazının içinde kelime bulur. {SonrakiEslesme} kelimenin geçtiği sonraki yere, {OncekiEslesme} önceki yere gider.
            {Geri} önceki yazıya, kaldığınız yere döndürür.
            {Baglantilar} yazıdaki bağlantıları, sesleri ve videoları listeler. Birini seçip Enter'a basın.
            {Kopyala} yazının tamamını kaynak adresiyle birlikte kopyalar. {Tarayici} yazıyı sitede açar.
            """),
        ("Sağ tık menüsü, kopyalama ve resim", """
            Yazı metnindeyken sağ tıklayın ya da Shift+F10'a veya klavyenizdeki Uygulama tuşuna basın. O yazıda yapabilecekleriniz listelenir.
            Bir bölüm seçmek için Shift'i basılı tutup ok tuşlarını kullanın. Seçim varsa menü, seçili metinle ilgili seçenekleri de gösterir.
            {ParagrafKopyala} imlecin bulunduğu paragrafı, {AdresKopyala} yazının internet adresini kopyalar.
            {ResimKopyala} seçtiğiniz bölümü başlığı ve kaynağıyla tek bir resme çevirip kopyalar; mesajlaşma programına Ctrl+V ile yapıştırabilirsiniz. {ResimKaydet} aynı resmi dosyaya kaydeder.
            Resim bir iki paragraflık alıntılar içindir. Seçtiğiniz bölüm tek resme sığmazsa söylenir. Yazının tamamı için paylaşmayı ya da metin dosyasını kullanın.
            {MetinKaydet} yazıyı metin dosyası olarak kaydeder.
            {SeciliAra} seçtiğiniz kelimeyi yazı başlıklarında arar.
            {Paylas} Windows'un paylaşma penceresini açar. Oradan yazıyı ya da seçtiğiniz bölümü e-postayla veya başka bir uygulamayla gönderirsiniz.
            Yazı listesinde ve konular ağacında da sağ tık menüsü vardır. Listede yazıyı açmadan sık kullanılanlara ekleyebilir, indirebilir, adresini kopyalayabilir ya da paylaşabilirsiniz.
            Konular ağacındaki menüden bir konunun bütün yazılarını, alt konularıyla birlikte indirebilirsiniz. İndirme sürerken aynı menüde durdurma seçeneği bulunur.
            """),
        ("Arama", """
            {Ara} başlıklarda arar. Kelimeyi yazıp Enter'a basın; sonuçlar yazı listesinde görünür.
            {IcerikAra} yazıların içinde arar. Sonuçtan açtığınız yazıda imleç, kelimenin geçtiği yere gider.
            {SonrakiEslesme} kelimenin yazıda geçtiği sonraki yere, {OncekiEslesme} önceki yere götürür ve o cümleyi söyler.
            Büyük ve küçük harf, şapka ve Türkçe harf farkı önemsenmez: “zekat” yazınca “zekât” da bulunur.
            Birden çok kelime yazarsanız hepsinin geçtiği yazılar gelir.
            Yazıların içinde arama yalnızca bilgisayarınıza kayıtlı yazılarda çalışır. Hepsinde aramak için “İnternetsiz okuma” bölümüne bakın.
            """),
        ("Sesler ve videolar", """
            Yazıda ses varsa açılınca “Ses mevcut” denir. Boşluk tuşu sesi başlatır; yeniden basınca duraklatır, bir daha basınca sürdürür.
            Boşluk konularda ve yazı listesinde de çalmakta olan sesi duraklatır ve sürdürür. {Oynat} aynı işi uygulamanın her yerinde, örneğin arama kutusunda ve Ayarlar penceresinde de yapar. Ana penceredeyken açık yazının kendi sesi varsa çalmakta olanın yerine onu başlatır.
            {SesDurdur} sesi bütünüyle durdurur.
            Çalan sesin listesinde ve yazısında sağ ok ileri, sol ok geri sarar. Başka yerlerde bunun için {SesIleri} ileri, {SesGeri} geri sarar. Sarma süresini Ayarlar'dan değiştirebilirsiniz.
            Yazıda birden çok ses varsa {SesSonraki} sonraki, {SesOnceki} önceki bölüme geçer. {SesIlk} ilk, {SesSon} son bölüme gider.
            {SesSure} geçen ve kalan süreyi söyler; örneğin “Geçen 14 saniye, kalan 7 dakika 44 saniye.” {SesBilgi} sesin adını, süresini ve açık olan seçenekleri söyler.
            {Karisik} karışık çalmayı açar, yeniden basınca kapatır. Karışıkta bölümler rastgele sırayla, her biri bir kez çalar.
            {Tekrarla} tekrarlamayı açar, yeniden basınca kapatır. Açıkken liste bitince baştan başlar; tek bir ses çalıyorsa o ses yeniden çalar. Karışık çalma ve tekrarlama uygulama kapanınca kapanır.
            Aynı yerlerde yukarı ok sesi açar, aşağı ok kısar. Başka yerlerde {SesAc} açar, {SesKis} kısar. Ekran okuyucunuzun sesi değişmez.
            {ArtArda} sesleri art arda çalar. Konular ağacındayken konunun ve alt konularının bütün seslerini, yazı listesindeyken seçili satırdan sonrakileri sırayla çalar. Sesi olmayan yazılar atlanır.
            Art arda çalarken {SesSonraki} yazının son bölümünden sıradaki yazıya geçer. {SesDurdur} hepsini bitirir. Hangi yazılarda ses olduğu tek tek bakılarak bulunur; sesi az olan konularda ilk ses biraz bekletebilir.
            Yarıda bıraktığınız ses, uygulamayı kapatsanız bile sonraki sefer kaldığı yerden sürer. Çok bölümlü yazılarda en son dinlediğiniz bölüm açılır. {SesBasa} sesi baştan başlatır.
            {Uyku} uyku zamanlayıcısını açar. Süreyi ya da “Bu bölüm bitince”yi seçip Enter'a basın. Süre dolunca ses sessizce duraklar. {SesBilgi} kalan süreyi de söyler.
            YouTube ve Vimeo videoları da aynı tuşlarla uygulamanın içinde çalar. Uygulama içinde çalınmasına izin verilmeyen videolar tarayıcıda açılır.
            Başka bir programa geçtiğinizde uygulamanın kısayolları çalışmaz, çünkü tuşlar o programa gider. O zaman klavyenizdeki ya da kulaklığınızdaki oynat, duraklat, sonraki ve önceki tuşlarını kullanın; uygulama arka plandayken de sesleri yönetirler.
            Sitede dosyası bulunmayan bir bölüme gelinirse söylenir ve sonraki bölüme geçilir.
            Videolar ve indirmediğiniz sesler için internet gerekir.
            """),
        ("Ses kısayolları nerede çalışır", """
            Tek harfli ses kısayolları, bir ses açıkken iki yerde çalışır: yazı metninde ve çalan sesin bulunduğu listede. Ses duraklatılmışken de çalışırlar.
            Konular ağacında ve başka listelerde harfler her zamanki gibi o harfle başlayan satıra gider. Arama kutusunda da yazı yazar.
            Ctrl'li kısayollar ve F7, F8 gibi işlev tuşları ana pencerenin her yerinde çalışır. Oynatma, durdurma, sarma, bölüm değiştirme ve ses düzeyi için olanlar Ayarlar gibi öteki pencerelerimizde de geçerlidir. Aynı komutlar Ses menüsünde de bulunur.
            Bütün bu kısayolları Ayarlar'ın Kısayollar sekmesinden değiştirebilir ya da kaldırabilirsiniz.
            """),
        ("Ses çalarken ok tuşları", """
            Çalan sesin bulunduğu listede ya da çalan yazının metnindeyken ok tuşları sesi yönetir.
            Yukarı ok sesi açar, aşağı ok kısar. Sağ ok ileri, sol ok geri sarar.
            {SesGeri}, {SesIleri}, {SesKis} ve {SesAc} de aynı işleri yapar. İkisini birden öğrenmeniz gerekmez: çalan sesin yanındayken okları, konular ağacı ya da arama kutusu gibi başka bir yerdeyken bu tuşları kullanın.
            Konular ağacında, başka bir listede ya da başka bir yazıda oklar her zamanki gibi gezinir; ses çalmaya devam eder. Örneğin listeden Shift+Tab ile konular ağacına geçip başka konulara bakabilirsiniz.
            Çalan sesin listesinde oklarla gezinmek için boşluk tuşuyla sesi duraklatın. Sesi sürdürünce oklar yine sesi yönetir.
            Okların ses çalarken orada da gezinmesini isterseniz {OkTuslari} okları bütünüyle gezinmeye ayırır. Aynı tuş eski hâline döndürür. Bu seçenek Ayarlar'ın Ses sekmesinde de vardır.
            Oklar gezinmeye ayrılmışken de {SesKis} kısar, {SesAc} açar, {SesGeri} geri, {SesIleri} ileri sarar.
            """),
        ("Sesli kitaplar ve sesli yayınlar", """
            {SesliYayinlar} konular ağacındaki Sesli Yayınlar konusuna gider.
            Sesli kitaplar bölümünde Tam İlmihâl, Mektûbât Tercemesi, İslâm Ahlâkı, Herkese Lâzım Olan Îmân, Namâz Kitâbı ve Hakîkat Kitâbevi'nin öteki Türkçe kitapları vardır.
            Bir kitabı seçip Enter'a basın; bölümleri listelenir. Bölümde Enter'a basınca çalmaya başlar ve bitince sonraki bölüme geçer. {SesSonraki} sonraki, {SesOnceki} önceki bölüme gider.
            Bölüm değişince listedeki seçim de çalan bölüme geçer ve satır “çalıyor” diye okunur. Siz listede başka bir satıra geçtiyseniz yeriniz değişmez.
            Kitaba sonra döndüğünüzde kaldığınız bölüm kendiliğinden seçilir. Yarıda bıraktığınız bölümler “3 dakika 20 saniyede kaldınız” gibi, yeni başlayıp bıraktığınız bölüm “son dinlediğiniz” diye okunur. Kitabın üzerindeyken {ArtArda} de kaldığınız yerden sürdürür.
            Sesli dini konular, soru ve cevaplar bölümünde iman, namaz, oruç, zekât, aile gibi konulara ayrılmış 3.700’den çok ses vardır.
            Ayrıca Sevgili Peygamberim, Evliyalar, Eshab-ı Kiram, Tarih ve Çocuk serileri, ilahiler ve sesli şiirler bulunur.
            Bir bölümü adıyla bulmak için {Ara} ile arayın; sonuçlarda “ses” diye okunur.
            Kitabı internetsiz dinlemek için konular ağacında kitabın üzerindeyken {SesIndir} ya da sağ tık menüsünü kullanın. Nereye ineceğini siz seçersiniz. Büyük kitapların inmesi uzun sürer.
            """),
        ("İmsakiye", """
            {Imsakiye} imsakiyeyi açar. İlk seferde şehir listesi gelir; şehrin ilk harfine basarak ilerleyip Enter'a basın. Sonraki açılışlarda doğrudan son seçtiğiniz şehir gelir.
            Her satır ramazanın bir günüdür. Yukarı ve aşağı okla gezerken günün tarihi ve bütün vakitleri okunur. Ramazandaysanız bugünün satırı seçili gelir.
            Sağ ve sol ok o günün vakitlerini tek tek söyler: imsak, sabah, güneş, öğle, ikindi, akşam (iftar), yatsı.
            Günlerin altında Kadir Gecesi, bayram namazı vakti ve sitenin notu bulunur.
            Escape şehir listesine döner. Sağ tık menüsüyle günü ya da bütün imsakiyeyi kopyalayabilir, dosyaya kaydedebilir veya paylaşabilirsiniz.
            Sitede hangi yılın imsakiyesi varsa o gösterilir ve yılı söylenir. Bir kez açtığınız imsakiye internet yokken de açılır.
            """),
        ("Dini günler", """
            {DiniGunler} kandilleri, bayramları ve öteki mübarek günleri tarih sırasıyla listeler. Bu yıl ile, sitede yayımlandıysa gelecek yıl birlikte gelir.
            Sıradaki gün seçili açılır. Her satırda günün adı, tarihi, kaç gün kaldığı ve hicri tarihi okunur. Geçmiş günler yukarı oktadır.
            Enter o günü anlatan yazıyı açar, Escape listeye döner.
            Bir kez açtığınız liste internet yokken de açılır.
            """),
        ("Günün Sohbeti ve site hakkında", """
            Konular ağacının sonundadır; ağaçta End tuşuyla gidebilirsiniz.
            Günün Sohbeti, sitenin her gün değiştirdiği kısa yazıdır. Açtığınız sohbetler kayıtlı kalır, sonraki günlerde Geçmiş listesinden yeniden okuyabilirsiniz.
            Kaynak eserler ve yazarları, sitedeki yazılarda adı geçen kitapları ve âlimleri harf harf tanıtır.
            Tarayıcıda açılan bölümlerde zekât, iskat ve feraiz hesaplamaları, dünya şehirlerinin namaz vakitleri, canlı radyo ve ansiklopediler vardır. Bunlar uygulamanın dışında, tarayıcınızda açılır.
            """),
        ("Videolar", """
            {Videolar} konular ağacındaki Videolar konusuna gider.
            Altında üç sohbet programı vardır: Huzura Doğru, İslam ve Toplum, Gönül Pınarı. Ayrıca evliya filmleri ile sure ve dua videoları bulunur.
            Her programda önce sitenin konu adı verdiği seçme sohbetler, sonra yıllar gelir. Sağ okla yılı, sonra ayı açın; ayda Enter'a basıp günü seçin, yeniden Enter'a basın.
            Yayın arşivi 2016'dan düne kadardır; en yeni gün en üsttedir. Arşivde bölümler tarihle durur, konu adları yoktur. O gün yayın yoksa söylenir.
            Konu adıyla bulmak için {Ara} ile arayın; seçme sohbetler sonuçlarda “video” diye okunur.
            Oynatma tuşları seslerinkiyle aynıdır: boşluk ya da {Oynat} duraklatır ve sürdürür, {SesDurdur} kapatır.
            """),
        ("Sesleri indirme", """
            {SesIndir} açık yazının bütün seslerini indirir. Ses listesindeyken seçili sesi, ağaçta kitabın üzerindeyken bütün kitabı indirir. İndirme sürerken yeniden basarsanız durur; inen bölümler kalır.
            İndirmeden önce yer sorulur. Tek ses için Windows'un kaydetme penceresi açılır; isterseniz dosyanın adını da değiştirirsiniz. Birden çok ses için klasör seçersiniz; seçtiğiniz yerde kitabın ya da yazının adıyla bir klasör açılır. Pencere sonraki seferde en son seçtiğiniz yerden başlar. Klasör penceresinde açık olan yeri seçmek için Tab ile “Klasör Seç” düğmesine gelip Enter'a basın.
            Dosyalar sıralı ve anlaşılır adlarla MP3 olarak iner. USB belleğe ya da telefona da indirebilir veya kopyalayabilirsiniz.
            Yarım kalan kitabı sürdürmek için aynı yeri seçin; inmiş bölümler atlanır. İndirme sürerken uygulamayı kapatmak isterseniz önce sorulur.
            Başka bir yere yeniden indirirseniz inmiş sesler internetten değil bilgisayarınızdan kopyalanır.
            Dosyayı taşır ya da adını değiştirirseniz uygulama onu bulamaz ve sesi yine internetten çalar.
            İndirilen sesler uygulamada internetsiz çalar. Çalmak için aynı tuşu kullanırsınız: {Oynat}.
            {IndirilenSesler} sesi indirilmiş yazıları ve kitapları listeler. Bu listede Delete, seçilenin ses dosyalarını indirdiğiniz klasörden siler; önce onayınız sorulur. Sağ tık menüsündeki “Bulunduğu klasörü aç” dosyaları gösterir.
            YouTube ve Vimeo videoları indirilemez.
            """),
        ("Yer imleri ve notlar", """
            Yazıda istediğiniz yerde {YerImiEkle} ile yer imi ekleyin. İsterseniz not yazın, sonra Enter'a basın. Not yazmak zorunlu değildir.
            Aynı satırda yeniden {YerImiEkle} derseniz notu değiştirebilir ya da yer imini silebilirsiniz.
            {SonrakiYerImi} yazıdaki sonraki yer imine, {OncekiYerImi} önceki yer imine gider; notunuzu ve o yerdeki metni söyler.
            {YerImleri} bütün yer imlerinizi listeler. Enter yazıyı o yerden açar, Delete yer imini siler.
            """),
        ("Yeni yazılar ve günün yazısı", """
            {YeniYazilar} sitenin son güncellediği yazıları listeler. Liste zamanla birikir.
            Uygulama açılırken siteye bakar ve daha önce görmediği bir yazı varsa haber verir. İstemezseniz Ayarlar'dan kapatabilirsiniz.
            {GununYazisi} günün yazısını açar. Uygulama her gün okumadığınız bir yazıyı rastgele seçer. Açılışta adının söylenmesini isterseniz Ayarlar'daki Bildirimler sekmesinden açın.
            """),
        ("Sık kullanılanlar ve son okunanlar", """
            {SikDegistir} açık yazıyı sık kullanılanlara ekler; yazı zaten oradaysa çıkarır.
            {SikListe} sık kullanılanları, {Gecmis} son okuduğunuz yazıları listeler. Son okunanlardan açtığınız yazı kaldığınız yerden başlar.
            Bu listelerde Delete, seçili yazıyı listeden çıkarır.
            {Devam} uygulamayı yeniden açtığınızda son yazıya, kaldığınız yerden devam eder. Bunun kendiliğinden olmasını isterseniz Ayarlar'da “Açılışta kaldığım yazıdan devam et” kutusunu işaretleyin.
            """),
        ("Kendi listeleriniz", """
            Yazıları “Namaz” ya da “Ramazan” gibi kendi verdiğiniz adlarla listelere ayırabilirsiniz. Bir yazı birden çok listede bulunabilir.
            {ListeyeEkle} açık yazıyı, yazı listesindeyken de seçili yazıyı bir listeye ekler. Açılan pencereden listeyi seçin ya da “Yeni liste oluştur”a basın. Yazı o listede zaten varsa çıkarılır.
            {Listelerim} listelerinizi gösterir. Enter listeyi açar, Escape listelerinize geri döner.
            Listelerinizdeyken Delete seçili listeyi siler; önce onayınız sorulur. Listenin içindeyken Delete seçili yazıyı listeden çıkarır. Adını değiştirmek için sağ tık menüsünü kullanın.
            """),
        ("İnternetsiz okuma", """
            Bir kez açtığınız yazı bilgisayarınıza kaydedilir ve internet yokken de okunur.
            Bütün yazıları kaydetmek için Dosya menüsünden “Bütün yazıları indir”i seçin. Yalnızca bir konuyu kaydetmek için konunun sağ tık menüsünü kullanın. Siteyi yormamak için yavaş iner; yarım saatten uzun sürebilir. Bu sırada uygulamayı kullanabilirsiniz.
            Aynı yerdeki “İndirmeyi durdur” ile ara verebilirsiniz. Yeniden başlattığınızda kaldığı yerden sürer.
            Siteye yeni eklenen yazıları listede görmek için {Yenile} ile konu listesini yenileyin. Bu bir iki dakika sürer.
            """),
        ("Ayarlar", """
            {Ayarlar} ayarlar penceresini açar. Pencerede beş sekme vardır; sekme adındayken sağ ve sol okla, pencerenin her yerinde Ctrl+Tab ile gezebilirsiniz.
            Genel: tema, yazı boyutu ve açılışta devam etme.
            Bildirimler: hangi bilgilerin kendiliğinden söyleneceği. Sonraki bölümde anlatılır.
            Ses: sarma süresi, ses düzeyi, bölüm bitince ne olacağı, kaldığı yerden sürdürme ve ses çalarken ok tuşları.
            Kısayollar: bütün kısayolların listesi ve değiştirilmesi.
            Veriler: kayıtlı yazılar, indirilen sesler, okuma geçmişi, yedekleme ve geri yükleme.
            Değişiklikler Kaydet düğmesine basınca geçerli olur. Yalnızca Veriler sekmesindeki işlemler hemen yapılır.
            """),
        ("Bildirimler", """
            Ayarlar penceresindeki Bildirimler sekmesinde uygulamanın kendiliğinden söylediği her bilgi için bir kutu vardır. Kutular Tab ile gezilir, boşlukla işaretlenir. İşareti kaldırdığınız bilgi söylenmez, yalnız durum çubuğunda yazar.
            Konular ve yazılar: yazıda ses, bağlantı, birden çok sual ve yer imi olduğu; konu genişletilince alt konu ve yazı sayısı; aramada sonuç sayısı; imsakiye ve dini günlerde hangi günün seçili olduğu.
            Ses dinlerken: yeni başlayan bölümün adı; sesin duraklatıldığı, sürdürüldüğü ve durdurulduğu; sesin bittiği; ses düzeyi ve sarınca gelinen yer.
            Genel bildirimler: günün yazısının adı, uzun süren işlerde ilerleme, indirmenin bittiği, duyuruların sonundaki kısayol ipuçları ve kısayolun neden çalışmadığı.
            Hatalar ve {SesSure} gibi sizin sorduğunuz bilgiler her zaman söylenir.
            Yeni yazıların ve yeni sürümün haber verilmesi Genel sekmesindedir; oradan kapatırsanız uygulama bunlara açılışta hiç bakmaz.
            """),
        ("Kısayolları değiştirme", """
            Ayarlar penceresinde Kısayollar sekmesine gidin. Listeden komutu seçip Enter'a basın.
            Açılan pencerede istediğiniz tuşlara birlikte basın. Kısayol uygunsa söylenir; Enter ile kaydedin.
            Kısayol başka bir komutta kullanılıyorsa ya da uygulama için gerekliyse nedeni söylenir. O zaman başka tuşlar deneyin.
            Harf ve rakamlar Ctrl ile birlikte kullanılmalıdır. Yalnız Ses grubundaki komutlara tek başına harf ya da rakam da verebilirsiniz. F1, F2 gibi işlev tuşları tek başına da olur.
            “Kısayolu kaldır” o komutu kısayolsuz bırakır; komut menüde kalır.
            “Seçileni varsayılana döndür” ve “Tümünü varsayılana döndür” ilk kısayolları geri getirir.
            Son olarak ayarlar penceresinde Kaydet'e basın. Menüler ve bu kılavuz yeni kısayollarınızı gösterir.
            Kısayol o anda işe yaramıyorsa nedeni söylenir; örneğin “Çalan ses yok.”
            Bastığınız tuşlar uygulamaya ulaşmıyorsa, ekran okuyucunuz ya da başka bir program aynı kısayolu kullanıyor olabilir.
            """),
        ("Yedekleme", """
            Ayarlar penceresinin Veriler sekmesindeki “Yedekle” düğmesi ayarlarınızı, kısayollarınızı, sık kullanılanlarınızı, listelerinizi, yer imlerinizi, notlarınızı ve okuma geçmişinizi bir dosyaya kaydeder.
            Bilgisayar değiştirdiğinizde bu dosyayı “Geri yükle” ile seçin.
            İndirilmiş yazılar ve sesler yedeğe girmez; yeniden indirilebilir.
            """),
        ("Bilgisayara kurma ve kaldırma", """
            Uygulama kurulmadan da çalışır. Kurmak isterseniz Dosya menüsünden “Bu bilgisayara kur”u seçin. Açılan pencerede Tab ile gezerek şunları seçersiniz: kurulacak klasör, masaüstü kısayolu, Başlat menüsü kısayolu ve kurulum bitince uygulamanın açılması.
            Klasör önce C:\Program Files içindedir. Değiştirmek için adresi yazın ya da Gözat'ı kullanın. Program Files için Windows yönetici izni sorar ve uygulama bilgisayardaki bütün kullanıcılara kurulur. Belgeler gibi kendi klasörlerinizde izin sorulmaz; yalnız size kurulur.
            Yeni bir sürüm aldığınızda önce açık uygulamayı kapatın, yeni dosyayı açın ve yine “Bu bilgisayara kur”u seçin. Ayarlarınız ve yer imleriniz değişmez.
            Kaldırmak için Windows Ayarları'nda Uygulamalar, Yüklü uygulamalar bölümünden İslami Bilgiler'i bulup Kaldır'ı seçin; uygulamanın kendi onay penceresi açılır. Ayarlarınız ve indirdikleriniz silinmez.
            """),
        ("Güncellemeler", """
            Uygulama açılırken yeni bir sürüm çıkıp çıkmadığına bakar ve çıktıysa haber verir. İstemezseniz Ayarlar'daki Genel sekmesinden kapatabilirsiniz.
            Yardım menüsündeki “Güncellemeleri denetle” hemen bakar. Yeni sürüm varsa “İndir” düğmesiyle uygulamanın içinde indirilir; bu sırada okumayı ve dinlemeyi sürdürebilirsiniz.
            İnince kurulsun mu diye sorulur. “Kur” derseniz uygulama kapanır, yenilenir ve kendiliğinden açılır. Program Files klasörüne kurduysanız Windows yönetici izni ister. “Sonra” derseniz dosya saklanır ve yeniden indirilmez.
            İndirmeyi durdurmak için “Güncellemeleri denetle”yi yeniden seçin. Uygulama siz onaylamadan bir şey indirmez ve kurmaz.
            """),
        ("Gizlilik", """
            Okuma geçmişiniz, yer imleriniz, notlarınız, sık kullanılanlarınız ve ayarlarınız yalnızca bu bilgisayarda durur, hiçbir yere gönderilmez.
            Uygulama açılışta yeni yazılara bakmak için dinimizislam.com sitesine, yeni sürüme bakmak için GitHub'a bağlanır. İkisini de Ayarlar'dan kapatabilirsiniz. Bir videoyu oynattığınızda YouTube'a, Vimeo'ya ya da TGRT FM'in yayın arşivine, sesli kitap dinlediğinizde Hakîkat Kitâbevi'nin sitesine de bağlanılır.
            Bu, site sahipleri tarafından hazırlanmış ya da onaylanmış resmî bir uygulama değildir.
            """),
        ("Sorun giderme", """
            “Siteye ulaşılamadı” deniyorsa internet bağlantınızı denetleyin. Kayıtlı yazılar yine açılır.
            “Sayfa okunamadı” deniyorsa sitenin tasarımı değişmiş olabilir. Yazıyı tarayıcıda okuyabilirsiniz; uygulamanın güncellenmesi gerekir.
            Yazıların içinde arama az sonuç veriyorsa bütün yazılar indirilmemiş olabilir.
            Uygulamanın son söylediğini yeniden duymak için ekran okuyucunuzun durum çubuğunu okuma komutunu kullanabilirsiniz.
            Ok tuşlarıyla listede gezinemiyorsanız o listeden bir ses çalıyor olabilir. Boşlukla duraklatın ya da {OkTuslari} ile okları gezinmeye ayırın.
            Bir yazı listede yoksa konu listesini {Yenile} ile yenileyin.
            Çözemediğiniz bir sorunu Yardım menüsündeki “Sorun bildir” ile iletebilirsiniz. Sorunu yazıp “GitHub'da aç” düğmesine basın; bildirim tarayıcınızda doldurulmuş hâlde açılır, oradaki Create düğmesiyle gönderirsiniz. Bunun için ücretsiz bir GitHub hesabı gerekir ve bildirim herkese açık yayımlanır.
            Uygulama bildirime sürümünü, Windows sürümünü ve varsa son hatanın kaydını ekler. Eklenenleri aynı pencerede okuyabilirsiniz; Windows'taki adınız çıkarılır. Hesabınız yoksa “Bildirimi kopyala” ile alıp başka bir yoldan iletebilirsiniz.
            """),
        ("Sık sorulan sorular", """
            # Uygulamayı kurmakla doğrudan çalıştırmak arasındaki fark nedir?
            Uygulama iki durumda da aynıdır, bütün özellikleri çalışır.
            Kurunca kalıcı bir klasöre kopyalanır; indirdiğiniz dosyayı sonra silebilirsiniz. İsterseniz Başlat menüsüne ve masaüstüne kısayol konur. Windows'un “Yüklü uygulamalar” listesinde görünür ve oradan kaldırılabilir.
            Kurmadan kullanmak için dosyayı açmanız yeterlidir. USB bellekten de çalışır. Yalnız ayarlarınız ve yer imleriniz bellekte değil, kullandığınız bilgisayarda kalır.
            Sonradan kurarsanız aynı bilgisayardaki ayarlarınız ve yer imleriniz korunur.
            # Kurulu klasörde neden yalnız bir dosya var?
            Eksik bir şey yoktur. Birçok program, parçalarını klasöre ayrı dosyalar olarak koyar. İslami Bilgiler'de konu listesi, kılavuz ve uygulamanın çalışması için gereken .NET tek dosyanın içindedir.
            # Ayarlarım, yer imlerim ve indirdiğim yazılar nerede durur?
            Kendi kullanıcı klasörünüzde: %LocalAppData%\IslamiBilgiler. Bu yüzden uygulama güncellenince ya da kaldırılınca silinmezler. Aynı bilgisayarda ayrı Windows hesabı kullanan herkesin ayarları da ayrıdır.
            """)
    ];

    /// <summary>Süslü ayraç içindeki komut adlarının yerine kısayolunu, kısayolu yoksa komutun adını yazar.</summary>
    public static string KisayollariYaz(string metin) => KomutAdi().Replace(metin, m =>
    {
        var k = Komutlar.Tumu.First(x => x.Name == m.Groups[1].Value);
        var tus = Komutlar.Tusu(k);
        return tus.Length > 0 ? tus : $"“{Komutlar.Ad(k)}” komutu";
    });

    public static List<(string Baslik, string Metin)> Bolumler()
    {
        var l = Ham.Select(b => (b.Baslik, KisayollariYaz(b.Metin))).ToList();
        l.Add(("Klavye kısayolları", KisayolMetni()));
        return l;
    }

    public static string KisayolMetni()
    {
        var sb = new StringBuilder();
        foreach (var (ad, komutlar) in Komutlar.Gruplar)
        {
            sb.Append(ad).Append(" kısayolları\n");
            foreach (var k in komutlar)
                sb.Append(Komutlar.Tusu(k) is { Length: > 0 } t ? t : "Kısayol yok").Append(": ").Append(Komutlar.Ad(k)).Append('\n');
        }
        return sb.Append("""
            Değişmeyen tuşlar
            Enter: Konudan yazı listesine geçer, listede yazıyı açar.
            Escape: Metinden listeye, listeden konulara döner. Kendi listenizin içindeyken listelerinize döner.
            Sağ ok: Konuyu genişletir, sayıları söyler.
            Delete: Sık kullanılanlar, son okunanlar, yer imleri, indirilen sesler ve kendi listelerinizden seçili satırı çıkarır.
            Oklar: Ses çalarken, çalan sesin listesinde ve yazısında sesi açıp kısar, ileri geri sarar.
            Boşluk: Sesi duraklatır ve sürdürür; yazı metnindeyken yazının sesini başlatır.
            Alt+F4: Uygulamayı kapatır.
            """).ToString();
    }

    /// <summary>Her bölüm ikinci düzey başlıktır; kısayol grupları ve “# ” ile başlayan satırlar üçüncü düzeydedir.</summary>
    public static string Html(string surum)
    {
        static string K(string m) => WebUtility.HtmlEncode(m);
        static string[] Satirlar(string m) => m.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var bolumler = Bolumler();
        var sb = new StringBuilder($$"""
            <!DOCTYPE html>
            <html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>İslami Bilgiler kullanım kılavuzu</title>
            <style>
            :root{color-scheme:light dark}
            body{font:1.125rem/1.65 'Segoe UI',sans-serif;max-width:44rem;margin:2rem auto;padding:0 1rem}
            h1,h2,h3{line-height:1.3}
            h2{margin-top:2.5rem}
            li{margin:.35rem 0}
            a:focus-visible{outline:3px solid;outline-offset:2px}
            </style></head><body>
            <header><h1>İslami Bilgiler kullanım kılavuzu</h1><p>Sürüm {{K(surum)}}. Geliştiren: Selçuk Uçar.</p></header>
            <nav aria-labelledby="icindekiler"><h2 id="icindekiler">İçindekiler</h2><ul>

            """);
        for (int i = 0; i < bolumler.Count; i++) sb.Append($"<li><a href=\"#b{i + 1}\">{K(bolumler[i].Baslik)}</a></li>\n");
        sb.Append("</ul></nav>\n<main>\n");
        for (int i = 0; i < bolumler.Count; i++)
        {
            sb.Append($"<h2 id=\"b{i + 1}\" tabindex=\"-1\">{K(bolumler[i].Baslik)}</h2>\n");
            if (i < bolumler.Count - 1) { foreach (var s in Satirlar(bolumler[i].Metin)) sb.Append(s.StartsWith("# ") ? $"<h3>{K(s[2..])}</h3>\n" : $"<p>{K(s)}</p>\n"); continue; }
            // Son bölüm kısayollardır: "tuş: iş" satırları liste, ötekiler grup başlığı olur.
            bool acik = false;
            foreach (var s in Satirlar(bolumler[i].Metin))
            {
                int iki = s.IndexOf(": ", StringComparison.Ordinal);
                if (iki < 0) { sb.Append(acik ? "</ul>\n" : "").Append($"<h3>{K(s)}</h3>\n<ul>\n"); acik = true; }
                else sb.Append($"<li><strong>{K(s[..iki])}</strong>: {K(s[(iki + 2)..])}</li>\n");
            }
            if (acik) sb.Append("</ul>\n");
        }
        return sb.Append("</main></body></html>\n").ToString();
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex KomutAdi();
}
