# ERP Geliştirme Planı

## Genel bakış

Mevcut MES uygulamasının (UretimTakibi) içine tam kapsamlı ERP modülleri eklenmesi.
Aynı solution, aynı veritabanı, ortak kullanıcı yönetimi. Pres hattı üretim senaryosu üzerinden gerçek iş mantığıyla geliştirilir.

**Stack:** .NET 10, ASP.NET Core MVC, EF Core + SQL Server, Razor + Tailwind CSS, xUnit v3

**Mimari:** Mevcut katmanlı yapı korunur (Domain → Application → Infrastructure → Web).
ERP entity'leri Domain'e, servisler Application'a, repository'ler Infrastructure'a eklenir.
Web katmanında ERP controller'ları ve view'ları ayrı klasörlerde tutulur.

---

## Modüller ve paketleme sırası

### Paket 6 — Temel tanımlar ve stok yönetimi

**Amaç:** Tüm modüllerin bağımlı olduğu temel kartlar ve stok altyapısı.

**6.1 — Firma ve cari hesap kartı**
- Firma kartı: unvan, vergi no, adres, telefon, e-posta, tip (müşteri/tedarikçi/her ikisi)
- Cari hesap: firma başına TL bakiye, borç/alacak toplamı
- Yetkili kişi listesi (ad, telefon, e-posta)
- Arama, filtreleme, sayfalama

**6.2 — Ürün kartı genişletme ve ürün ağacı (BOM)**
- Mevcut Product entity'sine ek alanlar: birim (adet/kg/metre), ağırlık, kategori, barkod
- Ürün tipi: hammadde, yarı mamul, mamul
- BOM (Bill of Materials): 1 mamul = N hammadde × miktar, iç içe olabilir (yarı mamul)
- BOM sürümleme: tarihle geçerlilik, eski BOM korunur
- Maliyet hesabı: BOM üzerinden hammadde maliyeti toplanır

**6.3 — Depo ve stok hareketi**
- Depo tanımı: kod, ad, konum, sorumlu
- Stok hareketi: giriş (alım, üretim, transfer-giriş), çıkış (satış, üretim tüketimi, transfer-çıkış, fire)
- Her hareket: tarih, belge no, depo, ürün, miktar, birim fiyat, referans (fatura/iş emri/transfer)
- Anlık stok: depo × ürün bazında miktar ve maliyet (FIFO veya ağırlıklı ortalama)
- Minimum stok uyarısı
- MES entegrasyonu: üretim bildirimi otomatik stok hareketi oluşturur (hammadde çıkış + mamul giriş)

### Paket 7 — Satın alma

**Amaç:** Hammadde tedarik süreci.

**7.1 — Satın alma siparişi**
- Tedarikçi seçimi, ürün, miktar, birim fiyat, teslim tarihi, KDV oranı
- Sipariş durumları: Taslak → Onaylandı → Kısmen teslim → Tamamlandı → İptal
- Sipariş PDF çıktısı (tedarikçiye gönderilebilir)

**7.2 — Mal kabul (İrsaliye)**
- Satın alma siparişine bağlı veya bağımsız mal kabul
- Depo seçimi, miktar kontrolü (siparişten fazla kabul uyarısı)
- Kabul sonrası otomatik stok giriş hareketi
- Kalite kontrol notu (kabul/ret/şartlı kabul)

**7.3 — Satın alma faturası**
- İrsaliyeye veya doğrudan siparişe bağlı fatura
- KDV hesabı, vade, ödeme planı
- Fatura onayında cari hesaba borç yazılır
- Fatura listesi, durum takibi

### Paket 8 — Satış ve sevkiyat

**Amaç:** Müşteri sipariş sürecinden faturaya kadar.

