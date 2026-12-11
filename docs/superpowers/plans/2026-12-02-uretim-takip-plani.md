# Pres Hattı Üretim Takibi Uygulama Planı

**Hedef:** Haziran 2027’ye kadar tek bir örnek pres hattında üretim emirlerini, üretim bildirimlerini, lot izlenebilirliğini, duruşları, kalite kararlarını ve OEE’yi birleştiren bir portföy projesi hazırlamak.

**İlerleme biçimi:** İş paketlerini sırayla tamamla. Her paketi ekranda çalıştır, kabul testini doğrula ve sonucu kaydet. Paketler boş zamanlarda ilerlemeye uygun olacak şekilde bölünür.

**Amaca uygunluk:** Beyçelik Gestamp’ın geçmiş yazılım ilanında ASP.NET MVC, Web API, SQL Server ve T-SQL yer alır. Geçmiş ERP ilanında PP ve MM süreçleri geçer. Şirketin pres hattı faaliyeti, örnek üretim senaryosuna dayanak sağlar. [Yazılım ilanı](https://tr.linkedin.com/jobs/view/yaz%C4%B1l%C4%B1m-geli%C5%9Ftirme-uzman%C4%B1-at-bey%C3%A7elik-gestamp-3413609946) · [ERP ilanı](https://tr.linkedin.com/jobs/view/erp-geli%C5%9Ftirme-uzman%C4%B1-at-bey%C3%A7elik-gestamp-2826457332) · [Beyçelik üretim merkezleri](https://www.beycelikgestamp.com.tr/faaliyetler/uretim-merkezleri/)

## 1. Kullanıcılar ve yetkiler

| Rol | Temel işlemler |
|---|---|
| Operatör | Açılabilir iş emrini başlatır, sac lotu seçer, lot değişimini onaylar, üretim adetlerini ve duruşları kaydeder. Lot ve vardiya açıkken kendi hatalı bildirimini düzeltir ve eksik bildirim ekler. |
| Kalite sorumlusu | Sac veya parça lotunu bloke edebilir, etkilenmiş parça lotlarının inceleme listesini yönetir, karantina kararını ve kesin ıskarta adedini gerekçesiyle kaydeder. |
| Vardiya sorumlusu | İzlenebilirlik ve OEE’yi inceler, hedef durumunu görür, iş emrini kapatır. Yetkili olduğu vardiyalarda kapanış sonrası bildirim veya plan düzeltmelerini gerekçesiyle yapar. |
| ERP simülatörü | Sentetik iş emrini API üzerinden iletir. Üretim bildiriminin ve düzeltmelerinin kabul durumunu saklar. |

## 2. Mimari ve teknoloji

Fabrika uygulaması tek bir ASP.NET Core MVC ve Web API uygulamasıdır. .NET 10 LTS, EF Core 10 ve SQL Server 2025 Developer kullanılır. ERP simülatörü ayrı bir süreçte ve ayrı veritabanında çalışır. Pilot kurulumda iki veritabanı aynı yerel SQL Server örneğinde bulunabilir. Yerel geliştirme, Power BI Desktop ve açık depoda standart GitHub Actions çalıştırıcısı ile ek lisans ve barındırma maliyeti hedefi 0 TL’dir. [Microsoft .NET desteği](https://dotnet.microsoft.com/en-us/platform/support/policy) · [SQL Server Developer](https://www.microsoft.com/en-US/sql-server/sql-server-downloads/) · [Power BI Desktop](https://learn.microsoft.com/en-us/power-bi/fundamentals/desktop-get-the-desktop) · [GitHub Actions](https://docs.github.com/en/actions/concepts/billing-and-usage)

| Katman | Planlanan sorumluluk |
|---|---|
| Domain | İş emri, vardiya, ürün, hat, malzeme lotu, parça lotu, üretim bildirimi, düzeltme, duruş ve kalite kaydına ait Entity’leri tanımlar. |
| Application / Service | Bütün iş kurallarını uygular. Servisler DTO kullanır. Repository arayüzleri ve ERP’ye gönderim sözleşmeleri burada tanımlanır. |
| Infrastructure | EF Core DbContext, akışa özel repository uygulamaları, Code First migration’lar, SQL Server işlemleri ve ERP HTTP istemcisi burada bulunur. |
| Web | MVC formları, ViewModel’ler, API uçları, oturum, rol kontrolleri ve Dependency Injection yapılandırması burada bulunur. MVC ve Web API ortak Application servislerini çağırır. |

Bağımlılık yönü Web → Application → Domain ve Infrastructure → Application/Domain şeklindedir. Web’in altyapı uygulamalarını tanıdığı yer, uygulama başlangıcındaki bağımlılık kaydıdır. SOLID ilkelerini kapsülleme, iş akışına göre ayrılmış servisler ve küçük repository arayüzleriyle uygula. Bir iş kuralı için tek uygulama kullan. [Microsoft Clean Architecture rehberi](https://learn.microsoft.com/en-us/dotnet/standard/modern-web-apps-azure-architecture/common-web-application-architectures) · [EF Core migration rehberi](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/)

### Kısa mimari şema

Operatör, kalite ve vardiya ekranları → MVC → Application servisleri → repository → fabrika SQL Server veritabanı  
ERP simülatörü → iş emri API’si → Application servisleri  
Üretim bildirimi ve gönderim kaydı → fabrika veritabanı → arka plan göndericisi → ERP simülatörü  
Uygulamanın hesapladığı vardiya sonuçları → SQL Server raporlama görünümleri → Power BI Desktop (Import)

### Ekran tasarımı

- Operatör ekranı dokunmatik tablet öncelikli. Aktif iş emri, sac lotu, parça lotu ve son kayıt görünür. Sağlam ve hatalı adet girişi, lot değişimi ve duruş düğmeleri geniş dokunma alanlarına sahiptir.
- Kalite ekranı masaüstü öncelikli. Bekleyen incelemeler, bekleme süresi, etkilenen lotlar, kaynak iş emirleri ve karar geçmişi aynı akıştan erişilir.
- Vardiya ekranı masaüstü öncelikli. Kullanılabilirlik, performans, kalite ve OEE ayrı gösterilir. Kullanıcı duruş nedenlerine ve lot zincirine inebilir.
- Görsel dil modern, kurumsal ve premium. Tutarlı tipografi, okunaklı tablolar, boş ve hata durumları, görünür klavye odağı ve renk yanında metinle belirtilen durumlar kullanılır. Ekranlar mobil, tablet ve masaüstünde kontrol edilir.

## 3. İş paketleri ve kabul ölçütleri

### Paket 1 — İş emri, lot ve ilk üretim bildirimi

- [ ] Bir hat, en az iki ürün, açık vardiya, iki sac lotu ve bir iş emri içeren tekrarlanabilir sentetik veri hazırla. Katmanları ve ilk migration’ı oluştur. Üç kullanıcı rolü için yerel demo oturumları kur.
- [ ] Operatörün iş emrini başlatmasını ve ilk sacı seçmesini sağla. Yeni sac seçildiğinde ekranda kapanacak parça lotunu göster. Operatör onayladığında eski lotu kapat ve aynı iş emrinde yeni parça lotu aç. Kasaya yazılacak lot numarasını göster.
- [ ] Tek açık parça lotuna birden fazla sağlam ve hatalı adet bildirimi kaydet. Adetlerin negatif olmayan tam sayılar ve toplam adedin pozitif olduğunu serviste doğrula. Kayıt zamanı ile üretimin ait olduğu vardiyayı izleyebil.
- [ ] Düzeltme ve eksik bildirim işlemlerini ayrı yürüt. 120 → 102 düzeltmesi aynı bildirimin yeni sürümüdür, toplam 18 azalır. Hiç kayda girmemiş 20 parçalık kasa bağımsız bildirimdir, toplam 20 artar. Kullanıcı, işlem zamanı, gerekçe ve eski/yeni değerler izlenir.
- [ ] Hedef adede ulaşınca uyarı göster. Vardiya sorumlusu son kontrolü yapıp iş emrini onayla kapatır. Yetkili geçmiş düzeltmeler mevcut vardiya ve lot bağlantısıyla yapılır.
- [ ] **Kabul:** İki sac lotuyla aynı emirde üretim yapıldığında iki ayrı parça lotu oluşur. Ürün lotundan sac lotu, iş emri, vardiya ve bildirim geçmişi bulunur. Aynı onay veya bildirim isteği tekrarlandığında tek kayıt oluşur. İki operatörün geçerli ayrı bildirimleri kaybolmaz. Aynı bildirimin eşzamanlı düzenlemelerinde kullanıcı çakışmayı görür ve güncel kayıt üzerinden işlemi tekrar değerlendirebilir.

### Paket 2 — Kalite, blokaj ve ileriye izlenebilirlik

- [ ] Kalite, sac lotunu gerekçeyle bloke ettiğinde yeni üretimde kullanımını durdur. İlgili parça lotlarını ve iş emirlerini kalite sorumlusunun inceleme listesine ekle. Bekleme süresi ve karar geçmişini göster.
- [ ] Kalite sorumlusunun seçtiği parça lotu karantina kararı kaydedildiğinde karantinaya alınır. Doğrudan parça lotu blokajını da destekle. Durum değişiminde kullanıcı, zaman ve gerekçe saklanır.
- [ ] Blokajdan önce gerçekleşmiş eksik üretimi yetkili vardiya sorumlusu gerekçesiyle ilgili lot ve vardiyaya ekleyebilir. Kaydın gerçekleşme ve giriş zamanını sakla. İlgili parça lotunu kalite incelemesine bağla. Aynı blokaj ve lot için açık incelemeyi çoğaltma. Önceki kalite kararlarını koru.
- [ ] İnceleme açıkken son kesin sağlam ve ıskarta adetlerini göster. İnceleme sonucu kesinleşince etkilenen ilk üretim kayıtlarına kararın etkisini işle. Bir lot birden fazla vardiyayı kapsıyorsa kesin ıskarta üretildiği vardiya ve kayıtla ilişkilendirilir.
- [ ] **Kabul:** SAC-012 blokajı, yalnızca o saca bağlı parça lotlarını incelemeye gönderir. Karantina yalnızca kalite kararıyla başlar. Bildirim blokajdan önce kesinleştiğinde incelemeye girer. Blokaj önce kesinleştiğinde yeni kullanım reddedilir. Yetkisiz kapanış sonrası düzeltme ve kalite kararı işlenmez.

### Paket 3 — Vardiya planı, duruş ve OEE

- [x] Vardiyayı saat ve mola şablonundan aç. Yetkili vardiya sorumlusuna tek vardiyanın planını gerekçeyle değiştirme olanağı ver. Kapanış sonrası düzeltmede eski/yeni değerleri, değişiklik zamanını ve kullanıcıyı sakla.
- [x] Operatör duruşu iki düğmeyle başlatıp bitirir ve nedenini seçer. Unutulan kayıt gerekçeyle elle eklenebilir. Gerçek duruşun süresi ve nedeni görünür. Aynı hattın çakışan duruş kayıtlarını önle.
- [x] Ürün başına ideal çevrim süresi tanımla ve iş emrinde kullanılan değeri sakla. Duruşun planlanan üretim aralığına denk gelen kısmını çalışma süresinden düş. Gece yarısını ve vardiya sınırını geçen duruşu, ilgili vardiyaların zaman aralıklarına bölerek hesapla.
- [x] **Kabul:** Elle hesaplanan örnek sonuç %76,00 OEE verir. Üç ek ıskarta sonrası aynı vardiya %75,98 gösterir. Kapanış sonrası yetkili plan düzeltmesi raporu değiştirir ve geçmiş görünür. Mola ile kesişen duruşun nedeni görünür, OEE’ye yalnızca planlı üretim süresine denk gelen kısmı yansır.

### Paket 4 — ERP simülatörü ve kesinti toleransı

- [x] Simülatör sentetik iş emrini HTTP ile gönderir. Dış emir numarası tekrarlanırsa aynı emir bulunur. Aynı kimlik ve farklı içerik belirsiz bir güncellemeye dönüşürse kullanıcıya veya simülatöre çakışma dön.
- [x] İlk üretim bildirimi, eksik bildirim, adet düzeltmesi ve kesin kalite ıskartasında üretim değişikliğini ve sürümlü ERP gönderim kaydını aynı SQL işlemi içinde sakla.
- [x] Arka plan göndericisi bekleyen ERP kayıtlarını HTTP ile gönderir. Bağlantı hatasında tekrar dener.
- [x] ERP simülatörü bildirim kimliği ve sürümünü saklar. Yeni sürüm, o bildirimin tam güncel adetlerini taşır. Aynı sürüm tekrar gelirse toplam değişmez. Geç gelen eski sürüm güncel sonucu ezmez. Operatör veya sorumlu, gönderimin bekliyor veya başarılı olduğunu görebilir.
- [x] **Kabul:** ERP kapalıyken üretim kaydı tamamlanır. ERP açıldığında bekleyen sonuç iletilir. ERP kabul ettikten sonra yanıt kaybolsa bile ikinci gönderim çift sayılmaz. Eski sürüm en son geldiğinde ERP toplamı güncel kalır.
- [ ] SAP öğrenme sırası PP üretim emri oluşturma ve serbest bırakma, PP üretim teyidi, ardından MM malzeme ve stok. Simülatör sözleşmesi belgelenir ve demo sentetik verilerle yürütülür. [SAP üretim emri](https://learning.sap.com/courses/applying-business-processes-in-production-planning-and-manufacturing-operations/creating-and-releasing-a-production-order_ae1491b5-551e-4e67-a60e-9180e103544d) · [SAP üretim teyidi](https://learning.sap.com/courses/manage-production-orders-in-sap-s-4hana-manufacturing/posting-confirmations-for-production-orders)

### Paket 5 — Power BI, CI ve portföy teslimi

- [x] Vardiya OEE, duruş nedeni ve lot kalitesi verilerini uygulamanın hesaplarıyla SQL Server görünümlerine yayımla. Görünümler için salt okunur rapor rolünü oluştur ve yetkiyi doğrula.
- [ ] Power BI Desktop’ta tek sayfalık vardiya raporu hazırla. OEE ve bileşenleri, sağlam ve ıskarta adetleri, nedene göre duruş süresi ve kalite inceleme durumu gösterilir. Uygulamanın hesapladığı ölçüleri SQL Server’daki raporlama görünümlerinden içe aktar. Rapor hesabına yalnızca bu görünümleri okuma izni ver. CSV’yi sentetik örnek paylaşımında kullan. Yenileme adımını belgeleyip PBIX ve önizleme görselini depoya ekle. [Microsoft SQL Server bağlayıcısı](https://learn.microsoft.com/en-us/power-query/connectors/sql-server)
- [ ] GitHub Actions’ta derleme ve otomatik testleri çalıştır. Gerçek SQL Server entegrasyon testleri eşzamanlılık, tekil anahtar, migration ve işlem bütünlüğünü kapsar. Yerel sentetik kurulum adımları temiz bir veritabanından doğrulanır.
- [ ] Açık depo için README, kısa mimari şema, örnek veri, araştırma sorusu, deney tablosu ve üç dakikalık demo hazırla.
- [ ] **Kabul:** Bir inceleyen, kurulum belgesiyle sentetik ortamı ayağa kaldırabilir. CI sonucu görülebilir. Demoda ERP’den iş emri gelir, hat üretir, kalite lotu bloke eder ve vardiya raporu ile izlenebilirlik ekranı güncellenir. Power BI, SQL kaynağından yenilendiğinde uygulamadaki vardiya verisini ve OEE sonucunu gösterir. Rapor hesabının yazma isteği reddedilir.

## 4. Doğrulama yöntemi

### Örnek vardiya hesabı

| Ölçüm | El hesabı |
|---|---|
| Planlanan üretim süresi | 480 dk vardiya − 30 dk planlı mola = 450 dk |
| Çalışma süresi | 450 dk − 45 dk üretim aralığındaki duruş = 405 dk |
| Kullanılabilirlik | 405 ÷ 450 = %90 |
| Performans | 10.800 toplam adet × 2 sn ÷ 24.300 sn = %88,888… |
| Kalite | 10.260 sağlam ÷ 10.800 toplam = %95 |
| OEE | %90 × %88,888… × %95 = **%76,00** |

Kalite 3 ek ıskartayı kesinleştirirse sağlam adet 10.257, toplam ıskarta 543 ve OEE **%75,98** olur. Ara hesapları yuvarlama. Rapor yüzdelerini iki ondalıkla göster. Payda sıfırsa ilgili bileşeni hesaplanamadı olarak göster. Ürün hızı veya süre uyuşmazlığında kaynak veriyi inceleme için işaretle. [ISO 22400-2 katalog kaydı](https://www.iso.org/standard/54497.html) · [NIST KPI raporu](https://nvlpubs.nist.gov/nistpubs/ir/2014/nist.ir.8012.pdf#page=42)

Birden çok ürünlü vardiya için önerilen toplama kuralı, her ürünün ideal çevrim süresiyle ağırlıklandırmaktır. Performans için toplam ideal üretim süresini çalışma süresine böl. OEE için sağlam parçaların toplam ideal süresini planlanan üretim süresine böl. Vardiyada gösterilen bileşenlerle bu sonucun çarpım olarak da tutarlı olması için kalite bileşenini ideal süre ağırlıklı hesapla. Adet bazlı sağlam parça yüzdesini ayrıca göster. Bu çalışma kuralını, iki farklı ideal çevrim süresi içeren ayrı bir sentetik vardiyayla doğrula.

### Dayanıklılık ve güvenilirlik

- **Aynı istek:** Veritabanındaki tekil işlem kimliği, aynı onayın veya bildirimin ikinci kayıt oluşturmasını engeller. Aynı kimlikle farklı içerik gönderildiğinde çakışma gösterilir.
- **Eşzamanlı kayıt:** Düzenlenen kayıtlar için SQL Server rowversion, kayıp güncellemeleri saptamaya yardımcı olur. Blokaj ve üretim bildirimi işlemleri, ortak sac lotu satırında aynı işlem içinde koordine edilir. İki işlem sırası da gerçek SQL Server üzerinde bağımsız veritabanı bağlantılarıyla sınanır. [EF Core eşzamanlılık rehberi](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) · [EF Core işlemleri](https://learn.microsoft.com/en-us/ef/core/saving/transactions)
- **Kesinti:** Üretim ve gönderim kaydı aynı işlemde kesinleşir. ERP simülatörünün aynı bildirimi tekrar işlerken çift saymaması, yanıt kaybı ve gecikmiş eski sürümle sınanır. [Microsoft Transactional Outbox rehberi](https://learn.microsoft.com/en-us/azure/architecture/databases/guide/transactional-out-box-cosmos)
- **Rapor doğruluğu:** Örnek vardiyanın girişleri, el hesabı, otomatik test sonucu ve Power BI’da görülen değer yan yana kaydedilir. Sonuçlar sentetik pilot senaryosu için raporlanır.

## 5. Uygulama başlangıcındaki kararlar

- **ERP emir yönü için öneri:** Simülatörün fabrika API’sine emri göndermesi. İlk paket sentetik iş emriyle bağımsız çalışır.
- **Örnek pres çalışması için öneri:** Bir hatta aynı anda bir aktif üretim emri. Vardiya değişiminde kayıtlar gerçek üretim vardiyasına bağlanır.
- **Kapanış uyarısı için öneri:** Hedef, kabul edilen sağlam adet üzerinden takip edilir. Fazla üretim veya sonradan kalite düzeltmesi nedeniyle hedef durumu değişirse ekranda güncel durum gösterilir. Kapanış kararı vardiya sorumlusundadır.
- **Kapanışta açık kayıtlar için öneri:** Emir onayla kapanırken aktif parça lotu da kapanır. Devam eden hat duruşu vardiyanın duruş kaydı olarak sürer. Bekleyen kalite incelemesi kendi durumuyla açık kalabilir.
- **İlk adım:** Paket 1’in sentetik iş emri ve bir sac lotuyla ilk üretim kaydı senaryosu. Çalışan lot zinciri ve kabul testi doğrulandığında ikinci sac değişimine geçilir.
