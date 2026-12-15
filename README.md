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

## İlk akışı dene

1. `operator` ile giriş yapıp `UE-024` emrini aç. `SAC-012` seçip onayla. `PL-UE-024-001` oluşur.
2. 120 sağlam ve 3 hatalı parça kaydet. Ardından `SAC-013` seçip yeni lotu onayla.
3. `vardiya` ile giriş yap. İzlenebilirlik ekranında `PL-UE-024-001` ile ara. Kaynak `SAC-012`, iş emri ve bildirim adetleri görünür.

```powershell
dotnet run --project tests/UretimTakibi.Tests
```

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

## ERP modülleri

Paket 6–11 ile tam ERP altyapısı tamamlandı. Tüm modüller `erp.` şemasında çalışır.

| Modül | Açıklama |
|---|---|
| Firma ve cari hesap | Müşteri/tedarikçi kartı, yetkili kişi, cari hesap ve hareket |
| Ürün ve BOM | Ürün kartı (hammadde/yarı mamul/mamul), birim, BOM reçetesi, maliyet hesabı |
| Depo ve stok | Depo yönetimi, stok hareketi, transfer, ağırlıklı ortalama maliyet, minimum stok |
| Satın alma | Sipariş, mal kabul (kalite kontrol), fatura, cari borçlandırma |
| Satış ve sevkiyat | Sipariş, sevkiyat (stok çıkışı), fatura, cari alacaklandırma |
| Üretim planlama (MRP) | MRP hesaplama, üretim emri yaşam döngüsü, kapasite planı |
| Finans | Tahsilat/ödeme, çek/senet takibi, banka hesapları, cari ekstre, vade takibi |
| Yönetici paneli | 8 KPI kartı, Chart.js grafikleri, stok uyarıları |

### Demo kullanıcılar ve roller

Demo verisi etkinleştirildiğinde aşağıdaki kullanıcılar oluşur. Hepsi `Demo:Password` ile giriş yapar.

| Kullanıcı | Rol | Erişim |
|---|---|---|
| yonetici | Yönetici | Tüm modüller + dashboard |
| operator | Operator | Üretim bildirimi |
| vardiya | Supervisor | Vardiya, OEE, dashboard |
| kalite | Quality | Kalite inceleme |
| satis | Satış | Satış, firmalar, ürünler, stok |
| satinalma | Satın Alma | Satın alma, firmalar, ürünler, stok |
| muhasebe | Muhasebe | Finans, firmalar, ürünler, stok |
| planlama | Üretim Planlama | MRP, firmalar, ürünler, stok |

### Dark mode

Sağ üst köşedeki ay/güneş ikonuna tıkla. Tercih tarayıcıda saklanır.

### Power BI ERP raporlama view'ları

ERP verileri için 7 SQL view `reporting` şemasında oluşur. Power BI Desktop'ta DirectQuery veya Import ile bağlan.

| View | İçerik |
|---|---|
| `reporting.vw_SalesOrderSummary` | Satış sipariş özeti (müşteri, tutar, sevk) |
| `reporting.vw_PurchaseOrderSummary` | Satın alma sipariş özeti (tedarikçi, tutar, teslim) |
| `reporting.vw_StockStatus` | Depo stok durumu, minimum altı uyarısı |
| `reporting.vw_CariBalance` | Cari hesap bakiyeleri |
| `reporting.vw_ProductionOrderSummary` | Üretim emri durumu ve tamamlanma yüzdesi |
| `reporting.vw_BankSummary` | Banka hesap bakiyeleri ve hareket toplamları |
| `reporting.vw_OverdueReceivables` | Vadesi geçen alacaklar |

## Production deployment

### Environment değişkenleri

| Değişken | Açıklama |
|---|---|
| `ConnectionStrings__Production` | SQL Server bağlantı dizesi |
| `Erp__InboundKey` | ERP iş emri API anahtarı (min 32 karakter) |
| `Erp__ProductionResultKey` | ERP sonuç gönderim anahtarı |
| `Erp__SimulatorUrl` | ERP simülatör adresi |
| `Demo__Seed` | `true` ise demo verisi yükle (production'da `false`) |
| `Demo__Password` | Demo kullanıcı parolası |

### Checklist

1. SQL Server veritabanı oluştur ve connection string ayarla
2. `dotnet ef database update` ile tüm migration'ları uygula
3. `Demo:Seed` = `false` yap (production'da demo verisi yükleme)
4. ERP anahtarlarını güvenli bir şekilde ayarla (user secrets veya environment)
5. HTTPS sertifikası yapılandır
6. `--refresh-reporting` ile Power BI view'larını yenile
7. `reporting_reader` rolüne Power BI hesabını ekle
