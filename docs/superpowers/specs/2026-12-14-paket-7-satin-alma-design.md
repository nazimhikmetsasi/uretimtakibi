# Paket 7 — Satın Alma Modülü Tasarım Spesifikasyonu

## Amaç

Hammadde tedarik sürecini uçtan uca yönetmek: satın alma siparişi, mal kabul (irsaliye) ve satın alma faturası. Mevcut Company (tedarikçi), Product, Warehouse ve StockMovement entity'leri üzerine inşa edilir.

## Kapsam

- Satın alma siparişi: çift adım onay (oluşturan kaydeder, yetkili onaylar)
- Mal kabul: siparişe bağlı veya bağımsız, stok giriş hareketi otomatik
- Satın alma faturası: tek vade, onayda cari hesaba borç kaydı
- Satır bazlı KDV (%1, %10, %20)
- Kalite: basit not (kabul/ret/şartlı kabul + serbest metin)
- QuestPDF ile sipariş belgesi PDF çıktısı
- PDF dışında e-fatura veya mail gönderimi kapsam dışı

## Teknik kararlar

| Karar | Seçim |
|-------|-------|
| Service pattern | PurchasingService + IPurchasingRepository + SqlPurchasingRepository + PurchasingMapping |
| DB şeması | `erp.` |
| Onay | Çift adım: Draft → yetkili onayı → Approved |
| KDV | Satır bazlı decimal (0.01, 0.10, 0.20) |
| Vade | Tek vade tarihi, fatura başına tek cari borç |
| Kalite | Basit enum + not, MES kalite entegrasyonu yok |
| PDF | QuestPDF kütüphanesi |
| Belge numaraları | Otomatik, format: SA-YYYYMMDD-NNNN (sipariş), MK-YYYYMMDD-NNNN (mal kabul) |
| ID'ler | Guid, Guid.CreateVersion7() |
| Zaman damgaları | DateTimeOffset (UTC) |

## Entity'ler

### PurchaseOrderStatus (enum)

```
Draft = 1
Approved = 2
PartiallyReceived = 3
Completed = 4
Cancelled = 5
```

### QualityStatus (enum)

```
Accepted = 1
Rejected = 2
ConditionallyAccepted = 3
```

### InvoiceStatus (enum)

```
Draft = 1
Approved = 2
Cancelled = 3
```

### PurchaseOrder

| Alan | Tip | Açıklama |
|------|-----|----------|
| Id | Guid | PK, CreateVersion7 |
| OrderNo | string (30) | Unique, otomatik SA-YYYYMMDD-NNNN |
| SupplierId | Guid | FK → Company |
| Supplier | Company | Navigation |
| OrderDate | DateTimeOffset | Sipariş tarihi |
| Status | PurchaseOrderStatus | Durum |
| Notes | string? (500) | Notlar |
| RequestedBy | string (100) | Oluşturan kullanıcı |
| ApprovedBy | string? (100) | Onaylayan kullanıcı |
| ApprovedAt | DateTimeOffset? | Onay zamanı |
| CreatedAt | DateTimeOffset | Oluşturma zamanı |
| Lines | List\<PurchaseOrderLine\> | Kalemler |

### PurchaseOrderLine

| Alan | Tip | Açıklama |
|------|-----|----------|
| Id | Guid | PK |
| PurchaseOrderId | Guid | FK → PurchaseOrder |
| ProductId | Guid | FK → Product |
| Product | Product | Navigation |
| Quantity | decimal | Sipariş miktarı |
| UnitPrice | decimal | Birim fiyat (KDV hariç) |
| VatRate | decimal | KDV oranı (0.01, 0.10, 0.20) |
| ReceivedQuantity | decimal | Teslim alınan toplam (mal kabullerden hesaplanır) |
| SortOrder | int | Sıra |

### GoodsReceipt

| Alan | Tip | Açıklama |
|------|-----|----------|
| Id | Guid | PK |
| ReceiptNo | string (30) | Unique, otomatik MK-YYYYMMDD-NNNN |
| PurchaseOrderId | Guid? | FK → PurchaseOrder (bağımsız kabul için null) |
| PurchaseOrder | PurchaseOrder? | Navigation |
| WarehouseId | Guid | FK → Warehouse |
| Warehouse | Warehouse | Navigation |
| ReceiptDate | DateTimeOffset | Kabul tarihi |
| DocumentNo | string? (30) | Dış irsaliye numarası |
| QualityStatus | QualityStatus | Kabul durumu |
| QualityNote | string? (500) | Kalite notu |
| CreatedBy | string (100) | Oluşturan |
| CreatedAt | DateTimeOffset | Oluşturma zamanı |
| Lines | List\<GoodsReceiptLine\> | Kalemler |

