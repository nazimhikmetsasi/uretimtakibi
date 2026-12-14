# Pres Hattı Üretim Takibi

İlk çalışan dilim, sentetik iş emrinden parça lotuna ve ilk üretim bildirimine uzanır. Operatör sac lotunu onaylar ve adetleri girer. Kalite ve vardiya hesapları parça lotunun kaynağını görebilir.

## Yerel kurulum

.NET 10 SDK, SQL Server ve EF Core 10 CLI gerekir. Geliştirme bağlantısı yerel SQL Server 2025 Express örneğine gider. Başka bir SQL Server örneği kullanıyorsan `ConnectionStrings:Production` değerini kullanıcı sırlarında tanımla. `UretimTakibi_Dev` bu projeye ayrılmış örnek veritabanıdır.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet restore
dotnet ef database update --project src/UretimTakibi.Infrastructure --startup-project src/UretimTakibi.Web
dotnet user-secrets set 'Demo:Seed' 'true' --project src/UretimTakibi.Web
$demoPassword = Read-Host 'En az sekiz karakterli, karmaşık bir demo parolası girin'
dotnet user-secrets set 'Demo:Password' $demoPassword --project src/UretimTakibi.Web
Remove-Variable demoPassword
dotnet run --project src/UretimTakibi.Web -- --urls http://localhost:5164
```

`http://localhost:5164` adresine gir. Kullanıcılar `operator`, `kalite` ve `vardiya`, kurulumda belirlediğin demo parolasını kullanır. Demo verisi yalnızca Development ortamında ve açıkça etkinleştirildiğinde yüklenir.

## ERP erişimi ve arayüz

| Demo hesabı | Rol | Modül |
| --- | --- | --- |
| `satis` | Satış Yöneticisi | Satış siparişleri, sevkiyat ve satış faturası |
| `satinalma` | Satın Alma | Satın alma, mal kabul ve stok işlemleri |
| `muhasebe` | Muhasebe | Tahsilat, ödeme, banka ve cari ekstre |
| `planlama` | Üretim Planlama | MRP çalıştırma, malzeme ihtiyacı ve üretim emirleri |
| `yonetici` | Yönetici | Yönetici paneli ve ERP modülleri |

Tüm demo hesapları kurulumda tanımlanan demo parolasını kullanır. ERP rollerine geçirilen mevcut kullanıcılar yeni rollerin oturuma yansıması için tekrar giriş yapar. Gerekli izinler sayfaların ve işlemlerin sunucu tarafında denetlenir. Üst çubuktaki tema düğmesi tarayıcı tercihine göre açık veya koyu görünüm seçer. Dar ekranda menü başlıktaki düğme ile açılır ve Esc ile kapanır.

## İlk akışı dene

1. `operator` ile giriş yapıp `UE-024` emrini aç. `SAC-012` seçip onayla. `PL-UE-024-001` oluşur.
2. 120 sağlam ve 3 hatalı parça kaydet. Ardından `SAC-013` seçip yeni lotu onayla.
3. `vardiya` ile giriş yap. İzlenebilirlik ekranında `PL-UE-024-001` ile ara. Kaynak `SAC-012`, iş emri ve bildirim adetleri görünür.

```powershell
dotnet run --project tests/UretimTakibi.Tests
```

## SQL Server eşzamanlı işlem testleri

SQL testleri ayrı bağlantılarla çalışır. Testler migration’ları kendileri uygular ve kendi oluşturdukları `UretimTakibi_Concurrency_...` veritabanını bitince kaldırır. `master` bağlantısı için yalnızca test amaçlı bir SQL Server örneği ve geçici veritabanı oluşturup silebilen kullanıcı kullan. Bağlantı değişkeni tanımlanmadığında bu testler atlanır.

Yerel SQL Server Express için CMD’de aşağıdaki komutları ayrı ayrı çalıştır.

```cmd
set "URETIMTAKIBI_SQL_TEST_CONNECTION=Server=lpc:.\SQLEXPRESS;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
dotnet run --project tests/UretimTakibi.Tests -- -class UretimTakibi.Tests.SqlConcurrencyTests -failskips
set "URETIMTAKIBI_SQL_TEST_CONNECTION="
```