**8.1 — Müşteri siparişi**
- Müşteri, ürün (mamul), miktar, birim fiyat, teslim tarihi, KDV
- Durumlar: Teklif → Sipariş → Üretimde → Kısmen sevk → Sevk edildi → Faturalandı
- Siparişten iş emri oluşturma (MES'e bağlantı)
- Sipariş → ERP iş emri → MES üretimi → tamamlanan adet siparişe yansır

**8.2 — Sevkiyat (İrsaliye)**
- Siparişe bağlı sevk planı
- Depodan mamul çıkış hareketi
- Kısmi sevkiyat desteği
- Sevk irsaliyesi

**8.3 — Satış faturası**
- Sevkiyata veya doğrudan siparişe bağlı
- KDV, vade, iskonto
- Fatura onayında cari hesaba alacak yazılır
- E-fatura formatında XML üretimi (GİB UBL-TR yapısı, gönderim hariç)

### Paket 9 — Üretim planlama (MRP)

**Amaç:** Siparişten üretim ihtiyacına, üretimden stok hareketine tam döngü.

**9.1 — MRP hesabı**
- Müşteri siparişlerinden ihtiyaç → BOM patlatma → hammadde ihtiyacı
- Mevcut stok düşülür → net ihtiyaç
- Minimum sipariş miktarı ve temin süresi dikkate alınır
- MRP önerisi: hangi hammaddeden ne kadar, ne zaman sipariş verilmeli

**9.2 — İş emri yaşam döngüsü genişletme**
- Müşteri siparişi → iş emri oluşturma
- İş emri başladığında BOM'a göre hammadde rezervasyonu
- Üretim tamamlandığında: hammadde stoktan düşer, mamul stoka girer
- İş emri maliyeti: (tüketilen hammadde maliyeti + işçilik) = birim maliyet

**9.3 — Kapasite planlama (temel)**
- Hat bazında günlük/haftalık kapasite (saat)
- İş emri tahmini süre (hedef adet × ideal çevrim)
- Kapasite doluluk görünümü (Gantt benzeri basit görsel)

### Paket 10 — Finans ve cari hesap

**Amaç:** Temel muhasebe: borç/alacak, tahsilat, ödeme, banka.

**10.1 — Cari hesap hareketleri**
- Fatura → borç/alacak kaydı (otomatik)
- Manuel cari hareket (dekont, virman)
- Cari ekstre: tarih aralığı, hareket listesi, bakiye
- Vade takibi: vadesi geçen alacak/borç listesi

**10.2 — Tahsilat ve ödeme**
- Nakit, havale/EFT, çek, senet
- Çek/senet takibi: vade, durum (portföyde/tahsilde/karşılıksız)
- Kısmi tahsilat/ödeme
- Tahsilat → cari hesap bakiyesi otomatik güncellenir

**10.3 — Banka hesabı**
- Banka/şube/hesap tanımı
- Banka hareketi: giriş/çıkış, virman
- Banka bakiyesi, kasa bakiyesi

### Paket 11 — Dashboard ve raporlar

**Amaç:** Yönetici özet ekranı ve çapraz raporlar.

- Ana sayfa dashboard: günlük üretim, OEE trendi, bekleyen siparişler, stok uyarıları, vadesi geçen alacaklar
- Satış raporu: dönemsel, müşteri bazlı, ürün bazlı
- Stok raporu: envanter değeri, hareket özeti, minimum stok altındakiler
- Üretim raporu: hat bazlı verimlilik, fire oranı trendi
- Cari raporu: yaşlandırma analizi (30/60/90 gün)
- Power BI görünümlerine yeni raporlama tabloları eklenir

---

## İş akışı (uçtan uca senaryo)

```
Müşteri siparişi gelir
    → MRP: BOM patlatma → hammadde ihtiyacı hesaplanır
    → Stokta yoksa: satın alma siparişi → tedarikçi → mal kabul → stok giriş
    → İş emri oluşur → MES'e gönderilir
    → MES: vardiya planı → üretim → bildirim
    → Üretim tamamlanınca: hammadde stoktan düşer, mamul stoka girer
    → Sevkiyat → mamul stoktan çıkar
    → Fatura → cari hesaba alacak yazılır
    → Tahsilat → bakiye kapanır
```

---

## Teknik kararlar

| Karar | Seçim |
|-------|-------|
| Proje yapısı | Aynı solution, yeni controller/view klasörleri |
| Veritabanı | Aynı SQL Server DB, ERP tabloları ayrı şema (`erp.`) |
| Kimlik | Mevcut ASP.NET Identity, yeni roller (SalesManager, Purchasing, Accounting) |
| UI | Aynı Tailwind tasarım sistemi, sidebar'a yeni menü grupları |
| Testler | Aynı xUnit projesi, her paket için yeni test sınıfları |
| Migration | Her paket kendi EF migration'ı |

---

## Tahmini büyüklük

| Paket | Dilim sayısı | Karmaşıklık |
|-------|-------------|-------------|
| 6 — Tanımlar ve stok | 3 | Orta |
| 7 — Satın alma | 3 | Orta |
| 8 — Satış ve sevkiyat | 3 | Orta |
| 9 — Üretim planlama | 3 | Yüksek |
| 10 — Finans | 3 | Orta-Yüksek |
| 11 — Dashboard | 1 | Orta |

Toplam: ~16 dilim. MES'teki gibi her dilim bağımsız test edilir, çalışır durumda kalır.

---

## Başlangıç

Paket 6.1 (Firma ve cari hesap kartı) ile başlanır. Temel CRUD + arama + UI. Diğer tüm modüller buna bağımlıdır.