### GoodsReceiptLine

| Alan | Tip | Açıklama |
|------|-----|----------|
| Id | Guid | PK |
| GoodsReceiptId | Guid | FK → GoodsReceipt |
| PurchaseOrderLineId | Guid? | FK → PurchaseOrderLine (bağımsız kabul için null) |
| ProductId | Guid | FK → Product |
| Product | Product | Navigation |
| Quantity | decimal | Kabul miktarı |
| UnitPrice | decimal | Birim fiyat |

### PurchaseInvoice

| Alan | Tip | Açıklama |
|------|-----|----------|
| Id | Guid | PK |
| InvoiceNo | string (30) | Unique |
| SupplierId | Guid | FK → Company |
| Supplier | Company | Navigation |
| PurchaseOrderId | Guid? | FK → PurchaseOrder |
| GoodsReceiptId | Guid? | FK → GoodsReceipt |
| InvoiceDate | DateTimeOffset | Fatura tarihi |
| DueDate | DateTimeOffset | Vade tarihi |
| Status | InvoiceStatus | Durum |
| Notes | string? (500) | Notlar |
| CreatedBy | string (100) | Oluşturan |
| CreatedAt | DateTimeOffset | Oluşturma zamanı |
| Lines | List\<PurchaseInvoiceLine\> | Kalemler |