Testler ilk işlemi SQL commit noktasında bekletir, ikinci bağlantıyı çekişen sorguya ulaştırır ve ardından ilk işlemin devam etmesine izin verir. Aynı isteğin tekrarında tek bildirim ve tek ERP kuyruğu kaydı, farklı operatör bildirimlerinde her iki kaydın korunması, blokaj ve sevkin iki farklı sırası ve çift sevk onayında tek stok çıkışı doğrulanır. GitHub CI aynı testleri geçici SQL Server 2025 kapsayıcısında çalıştırır ve sonucu `sql-concurrency.trx` olarak saklar.

## Satış faturası için UBL-TR XML taslağı

Yerel veritabanına `dotnet ef database update --project src/UretimTakibi.Infrastructure --startup-project src/UretimTakibi.Web` komutunu uygula. Satıcı için aşağıdaki sentetik değerleri yerel kullanıcı sırlarına kaydet.

```cmd
dotnet user-secrets set "UblInvoice:Issuer:Title" "Üretim Takibi Demo" --project src/UretimTakibi.Web
dotnet user-secrets set "UblInvoice:Issuer:TaxNumber" "0000000000" --project src/UretimTakibi.Web
dotnet user-secrets set "UblInvoice:Issuer:City" "Bursa" --project src/UretimTakibi.Web
dotnet user-secrets set "UblInvoice:Issuer:District" "Osmangazi" --project src/UretimTakibi.Web
```

Satıcı adresi ve vergi dairesi için `UblInvoice:Issuer:Address` ve `UblInvoice:Issuer:TaxOffice` alanları kullanılabilir. Müşteri kartına unvan, 10 haneli sentetik VKN, il ve ilçe gir. Pozitif KDV oranlı bir satış faturası oluşturup vardiya sorumlusu ile onayla. Fatura detayından **UBL-TR XML Taslağını İndir** düğmesini kullan.

