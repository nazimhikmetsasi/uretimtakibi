# Geliştirme durumu

## 14 Aralık 2026 — Paket 9.2, iş emri rezervasyonu ve üretim stoku

- Satıştan oluşturulan yeni iş emirlerinde atanmış vardiya sorumlusu üretim deposunu seçer. Operatörün ilk lot onayı, o anda geçerli ürün ağacındaki doğrudan bileşenleri hedef adet kadar ayırır. Yeterli serbest stok yoksa lot açılmaz. Başlamamış mevcut iş emirleri de depo seçilerek bu akışa alınabilir.
- Rezervasyon fiziksel bakiyeyi değiştirmez. Satış, transfer ve diğer çıkışlarda serbest stok dikkate alınır. MRP, devam eden rezervasyonlu iş emirlerinin hedefini bağlı satış talebinden ve ayrılmış miktarı başlangıç stokundan düşer.
- Kapanışta vardiya sorumlusu işçilik tutarını girer. İşlenen sağlam ve ıskarta adedi kadar bileşen tüketilir, kullanılmayan rezervasyon bırakılır ve kalite bekletmesindeki mamuller ayrılarak uygun sağlam adet stoğa girer. Birim maliyet, tüketilen bileşen maliyeti ile işçilik toplamının stoğa uygun sağlam adede bölünmesiyle hesaplanır.
- Sonradan girilen üretim ve kalite düzeltmeleri MES geçmişine kaydedilir. İş emri detayı stok farkını gösterir. Vardiya sorumlusu farkı onayladığında iade veya düzeltme hareketi yazılır. Maliyet, iş emrinin güncel verilerinden yeniden hesaplanır. Depo bakiyesi ürün bazındadır ve MES parça lotu geçmişi kendi ekranında izlenir.
- `AddWorkOrderInventoryLifecycle` migration'ı rezervasyonları, stok sürüm bilgisini ve kapanış maliyetini ekler. Doğrulama — 117 başarılı xUnit testi, EF model ve GitHub Actions biçim kontrolleri. Geçici SQL Server'da şema geçişi, yetersiz stok, eşzamanlı lot onayı, sabit BOM sürümü, kısmi tüketim, maliyet ve stok farkı doğrulandı.
- Sonraki adım Paket 9.3, hat bazında kapasite planlama.

## 14 Aralık 2026 — Paket 9.1, malzeme ihtiyaç hesabı (MRP)

- Onaylı, üretimdeki ve kısmen sevk edilmiş siparişlerin kalan miktarları teslim tarihine göre hesaplanır. Teslim tarihi boşsa sipariş tarihi kullanılır. Plan bitiş tarihi varsayılan olarak bugünden 30 gün sonradır ve geçmiş vadeli açık siparişler de hesaplanır.
- Hesap anındaki geçerli ürün ağaçları çok seviyeli açılır. Mamul, yarı mamul ve hammadde stokları aktif depolardan okunur. Aynı hammaddenin farklı BOM dallarındaki ihtiyacı birleştirilir. Paylaşılan bileşen döngü sayılmaz, gerçek döngü hesaplamada gösterilir. Ürün ağacı eksik dallar açık miktarlarıyla görünür.
- Temin Ayarları ekranında asgari alım miktarı ve takvim günü cinsinden temin süresi tanımlanır. Aynı hammadde için önceki önerilerden artan planlı miktar sonraki tarihlerin hesabına katılır. Temin süresi boşsa miktar önerisi yine görünür.
- Sonuçlar öneri niteliğindedir. Başlangıç arzı kayda geçmiş mevcut stoktan oluşur. Üretim rezervasyonu ve iş emri maliyetinin bağlanması Paket 9.2 kapsamındadır.
- Malzeme İhtiyaç Planı ve Temin Ayarları için yetkili roller `Supervisor` ve `Purchasing`. Kurulumda `AddMrpMaterialSettings` migration'ı uygulanır.
- Doğrulama — 114 başarılı xUnit testi, GitHub Actions biçim komutu ve EF model kontrolü. Geçici SQL Server'da önceki ürün kaydı, aktif BOM sürümü, kısmi sevk, aktif depo stoğu, eksik BOM, asgari alım ve temin tarihi doğrulandı. Örnek hesapta 25 kg brüt ihtiyaçtan 8 kg stok kullanıldı ve 17 kg net ihtiyaç için 20 kg alım önerildi.
- Sonraki adım Paket 9.2, iş emri başlangıcında BOM’a göre hammadde rezervasyonu ve üretim tamamlandığında stok hareketleri.

## 14 Aralık 2026 — Paket 8 tamamlandı, UBL-TR satış faturası taslağı