Hesaplanan alanlar (entity property, DB'de tutulmaz):
- TotalBeforeVat: Lines.Sum(l => l.Quantity * l.UnitPrice)
- TotalVat: Lines.Sum(l => l.VatAmount)
- GrandTotal: TotalBeforeVat + TotalVat

### PurchaseInvoiceLine

| Alan | Tip | Açıklama |
|------|-----|----------|
| Id | Guid | PK |
| PurchaseInvoiceId | Guid | FK → PurchaseInvoice |
| ProductId | Guid | FK → Product |
| Product | Product | Navigation |
| Quantity | decimal | Miktar |
| UnitPrice | decimal | Birim fiyat (KDV hariç) |
| VatRate | decimal | KDV oranı |

Hesaplanan alanlar:
- VatAmount: Quantity * UnitPrice * VatRate
- LineTotal: Quantity * UnitPrice + VatAmount

## İş akışı

### Sipariş yaşam döngüsü

```
Draft ──(onay)──→ Approved ──(ilk mal kabul)──→ PartiallyReceived ──(tüm kalemler tam)──→ Completed
  │                  │
  └──(iptal)──→ Cancelled  ←──(iptal, mal kabul yoksa)──┘
```

- Draft: oluşturuldu, düzenlenebilir, silinebilir
- Approved: yetkili onayladı, mal kabul yapılabilir, düzenlenemez
- PartiallyReceived: en az bir kalemde ReceivedQuantity > 0, tümü tamamlanmamış
- Completed: tüm kalemlerde ReceivedQuantity >= Quantity
- Cancelled: sadece Draft veya Approved (mal kabul yapılmamışsa)
- İptal edilen sipariş geri açılamaz

### Mal kabul akışı

1. Kullanıcı sipariş seçer (veya bağımsız kabul)
2. Siparişten seçilirse kalemler otomatik doldurulur (kalan miktar)
3. Depo seçilir
4. Miktar girilir — siparişin kalan miktarından fazlaysa uyarı (engelleme değil)
5. Kalite durumu seçilir (kabul/ret/şartlı)
6. Kayıt sonrası:
   - QualityStatus == Rejected ise stok hareketi oluşmaz
   - Aksi halde PurchaseIn stok hareketi oluşur (StockService.CreateMovementAsync)
   - PurchaseOrderLine.ReceivedQuantity güncellenir
   - Sipariş durumu kontrol edilir (PartiallyReceived veya Completed)

### Fatura akışı

1. Tedarikçi ve sipariş/irsaliye seçilir (opsiyonel bağlantı)
2. Kalemler girilir (siparişten/irsaliyeden otomatik veya manuel)
3. KDV satır bazında hesaplanır
4. Draft olarak kaydedilir
5. Onayda: CariTransaction borç kaydı oluşur (CompanyService üzerinden)
6. İptal: sadece Draft durumda

## Yetkilendirme

- Yeni rol: `ProductionRoles.Purchasing`
- Sipariş oluşturma: Purchasing rolü
- Sipariş onaylama: Purchasing rolü (oluşturan kişi onaylayamaz)
- Mal kabul: Purchasing rolü
- Fatura: Purchasing rolü
- Listeleme/görüntüleme: tüm oturum açmış kullanıcılar

## Controller ve route'lar

`PurchasingController` — `[Authorize]`, `[Route("satin-alma")]`

| Action | Method | Route | Açıklama |
|--------|--------|-------|----------|
| Orders | GET | siparisler | Sipariş listesi |
| OrderDetails | GET | siparisler/{id} | Sipariş detay |
| CreateOrder | GET/POST | siparisler/yeni | Yeni sipariş |
| EditOrder | GET/POST | siparisler/{id}/duzenle | Düzenle (sadece Draft) |
| ApproveOrder | POST | siparisler/{id}/onayla | Onayla |
| CancelOrder | POST | siparisler/{id}/iptal | İptal |
| OrderPdf | GET | siparisler/{id}/pdf | PDF indir |
| Receipts | GET | mal-kabul | Mal kabul listesi |
| ReceiptDetails | GET | mal-kabul/{id} | Mal kabul detay |
| CreateReceipt | GET/POST | mal-kabul/yeni?siparisId= | Yeni mal kabul |
| Invoices | GET | faturalar | Fatura listesi |
| InvoiceDetails | GET | faturalar/{id} | Fatura detay |
| CreateInvoice | GET/POST | faturalar/yeni | Yeni fatura |
| ApproveInvoice | POST | faturalar/{id}/onayla | Fatura onayla |

## View'lar (8)

1. **Orders/Index** — sipariş listesi, durum badge'leri, tedarikçi filtresi
2. **Orders/Details** — sipariş bilgileri + kalem tablosu + mal kabul geçmişi + onay/iptal butonları
3. **Orders/Edit** — oluştur/düzenle form, dinamik satır ekleme (JS), tedarikçi/ürün seçimi
4. **Receipts/Index** — mal kabul listesi, kalite durumu badge'leri
5. **Receipts/Create** — mal kabul formu, siparişten otomatik doldurma, depo seçimi
6. **Receipts/Details** — mal kabul detay + kalemler
7. **Invoices/Index** — fatura listesi, durum filtresi
8. **Invoices/Details** — fatura detay + kalemler + KDV özeti + onayla butonu

## PDF çıktısı

QuestPDF ile sipariş belgesi:
- Firma logosu alanı (placeholder), şirket bilgileri
- Tedarikçi bilgileri
- Kalem tablosu: ürün kodu, ad, miktar, birim fiyat, KDV oranı, tutar
- KDV özet tablosu (oran bazında gruplama)
- Genel toplam
- NuGet: `QuestPDF` paketi (Community lisans, ücretsiz)

## Sidebar

ERP bölümüne "Satın Alma" linki:
- İkon: `shopping_cart`
- Route: `/satin-alma/siparisler`
- Masaüstü ve mobil sidebar'da

## Hata yönetimi

- ProductionError.NotFound: sipariş/mal kabul/fatura bulunamadı
- ProductionError.Conflict: duplicate belge no, geçersiz durum geçişi, oluşturan kendi onaylayamaz
- ProductionError.InvalidQuantity: sıfır veya negatif miktar, boş kalem listesi
- ProductionError.Forbidden: yetkisiz onay

## Testler (~16)

Sipariş:
1. Sipariş oluşturma ve getirme
2. Boş kalem listesi reddi
3. Duplicate sipariş no reddi
4. Onay akışı (Draft → Approved)
5. Oluşturanın kendi onaylayamaması
6. Draft olmayan siparişi düzenleme reddi
7. Mal kabul yapılmış siparişi iptal edememe

Mal kabul:
8. Mal kabul + otomatik stok giriş hareketi
9. Ret durumunda stok hareketi oluşmaması
10. Siparişin ReceivedQuantity güncellenmesi
11. Tüm kalemler tamamlandığında Completed durumu
12. Kısmi teslimde PartiallyReceived durumu
13. Onaylanmamış siparişe mal kabul reddi

Fatura:
14. Fatura oluşturma ve KDV hesabı doğrulama
15. Fatura onayında cari borç kaydı
16. Onaylanan faturayı iptal edememe

## Bağımlılıklar

- Company entity (Paket 6.1) — tedarikçi olarak
- Product entity (Paket 6.2) — sipariş kalemleri
- Warehouse, StockService (Paket 6.3) — mal kabul stok hareketi
- CompanyService.AddCariTransactionAsync — fatura onayında cari borç (mevcut değilse eklenecek)
- QuestPDF NuGet paketi — PDF oluşturma

## CompanyService genişletme

Mevcut CompanyService'e cari hesap hareketi ekleme metodu gerekli:

```
AddCariTransactionAsync(Guid companyId, decimal amount, string description, string referenceType, Guid referenceId)
```

Bu metot yoksa Paket 7 kapsamında eklenir.