İndirme, `TEMELFATURA` profiliyle `SATIS` türünde ve `TRY` cinsinden, imzasız bir demo XML üretir. XML’deki UUID, fatura kaydının kimliğinden gelir. Taraf ve ürün bilgileri indirme anındaki kayıtlardan okunur. Sentetik senaryoda XSD doğrulaması için [GİB UBL-TR 1.2.1 paketindeki](https://ebelge.gib.gov.tr/efaturamevzuat.html) `xsdrt/maindoc/UBL-Invoice-2.1.xsd` ve beraberindeki `common` şemaları kullanılır. İmzalama, Schematron doğrulaması ve GİB’e gönderim bu demo akışının dışında yer alır.

## Bildirim düzeltme ve iş emri kapatma

- Açık lot ve vardiyada `operator`, kendi bildirimini gerekçeyle düzeltir. Örneğin 120 sağlam adedi 102’ye indirince toplam 18 azalır ve önceki değer geçmişte görünür.
- Eksik bir kasa için `Eksik bildirim ekle` seçeneğini kullan. Üretim zamanı Türkiye saatiyle girilir ve kaydın girildiği zaman ayrıca tutulur. Kapanmış kayıtlar için vardiyaya atanmış `vardiya` hesabıyla giriş yap.
- `vardiya` hesabı, güncel lot ve adetleri kontrol edip kapatmayı onaylar. İş emriyle birlikte aktif parça lotu kapanır.
- İlk sürümün demo veritabanını kullanıyorsan uygulamayı açmadan önce `dotnet ef database update` adımını tekrar çalıştır. Demo yükleme, mevcut örnek vardiyaya sorumlu atamasını ekler ve önceki bildirimleri korur.

## Kalite blokajı ve inceleme

- `operator` ile `SAC-012` ve `SAC-013` kullanarak ayrı parça lotlarında üretim bildir.
- `kalite` hesabıyla Kalite ekranına gir ve `SAC-012` lotunu gerekçeyle bloke et. Bu saca bağlı bildirimli parça lotları inceleme listesinde görünür. Blokaj, yeni üretim bildirimlerini engeller.
- İlgili parça lotu üzerinden izlenebilirlik ve iş emrine ulaş. İnceleme kaydında karantina ya da serbest bırakma kararını gerekçeyle kaydet. Karar izlenebilirlik ekranında da görünür.
- Önceki demo veritabanını kullanıyorsan yeni migration için kurulumdaki `dotnet ef database update` adımını yeniden çalıştır.

## Sac lotunun sevkiyat etkisi

1. Kalite hesabıyla **Kalite → Sac Lotları → Etkiyi Gör** seç. Parça lotları, iş emirleri, kalite durumu ve üretim stok giriş deposu görünür.
2. **Lotu doğrulanmış sevkiyatlar** altında seçilen lotu, planlanan veya gerçekleşen sevki, depoyu ve müşteriyi kontrol et. Lotu kaydedilmemiş eski satırlar ayrıca görünür. Bu satırlarda müşteriye hangi parça lotunun gittiğini sevk belgesiyle doğrula.
3. MES iş emrine bağlı satış kaleminde **Sevk Planla** ekranından açıkça bir parça lotu seç. Lot kapanmış, sağlam miktarı yeterli ve üretim stok girişi tamamlanmış olmalı. Depo olarak üretim giriş deposunu seç. Bir kalemin miktarı farklı lotlardan karşılanacaksa ayrı sevk planları oluştur.
4. Sac blokajından sonra inceleme bekleyen ve karantinadaki lotlar planlanamaz veya sevk edilemez. Önceden sevk edilen miktar, sevk belgesi ve alıcı geçmişte korunur. Zamanı gelmeden planı iptal edip uygun lotla yeniden planlayabilirsin.

Bu adım MES bağlantılı satış sevklerini izler. Stok kartı ürün ve depo bazında tutulduğu için etki ekranındaki depo bilgisi iş emrinin kayıtlı üretim giriş deposudur. Lot bazında depo transferi ve fiziksel sayım için ayrı hareket kaydı gerekir.

## Parça lotu karantinası ve kesin ıskarta

- `kalite` hesabıyla ilgili iş emrini aç. Parça lotunun altında gerekçeli doğrudan blokajı onayla. O parça lotuna yeni üretim kaydı girilemez. Kullanılabilir sacla farklı bir parça lotu açılabilir.
- Karantinadaki lotun ilgili üretim bildirimini açıp kesinleşen ek ıskarta adedini gir. Örneğin 98 sağlam ve 2 hatalı parçadan 3’ü ıskarta ise sonuç 95 sağlam ve 5 hatalı olur.
- Iskarta kararı, bildirimin üretim zamanı ve vardiyasıyla birlikte izlenir. Sonraki adet düzeltmeleri kalite kararını korur.
- Mevcut demo veritabanı için yerel kurulumdaki `dotnet ef database update` adımını yeniden çalıştır.

## Vardiya planı ve hat duruşu

- Mevcut demo veritabanında önce yerel kurulumdaki `dotnet ef database update` adımını çalıştır.
- `vardiya` hesabıyla **Vardiyalar ve duruşlar** ekranında **Gündüz** adında, 08.00’de başlayan ve 480 dakika süren bir şablon ekle. Örneğin 12.00–12.30 molası için başlangıç ve bitiş alanlarına 240 ve 270 gir.
- Tarih ve şablonu seçerek yeni bir vardiya planla. Örnek iş emrinin vardiyasını planlamak için **Mevcut VARDIYA-01 planlansın** seçeneğini kullan. Böylece iş emrinin mevcut vardiya bağlantısı korunur.
- Atanmış sorumlu tek bir vardiya planını gerekçeyle düzeltebilir. Planlanan bitişten sonra vardiya kapanabilir. Açık emir ve kasa sonraki vardiyada kullanılabilir. Kapanış sonrası plan düzeltmeleri **Plan geçmişi** altında eski ve yeni saatlerle görünür.
- `operator` hesabıyla hattı seç, nedeni belirt ve duruşu başlat. Hat çalışmaya döndüğünde duruşu bitir. Geçmiş bir duruş eksikse gerçek başlangıcı, bitişi, nedeni ve geç kayıt gerekçesini gir. Gece yarısını aşan kayıt iki günün görünümünde de bulunur.

## Üretim bildiriminde vardiya

- Bildirim ekranında aktif üretim vardiyası görünür. Aynı iş emri ve kasa yeni vardiyada devam edebilir. İş emrine atanan vardiya ile tek tek bildirimlerin üretim vardiyası izlenebilirlik ekranında ayrı görünür.
- Vardiya değişirken açık kalan normal bildirim formunu yenile. Önceki vardiyada üretilen parçaları **Eksik bildirim ekle** üzerinden gerçek üretim saatiyle gir. Kapanan vardiyaya kayıt ve düzeltme, o vardiyaya atanmış sorumlu tarafından yapılır.
- İlk demo hattında henüz vardiya planı tanımlı değilse kayıtlar iş emrine atanan vardiyaya bağlanır. Hat planlandıktan sonra üretim saatini kapsayan bir vardiya gerekir. Eski bildirimler kaydedildikleri vardiyayı korur.

## Vardiya OEE raporu

- `vardiya` hesabıyla **Vardiyalar ve duruşlar** ekranında hat ve tarih seç. Planlı vardiyanın **OEE raporunu aç** bağlantısında OEE, kullanılabilirlik, performans, kalite ve adet bazında sağlam oranı ayrı gösterilir.
- Planlanan üretim süresi, vardiya süresinden planlı molalar çıkarılarak bulunur. Hat duruşunun vardiyaya denk gelen süresi ile üretimden düşülen kısmı ayrı görünür. Devam eden vardiyada yalnızca geçen süre kullanılır.
- Performans ve kalite, iş emrindeki ideal çevrim sürelerine göre hesaplanır. Kesin kalite ıskartası ve geçerli plan düzeltmeleri rapora yansır. Karşılaştırmayı geçersiz kılan zaman veya çevrim süresi farkı işaretlenir. İlgili iş emri ve lot kaydı ekrandan açılabilir.
- [Örnek vardiya hesabında](docs/superpowers/plans/2026-12-02-uretim-takip-plani.md#örnek-vardiya-hesabı) 450 dakika üretim planı, 405 dakika çalışma ve 10.260 sağlam parça **%76,00 OEE** verir. Üç ek ıskarta sonucu **%75,98** olur. Testleri `dotnet run --project tests/UretimTakibi.Tests` ile çalıştır.

## ERP simülatöründen iş emri alımı

Yerel kurulumdaki `dotnet ef database update` adımını çalıştır. Uygulamayı başlatacağın PowerShell oturumunda ERP anahtarını ayarla. Uygulama bu uç nokta için en az 32 karakterli ayrı bir anahtar bekler.

```powershell
$env:Erp__InboundKey = Read-Host 'ERP API anahtarı (en az 32 karakter)' -MaskInput
dotnet run --project src/UretimTakibi.Web -- --urls http://localhost:5164
```

İkinci bir PowerShell 7 oturumunda sentetik emri gönder. Komut aynı anahtarı ister ve `ERP-SAT-1001` emrini döndürür.

```powershell
./scripts/Send-ErpWorkOrder.ps1
./scripts/Send-ErpWorkOrder.ps1 -TargetQuantity 501
```

İlk komutu tekrar çalıştırınca aynı emir döner. İkinci komut, aynı dış emir numarasıyla hedef adedi değiştirmeye çalıştığı için çakışma verir. Alınan emir normal iş emri listesinde görülür.

`POST /api/erp/work-orders` JSON içinde `externalOrderNumber`, `lineCode`, `productCode`, `shiftCode` ve `targetQuantity` bekler. Demo eşleşmesi `PRES-01`, `P-01` ve `VARDIYA-01` değerlerini kullanır. Dış emir numarası en fazla 28 karakterdir. Emir oluşturulduğunda ürünün ideal çevrim süresi iş emrine kopyalanır.

| HTTP | Sonuç |
|---|---|
| 201 | Yeni iş emri oluşturuldu |
| 200 | Aynı veri tekrar gönderildi ve aynı iş emri bulundu |
| 400 | Emir alanları geçersiz |
| 401 | `X-Erp-Key` eksik ya da geçersiz |
| 409 | Bu dış emir numarası farklı içerikle kayıtlı |
| 422 | Uygun hat, ürün veya açık vardiya bulunamadı |

## ERP üretim sonuçları kuyruğu

Mevcut veritabanında yerel kurulumdaki `dotnet ef database update` adımını çalıştır. ERP’den alınmış bir iş emrinde üretim bildirimi, eksik bildirim, adet düzeltmesi veya kesin kalite ıskartası kaydet. İş emrindeki bildirim başlığı **ERP gönderimi bekliyor** durumunu ve bildirimin sürümünü gösterir.

Üretim değişikliği ve ERP gönderim kaydı SQL Server’da aynı işlemde saklanır. Her kuyruk satırı `ReportId` ve `Version` ile tekildir. İlgili emir numarasını, lot ve vardiya kodlarını, üretim zamanını ve o sürümün tüm sağlam ve ıskarta adetlerini içerir. Aynı isteğin tekrarı ikinci bir kuyruk kaydı oluşturmaz. Yerel iş emirleri üretim akışını kendi kayıtlarıyla sürdürür.

Veritabanı güncellemesi, daha önce oluşturulmuş ERP bildirimlerinin son geçerli sürümünü kuyruğa alır.

### ERP simülatörüne sonuç gönderme

Üretim uygulamasının SQL Server şemasını yerel kurulumdaki `dotnet ef database update` komutuyla güncelle. Fabrika uygulaması ve ERP simülatörü ayrı PowerShell 7 oturumlarında çalışır. Sonuç gönderimi için iki oturumda aynı, en az 32 karakterli ERP sonuç anahtarını gir. İş emri alımı için kullanılan `Erp__InboundKey` ayrı ayardır.

ERP simülatörünü başlatmak için ilk oturumda çalıştır.

```powershell
$env:Erp__ProductionResultKey = Read-Host 'ERP sonuç anahtarı' -MaskInput
dotnet run --project src/UretimTakibi.ErpSimulator -- --urls http://127.0.0.1:5165
```

Üretim uygulamasını başlatmak için ikinci oturumda çalıştır.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Erp__InboundKey = Read-Host 'ERP iş emri anahtarı' -MaskInput
$env:Erp__ProductionResultKey = Read-Host 'ERP sonuç anahtarı' -MaskInput
$env:Erp__SimulatorUrl = 'http://127.0.0.1:5165'
dotnet run --project src/UretimTakibi.Web -- --urls http://localhost:5164
```

1. Bir ERP iş emri gönder ve normal operatör akışıyla üretim bildir.
2. Simülatörü durdurup ikinci bir bildirim veya düzeltme kaydet. İş emrinde **ERP gönderimi bekliyor** görünür. Başarısız deneme sonrasında kayıt arka planda yeniden denenir.
3. Simülatörü aynı depolama yoluyla tekrar başlat. İlgili bildirimin başlığı **ERP'ye gönderildi** durumuna geçer. Aynı sürümün tekrarı toplamı değiştirmez. Daha eski bir sürüm sonradan gelirse yeni adetler korunur.

Simülatörün `POST /api/production-results` uç noktası, tam bildirim sürümünü `X-Erp-Key` ile alır. JSON gövdesi `reportId`, `version`, `externalOrderNumber`, `partLotCode`, `materialLotCode`, `shiftCode`, `producedAt`, `goodQuantity` ve `scrapQuantity` alanlarını taşır. HTTP 200 teyidi bildirim kimliğini, sürümü ve `applied`, `repeated` veya `stale` sonucunu döndürür. Aynı kimlik ve sürüm farklı içerikle gelirse HTTP 409 döner. Bir bildirimin güncel sürümü `GET /api/production-results/{reportId}` ile okunabilir. Emir toplamı her bildirimin yalnızca son sürümünü sayar.

```powershell
$headers = @{ 'X-Erp-Key' = $env:Erp__ProductionResultKey }
Invoke-RestMethod 'http://127.0.0.1:5165/api/work-orders/SAT-1001/production-totals' -Headers $headers
```

Simülatörün yerel SQLite dosyası varsayılan olarak `.erp-simulator/production-results.db` yolunda, uygulamanın içerik klasörü altında oluşturulur. Özel bir yol için `ConnectionStrings__Simulator` ayarlanabilir.

## Power BI veri kaynağı

Power BI için aynı .NET OEE hesaplayıcısı kullanılır. Son planı, duruşları, üretim bildirimlerini ve geçerli kalite adetlerini okuyan yenileme komutu, üç raporlama veri kümesini SQL Server’a tek işlemde yayımlar. Plan değişikliği veya ıskarta sonrası yeni veriyi almak için aşağıdaki yenileme komutunu Power BI yenilemesinden önce çalıştır.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project src/UretimTakibi.Infrastructure --startup-project src/UretimTakibi.Web
dotnet run --project src/UretimTakibi.Web -- --refresh-reporting
```

Uygulama hesabı veri yayımlar. SQL Server’da rapor için ayrılmış mevcut veritabanı kullanıcısını `reporting_reader` rolüne ekle. Örnekteki kullanıcı adını kendi rapor hesabınla değiştir.

```sql
ALTER ROLE [reporting_reader] ADD MEMBER [PowerBiReader];
```

Power BI Desktop’ta SQL Server bağlayıcısıyla **Import** seç. Rapor hesabına `db_datareader` veya yazma rolü verme. `reporting_reader`, aşağıdaki görünümleri okuyabilir. `dbo` tablolarına erişim sağlamaz.

| Görünüm | Satır düzeyi | İçerik |
|---|---|---|
| `reporting.ShiftOee` | Vardiya | Hat, Türkiye saatiyle vardiya tarihi, plan sürümü, sağlam ve ıskarta adetleri, süreler, OEE ve bileşenleri |
| `reporting.ShiftDowntimeByCause` | Vardiya ve duruş nedeni | Duruş sayısı, vardiyaya denk gelen süre ve üretim kaybı |
| `reporting.ShiftLotQuality` | Vardiya ve parça lotu | İş emri, lot, kalite durumu ve son geçerli adetler |

İki detay görünümünü `ShiftId` ile `ShiftOee` görünümüne bire çok ilişkiyle bağla. Süreler saniyedir. OEE ve bileşenleri oran olarak gelir. Yüzde biçimi seçildiğinde 0,76 değeri %76,00 görünür. `CalculatedAt` vardiyanın hesap anını, `RefreshStartedAt` ise üç görünümün ortak yenileme zamanını gösterir.

### Tek sayfalık vardiya raporu

Düzenlenebilir Power BI projesi [VardiyaOee.pbip](reporting/power-bi/VardiyaOee.pbip). Projeyi Power BI Desktop ile aç. `SqlServer` ve `SqlDatabaseName` parametreleri varsayılan yerel kurulumla eşleşir. Başka bir veritabanı kullanıyorsan Power Query’de bu iki parametreyi güncelle ve rapora ayrılmış salt okunur hesapla bağlan.

Uygulama hesabıyla `--refresh-reporting` komutunu çalıştırdıktan sonra Power BI’da **Yenile** seç. **Vardiya seç** alanında bir vardiya seçince OEE kartları o vardiyanın değerlerini gösterir. Masaüstünde son düzeni kaydetmek için **Dosya → Farklı Kaydet → Power BI Raporu (.pbix)** seçeneğini kullan.

[Tasarım brief’i](reporting/power-bi/TASARIM-BRIEFI.md) ekran düzenini ve kabul örneğini tarif eder. [Sentetik örnek CSV’ler](reporting/power-bi/ornek-veri) ile [tasarım önizlemesi](reporting/power-bi/onizleme.png) depoda bulunur. PBIP yenilemesinde kaynak olarak SQL Server kullanılır.

Uygulamanın görsel tasarımı sağlanacak şablon veya referansa göre şekillenecek.

### ERP özet raporu

[ErpOzet.pbip](reporting/power-bi/ErpOzet.pbip) dosyasını Power BI Desktop’ta aç. **ERP Operasyon** sayfasında açık satış ve satın alma siparişleri, stok rezervasyonları ve ERP üretim emirleri bulunur. **ERP Finans** sayfasında cari bakiye (borç eksi alacak) ve aktif banka hesaplarının para birimi bazında bakiyesi görünür. Miktarlar kendi ölçü birimiyle, banka bakiyeleri kendi para birimiyle gösterilir.

Migration, `reporting` şemasında altı ERP görünümü ve `reporting_erp_reader` veritabanı rolü oluşturur. SQL yöneticisi bu role rapora ayrılmış bir veritabanı kullanıcısı ekler. Uygulamadaki ERP rolleri SQL rapor rolünden bağımsızdır. Power Query’de `SqlServer` ve `SqlDatabaseName` parametrelerini ayarlayıp **Yenile** seç. ERP raporu güncel SQL görünümlerinden **Import** yapar. Finans verisi içerdiği için rapora ve Power BI Service semantik modeline erişimi yetkili kullanıcılarla sınırla.

```sql
ALTER ROLE [reporting_erp_reader] ADD MEMBER [PowerBiErp];
```

`PowerBiErp` önceden oluşturulmuş bir veritabanı kullanıcısının örnek adıdır. `pwsh -File scripts/Validate-PowerBiProject.ps1` komutu iki Power BI projesini kontrol eder.