- Onaylı standart satış faturası detayından `TEMELFATURA / SATIS` profiliyle UTF-8 XML taslağı indirilir. Sipariş ve irsaliye referansları, vade, satır iskontosu, KDV grupları, birim kodları ve ödenecek tutar mevcut kayıtlardan üretilir.
- `AddCompanyDistrict` migration'ı firma kartına ilçe alanı ekler ve önceki firma kayıtlarını korur. Satıcı bilgileri `UblInvoice:Issuer` ayarından gelir. XML, 10 haneli VKN ile firmadan firmaya pozitif KDV oranlı satış senaryosunu kapsar.
- Doğrulama — 109 başarılı xUnit testi, GitHub Actions biçim komutu ve EF model kontrolü. Geçici SQL Server üzerinden onaylı satış faturası oluşturuldu. İndirilen sentetik XML, [GİB UBL-TR 1.2.1 paketindeki](https://ebelge.gib.gov.tr/efaturamevzuat.html) fatura XSD’sinden geçti. Belge imzasız demo taslağıdır.
- Sonraki adım Paket 9, üretim planlama (MRP).

## 14 Aralık 2026 — Paket 8, sevk planı ve irsaliye

- Sipariş kalemleri, depo ve sevk tarihi seçilerek plan kaydedilir. Açık planlar siparişin kullanılabilir miktarını azaltır. Plan iptali bu miktarı serbest bırakır. Stok çıkışı ve sevk edilen adet, fiilî sevk onayında aynı SQL işlemi içinde kaydedilir.
- Aynı plan isteği aynı kaydı döndürür. Yinelenen onay ikinci stok hareketi oluşturmaz. Yetersiz stokta tüm çıkışlar geri alınır ve plan açık kalır.
- Onaylanan sevkiyat için demo irsaliyesi PDF olarak indirilebilir. Alıcı, depo ve ürün bilgileri sevk kaydında saklanır. Eski sevkiyatlar için migration anındaki mevcut bilgiler kayda alınır.
- `AddShipmentPlanning` migration'ı plan tarihini, işlem bilgilerini, belge alanlarını ve tekil istek anahtarını ekler. Fatura formu, sevk edilen sipariş kalemlerini kalem kimliğine göre eşleştirir.
- Doğrulama — 107 başarılı xUnit testi, GitHub Actions biçim komutu ve EF model kontrolü. Geçici SQL Server'da şema geçişi, eşzamanlı plan/onay, yetersiz stokta geri alma, plan iptali ve PDF çıktısı doğrulandı.
- Paket 8'in sonraki adımı GİB UBL-TR satış faturası XML taslağı.

## 14 Aralık 2026 — Paket 8, satış siparişi ve MES bağlantısı

- Vardiya sorumlusu, yetkili olduğu bir hat ve açık vardiyayı seçerek onaylı sipariş kalemindeki kalan tam adet için iş emri oluşturabilir. Paket 8'de her sipariş kalemi en fazla bir MES iş emrine bağlanır. Aynı plan isteği mevcut emri döndürür.
- Sipariş detayında iş emri bağlantısı ve net sağlam adet gösterilir. Üretim bildirimleri, gerekçeli bildirim düzeltmeleri ve kesinleşmiş kalite ıskartası mevcut MES hesabından okunur. Sipariş ekranı üretim toplamını ayrıca saklamaz.
- `LinkSalesOrdersToMes` migration'ı eski iş emirlerini koruyan isteğe bağlı ilişki ve tekil indeks ekler. ERP simülatörünün mevcut iş emri alımı korunur.
- GitHub Actions Format Check hatasını üreten C# girinti ve boşluk farklılıkları giderildi. CI'ın `dotnet format --verify-no-changes --no-restore` komutu yerelde geçti.
- Doğrulama — 104 başarılı xUnit testi. Geçici SQL Server'da Paket 8 şemasından geçiş, erişim yetkisi, eşzamanlı tekrar, MES bildirimi ve düzeltmesinin satışa yansıması ile ERP iş emri alımı doğrulandı.
- Sonraki adım ayrı sevk planı ve irsaliye çıktısı. Ardından GİB UBL-TR XML taslağı.

## 14 Aralık 2026 — Paket 8, satış ve sevkiyat çekirdeği

- Teklif oluşturma ve düzenleme, ayrı kullanıcıyla sipariş onayı, siparişten kısmi veya tam sevk ve satış faturası ekranları eklendi. Depo, müşteri, mamul ve miktar kontrolleri servis katmanında çalışıyor.
- Sevkiyat, stok çıkışı ve sipariş miktarları aynı SQL işlemi içinde kaydediliyor. Fatura onayı cari alacakla birlikte kaydediliyor. Kısmi fatura tek başına siparişi kapatmıyor.
- Satış ekranları `Sales` ve `Supervisor` rollerine açık. Onay işlemleri `Supervisor` rolüne bağlı. Geliştirme ortamında `satis` demo kullanıcısı tanımlanıyor.
- `AddSales` migration'ı altı satış tablosu oluşturuyor. EF Core'un keşfedemediği mevcut ürün/BOM migration'ına bağlam ve migration tanımlayıcıları eklendi.
- Doğrulama — proje klasöründe 0 derleme hatası ve 101 başarılı xUnit testi. NuGet, mevcut ASP.NET Core Identity 10.0.15 bağımlılıkları için dört güvenlik uyarısı bildirdi (NU1902 ve NU1903). Geçici SQL Server veritabanında Paket 7 → Paket 8 geçişi, kayıt korunumu, teklif güncelleme, kısmi sevk, çok satırlı sevkte geri alma, eşzamanlı sevk ve tek seferlik cari kayıt doğrulandı.
- Paket 8'in kalan plan maddeleri — sipariş kaleminden MES iş emri oluşturma ve tamamlanan adedi siparişe yansıtma, ayrı sevk planı/irsaliye çıktısı ve GİB UBL-TR XML taslağı. Sonraki geliştirme adımı MES bağlantısı.

## 14 Aralık 2026 — Paket 7, satın alma modülü

- Domain: PurchaseOrder, PurchaseOrderLine, GoodsReceipt, GoodsReceiptLine, PurchaseInvoice, PurchaseInvoiceLine entity'leri (`erp.` şeması). PurchaseOrderStatus, QualityCheckStatus, InvoiceStatus enum'ları.
- Application: PurchasingService — sipariş CRUD (taslak/onay/iptal), mal kabul (kalite kontrol + stok hareketi), fatura (KDV hesabı + cari borçlandırma). IPurchasingRepository interface (21 metot). 10 DTO record.
- İş kuralları: Boş satır reddi, tedarikçi tip doğrulaması, kendi siparişini onaylayamama (dual approval), sadece onaylı siparişe mal kabul, red edilen kabulde stok hareketi yok, sipariş durumu otomatik güncelleme (kısmi/tam teslim), fatura no tekrar reddi, fatura onayında cari borçlandırma.
- Infrastructure: PurchasingMapping (Fluent API, erp. şeması, 6 tablo), SqlPurchasingRepository. ProductionDbContext'e PurchasingMapping eklendi.
- Web: PurchasingController (14 action), 7 Razor view: Orders, OrderDetails, OrderEdit, Receipts, ReceiptCreate, ReceiptDetails, Invoices, InvoiceCreate, InvoiceDetails. PurchaseOrderPdfGenerator (QuestPDF A4).
- DI: Program.cs'e IPurchasingRepository, PurchasingService, QuestPDF Community lisans.
- Sidebar'a Satın Alma linki eklendi (masaüstü + mobil, shopping_cart ikonu).
- 16 xUnit testi: sipariş oluşturma, boş satır reddi, müşteriye sipariş reddi, güncelleme, onay, self-approval reddi, iptal, mal kabul, onaysız siparişe kabul reddi, red kalite stok yok, stok hareketi doğrulama, sipariş tamamlama, fatura oluşturma, boş satır reddi, duplicate no reddi, fatura onay + cari borçlandırma.
- Build 0 hata 0 uyarı, 85 test 0 fail.
- EF migration: AddPurchasing.
- Sonraki adım: Canlı doğrulama ve demo veri ekleme.

## 14 Aralık 2026 — Paket 6.3, depo ve stok hareketi

- Domain: Warehouse, StockMovement, StockBalance, PendingStockMovement entity'leri, StockMovementType ve PendingMovementStatus enum'ları (`erp.` şeması). Product'a MinStockLevel eklendi.
- Application: StockService — depo CRUD, stok hareketi (giriş/çıkış), ağırlıklı ortalama maliyet, depo transferi (çift kayıt), minimum stok altı sorgusu, MES yarı otomatik entegrasyonu (pending oluşturma/onay/red). IStockRepository interface (16 metot).
- Infrastructure: StockMapping (Fluent API, erp. şeması), SqlStockRepository. ProductionDbContext'e StockMapping ve MinStockLevel precision eklendi.
- Web: WarehousesController (6 action), StockController (9 action). 6 Razor view: Warehouses/Index-Details-Edit, Stock/Balances-Movements-Pending. Sidebar'a Depolar ve Stok linkleri eklendi (masaüstü + mobil).
- DI: Program.cs'e IStockRepository ve StockService registration.
- 14 xUnit testi: depo CRUD, duplicate kod reddi, boş kod validasyonu, giriş/çıkış bakiye güncelleme, ağırlıklı ortalama hesabı, yetersiz stok reddi, transfer çift kayıt, aynı depo transfer reddi, pending onay/red, minimum stok altı sorgusu.
- Build 0 hata, 69 test 0 fail.
- EF migration oluşturulmadı (DB bağlantı dizesi gerekli).
- Sonraki adım: Migration oluşturma ve canlı doğrulama.

## 11 Aralık 2026 — Paket 6.2, ürün kartı genişletme ve BOM

- Mevcut Product entity'sine tip (hammadde/yarı mamul/mamul), birim (adet/kg/metre), ağırlık, kategori, barkod ve birim maliyet alanları eklendi. Mevcut MES kayıtları mamul/adet olarak korundu.
- Domain: ProductType, ProductUnit enum'ları. BomHeader, BomLine entity'leri (`erp.` şeması).
- Application: ProductService — ürün CRUD, BOM oluşturma/sürümleme, döngü kontrolü, recursive maliyet hesabı. IProductRepository interface.
- Infrastructure: ProductMapping (erp.BomHeaders, erp.BomLines), SqlProductRepository, Product tablosuna yeni kolonlar. Migration: AddProductExtensionsAndBom.
- Web: ProductsController (6 action), 3 Razor view (Index tablo+filtre, Details ürün kartı+BOM+maliyet, Edit form+BOM oluşturma).
- Sidebar'a ERP bölümüne Ürünler menü linki eklendi (masaüstü + mobil).
- 11 xUnit testi: oluşturma, duplicate kod/barkod reddi, güncelleme, BOM oluşturma, sürümleme, hammaddeye BOM reddi, döngüsel BOM reddi, tek seviye maliyet, iç içe maliyet, boş kod validasyonu.
- Build 0 hata, 56 test 0 fail.
- Sonraki adım: Paket 6.3 (depo ve stok hareketi).

## 11 Aralık 2026 — Paket 6.1, ERP firma ve cari hesap kartı

- ERP modülü başlatıldı. Firma kartı (müşteri/tedarikçi/her ikisi), yetkili kişi yönetimi ve cari hesap altyapısı tamamlandı.
- Domain: Company, CompanyContact, CariAccount, CariTransaction entity'leri (`erp.` şeması).
- Application: CompanyService — CRUD, aktif/pasif, yetkili ekleme/silme, validasyon. ICompanyRepository interface.
- Infrastructure: SqlCompanyRepository, CompanyMapping (EF Fluent API), `erp.` schema. Migration: AddCompanyModule.
- Web: CompaniesController (7 action), 3 Razor view (Index tablo+filtre, Details firma kartı+cari+yetkililer, Edit form).
- Sidebar'a ERP bölüm başlığı ve Firmalar menü linki eklendi (masaüstü + mobil).
- DI: Program.cs'e CompanyService ve ICompanyRepository registration.
- 5 xUnit testi geçti: oluşturma, duplicate kod reddi, güncelleme, yetkili ekleme/silme, boş kod validasyonu.
- UI: Mevcut Tailwind tasarım sistemiyle uyumlu. Firma tipi ve durum badge'leri, cari bakiye renk kodlaması, yetkili kartları.
- Sonraki adım: Paket 6.2 (ürün kartı genişletme + BOM) veya Paket 6.3 (depo ve stok hareketi).

## 11 Aralık 2026 — Arayüz tasarımı (Tailwind harmonizasyonu)

- 8 ana Razor view + 5 partial view Tailwind CSS ile yeniden tasarlandı.
- Tasarım sistemi: primary #1E3A5F, background #F8FAFC, accent #F59E0B, success #0C875E, danger #D83D3D.
- Font: Mulish (display), Instrument Sans (body), Source Code Pro (mono). Material Symbols Outlined ikonları.
- Koyu sidebar (#1E293B) + açık içerik alanı. Responsive: masaüstü ve mobil uyumlu.
- Dönüştürülen view'lar: Login, Orders/Index, Orders/Details, Shifts/Index, Shifts/Oee, Quality/Index, Trace/Index, _Layout.
- Dönüştürülen partial'lar: _DowntimeCause, _BreakInputs, _PlanBreaks, _LotAdjustments, _ReportHistory.
- Build 0 hata.

## 10 Aralık 2026 — Paket 2, sac lotu blokajı ve kalite incelemesi

- Paket 1’in son doğrulanan commit’i `07cb866`. Bildirim düzeltmesi, eksik bildirim ve iş emri kapanışı çalışıyor.
- Kalite sorumlusu sac lotunu gerekçesiyle bloke eder. Bloke sac için yeni üretim kaydı reddedilir. Yalnızca o sacla üretilip bildirimi bulunan parça lotları kalite inceleme listesine girer.
- Kalite sorumlusu etkilenen lotu, iş emrini, üretim bildirimlerini ve bekleme süresini görür. Karantina ya da serbest bırakma kararı, gerekçesiyle kaydedilir. Karar lot izlenebilirliğinde görünür.
- Blokaj öncesi gerçekten üretilmiş ve sonradan bildirilen lot, ilk inceleme yoksa bir kez inceleme listesine girer. Mevcut karar geçmişi korunur.
- Doğrulama: 15/15 xUnit testi geçti. Geçici SQL Server veritabanında sac blokajı, kapsam dışı lot, operatör yetki reddi, karantina onayı ve geçmiş bildirim uçtan uca doğrulandı. Graphify kaynak kodla yenilendi.
- EF Core migration `20261210061256_MaterialLotQualityReview`. Yerel demo açılmadan önce README’deki veritabanı güncelleme adımını çalıştır.
- Bu dilimin commit ve push işlemlerini proje sahibi yapacak.
- Sıradaki dilim, doğrudan parça lotu blokajı ve kesin ıskarta kararını üretim kayıtlarına yansıtma.

## 10 Aralık 2026 — Paket 2, doğrudan parça lotu blokajı ve kesin ıskarta

- Sac lotu blokajı ve kalite incelemesi `66ec32c` commit’iyle tamamlandı.
- Kalite sorumlusu iş emrinin lot bölümünde parça lotunu gerekçeli karantinaya alabilir. Yeni üretim bildirimi o parça lotunda reddedilir. Sac lotu kullanılabilir durumdaysa ayrı bir parça lotuyla üretime devam edilir.
- Kesin ıskarta, karantina altında ilgili üretim bildiriminin sağlam adedinden hatalıya aktarılır. 98 sağlam + 2 hatalı ve 3 ek ıskarta örneğinin sonucu 95 sağlam + 5 hatalıdır. Üretim zamanı, vardiya ve ilk bildirim referansı korunur.
- Kesinleşen ıskarta, bildirim sürümü, kullanıcı ve gerekçeyle kaydedilir. Tekrar gönderim çift sayılmaz. Sonraki operatör düzeltmesi kalite kararını korur.
- Doğrulama: 18/18 xUnit testi geçti. SQL Server MVC testi önceki sürümde yazılmış bildirimin migration sonrası korunduğunu, yetki kontrolünü, lot blokajını, kesin ıskartayı ve aynı sacla yeni parça lotuna devamı doğruladı. Graphify AST güncellendi.
- Migration `20261210063202_PartLotBlockAndQualityScrap`. Mevcut demo veritabanı için README’deki güncelleme adımı geçerlidir.
- Bu dilimin commit ve push işlemlerini proje sahibi yapacak.
- Sıradaki görev Paket 3’ün ilk dilimi olan vardiya planı, planlı molalar ve duruş kaydı. Vardiya şablonundan açma, gerekçeli istisna, duruşu başlatma ve bitirme, neden kaydı ve süre çakışması kontrolleri OEE hesabına temel oluşturacak.

## 10 Aralık 2026 — Paket 3, vardiya planı ve duruş kaydı

- Başlangıç commit’i `794e0ae`. Vardiya sorumlusu hat için yeniden kullanılabilen saat ve mola şablonu oluşturur. Bir şablondan yeni vardiya açabilir veya iş emrine bağlı mevcut vardiyaya plan verebilir.
- Atanmış sorumlu planı gerekçeyle düzeltir. Eski ve yeni saatler, molalar, işlem zamanı ve kullanıcı geçmişte saklanır. Açık iş emri bulunan vardiya kapatılamaz. Planlanan bitişi geçen vardiya kapanınca da yetkili plan düzeltmesi yapılabilir.
- Operatör hat duruşunu nedenle başlatır, açık duruşu bitirir veya unutulan kaydı gerçek zaman aralığı ve gerekçeyle sonradan ekler. Çakışan duruşlar reddedilir. Gece yarısını aşan plan ve duruş ilgili iki tarihte görünür.
- Doğrulama: 22/22 xUnit testi geçti. Derlemede uyarı veya hata yok. Geçici SQL Server veritabanında önceki sürümden yükseltme, mevcut lot izinin korunması, plan ve mola kaydı, yetki ve kapanış kontrolü, kapanış sonrası plan geçmişi, aynı hatta eşzamanlı duruş başlangıcı ve geceyi aşan eksik duruş doğrulandı.
- EF Core migration `20261210064751_ShiftPlansAndDowntime`. Mevcut demo veritabanı için README’deki yerel güncelleme adımını uygula.
- Vardiya planı ve duruş kaydı `02945b5` ile kaydedildi. Commit ve push işlemlerini proje sahibi yürütür.
- Sıradaki adım, sonradan girilenler dahil her üretim bildirimini üretimin gerçekleştiği saate göre vardiyaya bağlamak. Vardiya ekranında kullanılabilirlik, performans, kalite ve OEE ayrı gösterilecek. Mola ile duruş kesişiminde yalnızca planlanan üretim süresindeki kayıp hesaba katılacak. Elle hesaplanan %76,00 ve kalite ıskartası sonrasındaki %75,98 kabul senaryoları doğrulanacak.

## Arayüz tasarımı hazırlığı

- Arayüz tasarımı gereken aşamaya geldiğimizde Codex proje sahibine haber verir. O aşamada ihtiyaç duyulan ekranları ve önceliklerini mevcut iş akışlarına göre belirler.
- Codex, proje sahibinin ekranları hazırlamak için kullanacağı ayrıntılı bir tasarım promptu veya PDF brief hazırlar. Her ekran için kullanıcı rolünü, amacı, gösterilecek alanları, ana işlemleri, durumları ve masaüstü ile telefon düzenini tarif eder. Hedef modern, premium, kurumsal ve responsive bir arayüzdür.
- Proje sahibi brief'e göre ekranları hazırlar veya uygun bir şablon ya da görsel referans paylaşır. Codex, paylaşılan çalışmayı mevcut uygulamaya uyarlar.

## 10 Aralık 2026 — Paket 3, üretim bildiriminin vardiya bağlantısı

- Başlangıç commit’i `02945b5`. Her yeni bildirim, hatta üretim saatini kapsayan son vardiya planına bağlanır. Vardiya bitişi sonraki vardiyanın başlangıcıysa sınır anı sonraki vardiyaya aittir.
- İş emri ve açık kasa, önceki vardiya kapansa da yeni vardiyada devam eder. Normal bildirim formu vardiya değiştiğinde yeniden onay ister. Aynı isteğin tekrarında önceki vardiya ve adetler korunur.
- Eksik bildirim üretimin gerçekleştiği saate gider. Kapanan vardiyada geçmiş giriş ve düzeltmeyi o vardiyaya atanmış sorumlu yapar. İş emri ve izlenebilirlik ekranı her bildirimin vardiyasını gösterir.
- Hat için henüz hiçbir vardiya planlanmadıysa demo iş emrinin mevcut vardiyası kullanılır. Hat planlandıktan sonra vardiya boşluklarında yeni bildirim reddedilir. Önceki kayıtların vardiya bağlantısı korunur.
- Doğrulama: 24/24 xUnit testi geçti. Derlemede uyarı veya hata yok. Geçici SQL Server veritabanında eski bildirim, plan boşluğu, açık kasayla vardiya değişimi, eski form, tekrar gönderim, yetkili geç giriş ve izlenebilirlik doğrulandı. EF Core modelinde yeni migration gerektiren fark bulunmadı.
- Sıradaki görev vardiya bazında OEE. Planlı molalar ve duruşların kesişimi hesaba katılacak. Kullanılabilirlik, performans, kalite ve OEE ayrı gösterilecek. Elle hesaplanan örnek vardiyada %76,00 ve üç ek ıskarta sonrasında %75,98 sonuçları doğrulanacak.

## 10 Aralık 2026 — Paket 3, vardiya OEE hesabı ve ekranı

- Başlangıç commit’i `8c27c6c`. Vardiya sorumlusu planlı vardiyanın OEE raporunu açabilir. Plan sürümü, kullanılabilirlik, performans, ağırlıklı kalite ve adet bazında sağlam oranı görünür.
- Mola süreleri planlanan üretim süresinden çıkarılır. Gece yarısını veya vardiya sınırını geçen duruşun yalnızca vardiyadaki üretim süresine denk gelen kısmı kayıp sayılır. Duruş nedeni ve lot bağlantıları rapordan izlenir.
- Performans ve kalite iş emrinde saklanan ideal çevrim sürelerini kullanır. Son kesin ıskarta ve geçerli plan düzeltmeleri rapora yansır. Zaman veya çevrim süresi uyuşmazlığı inceleme için işaretlenir.
- Doğrulama: 29/29 xUnit testi geçti. SQL Server ve MVC üzerinden el hesabındaki %76,00, üç ek kesin ıskarta sonrası %75,98 ve kapanış sonrası mola düzeltmesiyle %77,70 görüldü. Rapor yetkisi ve mola-duruş kesişimi doğrulandı. Mevcut migration ile uyumlu.
- Paket 3 tamamlandı. Sıradaki görev Paket 4’ün ilk dilimi olan ERP simülatöründen HTTP ile iş emri alma. Aynı dış emir numarasıyla tekrar gelen istek tek emirle eşleşmeli. Farklı içerik taşıyan tekrar çakışma dönmeli.

## 10 Aralık 2026 — Paket 4, ERP iş emri alımı

- Başlangıç commit’i `b88f218`. ERP simülatörü JSON ile iş emri gönderir. İlk gönderim HTTP 201 ile emir açar. Aynı içerik HTTP 200 ve aynı emir kimliğini döndürür. Değişen hat, ürün, vardiya veya hedef adet HTTP 409 ile reddedilir.
- API, ayrı ERP anahtarı kullanır. Geçerli hat, ürün ve açık vardiya seçilir. Ürünün ideal çevrim süresi iş emrine kopyalanır. ERP emri normal üretim ekranından açılır ve üretim bildirimi alır.
- Doğrulama: 35/35 xUnit testi geçti. SQL Server ve HTTP testinde önceki veritabanından yükseltme, operatör üretim akışı, anahtar doğrulaması, beş eşzamanlı aynı gönderim ve iki farklı hattın aynı dış emir numarasını kullanma yarışı doğrulandı.
- Migration `20261210135240_ErpWorkOrderIntake`. Yerel kurulum ve gönderim örneği README’de.
- Sıradaki görev üretim bildirimi, eksik bildirim ve adet düzeltmesiyle ERP gönderim kaydını aynı SQL işlemi içinde oluşturmak. Sonraki dilimde bekleyen gönderimler tekrar denenecek ve ERP simülatörü bildirim sürümlerini tekilleştirecek.

## 11 Aralık 2026 — Paket 4, ERP üretim sonuçları kuyruğu

- Başlangıç commit’i `629c7ec`. ERP emrindeki yeni ve eksik üretim bildirimleri, adet düzeltmeleri ve kesin kalite ıskartası, kendi işleminde bir ERP gönderim kaydı oluşturur.
- Kuyruk bir bildirimin her sürümündeki tüm sağlam ve ıskarta adetlerini saklar. Bildirim kimliği ve sürüm birlikte tekildir. Aynı istek tekrar geldiğinde ek satır oluşmaz. İş emri ekranında ilgili sürümün beklediği görülür.
- Migration `20261211051253_ErpProductionOutbox`, önceki ERP bildirimlerinin son geçerli sürümünü kuyruğa alır. Yerel kurulum için README’deki veritabanı güncellemesini uygula.
- Doğrulama: 37/37 xUnit testi geçti. Geçici SQL Server veritabanında eski sürümden yükseltme, önceki bildirimin güncel adetleri, kuyruk yazım hatasında işlemin geri alınması, tekrar gönderim ve ekrandaki bekleme durumu doğrulandı.
- Sıradaki görev, kuyruk kayıtlarını arka planda ERP simülatörüne HTTP ile göndermek. Bağlantı kesilince tekrar denenecek. Simülatör aynı bildirimin aynı sürümünü çift saymayacak ve geç gelen eski sürüm güncel adetleri ezmeyecek.

## 11 Aralık 2026 — Paket 4, ERP gönderimi ve kesinti toleransı

- Başlangıç commit’i `ac07f29`. Fabrika uygulaması SQL kuyruğundan bekleyen sürümü geçici olarak sahiplenir, HTTP ile yollar ve aynı bildirim ile sürüm için geçerli teyit geldiğinde gönderildi olarak işaretler. Bağlantı veya teyit hatası artan aralıklarla yeniden denenir.
- Ayrı çalıştırılan ERP simülatörü teslim alınan sürümleri SQLite dosyasında saklar. Aynı sürüm aynı içerikle tekrar geldiğinde sonuç değişmez. Geç gelen eski sürüm, en yeni adetleri ezmez. Aynı sürüm farklı içerikle gelirse HTTP 409 döner.
- Operatör ekranı bekleyen, tekrar denenecek ve gönderilmiş durumlarını gösterir. Simülatör API üzerinden tek bildirimin son sürümünü ve emir toplamını verir.
- Doğrulama: 40/40 xUnit testi geçti. SQL Server, HTTP ve SQLite ile ERP kapalıyken üretim, ERP sonucu kaydettikten sonra yanıt kaybı, çift sayımı önleme, eski sürümün sonradan gelmesi, kalite revizyonu, yetki ve simülatörün yeniden başlatılması doğrulandı.
- Fabrika migration’ı `20261211052213_ErpDispatchRetry`. Simülatör kendi SQLite migration’ını başlangıçta uygular. Çalıştırma ve API örnekleri README’de.
- Sıradaki geliştirme Paket 5’in ilk adımı. Power BI’ın okuyacağı SQL Server raporlama görünümlerini, okuma yetkisini ve vardiya OEE raporunun veri kaynağını hazırlamak.

## 11 Aralık 2026 — Paket 5, Power BI veri kaynağı

- Başlangıç commit’i `76b7f09`. Uygulamanın mevcut OEE hesaplayıcısı vardiya özetini, duruş nedeni toplamlarını ve lotun kalite durumunu üretir. `--refresh-reporting` komutu üç veri kümesini SQL Server’a tek işlemde yayımlar.
- `reporting.ShiftOee`, `reporting.ShiftDowntimeByCause` ve `reporting.ShiftLotQuality` görünümleri `ShiftId` ile ilişkilendirilir. `reporting_reader` rolü görünümleri okuyabilir. Üretim tablolarını okuyamaz ve raporlama şemasına yazamaz.
- Doğrulama: 40/40 xUnit testi geçti. SQL Server’da %76,00 başlangıç OEE’si ve plan düzeltmesi sonrasındaki %77,70 uygulamayla eşleşti. Duruşun mola ile kesişimi, karantinadaki lotun düzeltilmiş adetleri, yeniden yayın, başarısız yayın sonrası önceki verilerin korunması ve rapor rolü doğrulandı.
- Migration `20261211053146_PowerBiReporting`. Power BI yenilemesinden önce uygulama hesabıyla raporlama yayın komutunu çalıştır. Kurulum, rapor hesabı ve kaynak alanları README’de.
- Sıradaki görev Power BI Desktop’ta bu üç görünümü içe alarak tek sayfalık vardiya raporunu, PBIX dosyasını ve önizlemesini hazırlamak.

## 11 Aralık 2026 — Paket 5, tek sayfalık Power BI projesi ve tasarım brief’i

- Başlangıç commit’i `0afbece`. `reporting/power-bi/VardiyaOee.pbip`, OEE, duruş ve lot kalite görünümlerini içe alan tek sayfalık düzenlenebilir Power BI projesi. SQL sunucu ve veritabanı Power Query parametreleridir. Oranlar yalnızca seçili bir vardiya için gösterilir.
- Tasarım promptu ve sentetik önizleme aynı klasörde. Örnek CSV’lerde üç ek ıskarta sonrası 10.257 sağlam, 543 ıskarta, %75,98 OEE ve 45 dk üretim kaybı gösterilir.
- Power BI JSON dosyaları yayımlanan şemalara göre doğrulandı. Microsoft Tabular Object Model, üç tabloyu, iki ilişkiyi ve on iki ölçüyü yükledi. Power BI Desktop kurulumu bu ortamda bulunmadığı için Desktop içinde SQL yenilemesi, ekran doğrulaması ve PBIX kaydı bekliyor.
- Tasarım akışında proje sahibi brief’e göre son görsel düzeni oluşturur. Sıradaki teknik geliştirme GitHub Actions ile CI ve tekrarlanabilir doğrulama.

## 11 Aralık 2026 — Paylaşılan Power BI tasarımının uyarlanması

- Stitch arşivindeki masaüstü ve telefon taslakları, mevcut `VardiyaOee.pbip` projesine yerel Power BI görselleriyle uyarlandı. Arşivdeki PNG depodaki sentetik tasarım önizlemesi olarak kullanıldı.
- Vardiya seçici, başlık, renkler, telefon yerleşimi, lot durum biçimlendirmesi, seçimsiz vardiya mesajı ve vardiya süre özeti eklendi. SQL veri kaynağı, vardiya ilişkileri ve uygulamanın OEE hesapları kullanılmaya devam ediyor.
- Doğrulama: 33 Power BI tanımı şemalara uydu. 13 görselin masaüstü ve telefon yerleşimi ile filtre etkileşimleri kontrol edildi. Microsoft Tabular Object Model üç tabloyu, iki ilişkiyi ve 22 ölçüyü yükledi.
- Power BI Desktop’ta canlı yenileme ve PBIX kaydı bekliyor. Sıradaki teknik görev GitHub Actions ile otomatik derleme ve testler.

## 11 Aralık 2026 — GitHub Actions CI pipeline

- `.github/workflows/ci.yml` ile `main` dalına push ve PR tetikli CI oluşturuldu. Üç paralel job: derleme ve test, format kontrolü, Power BI doğrulama.
- `global.json` .NET 10 SDK’yı sabitler. NuGet paketleri `actions/cache` ile önbelleklenir. Eşzamanlılık grubu aynı PR’da yeni push gelince eski çalışmayı iptal eder.
- Build adımı `/p:TreatWarningsAsErrors=true /p:NuGetAudit=false` ile çalışır. Kod uyarıları hataya dönüşür; NuGet güvenlik denetimleri ayrı tutulur.
- xUnit v3 `dotnet run` ile çalıştırılır, TRX sonuçları artifact olarak saklanır (30 gün). 40/40 test yerelde geçti.
- `scripts/Validate-PowerBiProject.ps1` Power BI PBIP projesinin JSON bütünlüğünü, model.bim tablo/ilişki/ölçü sayısını, sayfa ve görsel tamlığını doğrular. pwsh 7+ gerektirir.
- `dotnet format` mevcut koddaki boşluk farklarını düzeltti (12 dosya, yalnızca whitespace).
- Doğrulama: Build 0 uyarı/0 hata, 40/40 test, format kontrolü ve TRX çıktısı yerelde teyit edildi. Power BI doğrulama scripti yerel pwsh 7 kurulumu olmadığından CI’da test edilecek.
- Bu dilimin commit ve push işlemlerini proje sahibi yapacak.

## 11 Aralık 2026 — Arayüz tasarımı (Tailwind harmonizasyonu)

- Lovable React uygulamasının ekran görüntüleri ve Stitch HTML/CSS tasarım sistemi arşivi iki kaynak olarak harmanlandı. Tailwind CSS CDN, Google Fonts (Mulish, Instrument Sans, Source Code Pro) ve Material Symbols Outlined ikonları `_Layout.cshtml`’e eklendi.
- Koyu sidebar (#1E293B) ve açık içerik alanı (#F8FAFC) kombinasyonu tüm ekranlarda uygulandı. Rol bazlı navigasyon (Operator, Supervisor, Quality) sidebar’da gösteriliyor. Mobil alt tab çubuğu ve slide-out sidebar desteği eklendi.
- Dönüştürülen 8 ekran: Login (iki sütunlu split), İş Emirleri (KPI kartları + card grid), İş Emri Detay (KPI + form + lot tablosu), Vardiyalar (filtre + duruş + plan kartları), OEE Raporu (5 KPI + süre/duruş/lot tabloları), Kalite İnceleme (sac lotu kartları + parça lotu inceleme), İzlenebilirlik (arama + bilgi kartları + bildirim tablosu), Layout (global sidebar + header + mobile nav).
- Tasarım sistemi renkleri: primary #1E3A5F, accent #F59E0B, success #0C875E, danger #D83D3D. Status badge’leri: Açık (mavi), Kapalı (gri), Hedef ulaşıldı (yeşil), Karantinada (kırmızı).
- Doğrulama: Build 0 hata. `http://localhost:5050` üzerinde Login, İş Emirleri ve sidebar demo verisiyle doğrulandı. SQL Express ve Development ortamıyla çalışıyor.
- Kalan: `_LotAdjustments`, `_BreakInputs`, `_DowntimeCause`, `_PlanBreaks`, `_ReportHistory` partial view’ları Tailwind’e çevrilecek.
- Bu dilimin commit ve push işlemlerini proje sahibi yapacak.
