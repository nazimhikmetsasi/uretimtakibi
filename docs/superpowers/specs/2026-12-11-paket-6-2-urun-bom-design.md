# Paket 6.2 — Urun karti genisletme ve urun agaci (BOM)

## Amac

Mevcut Product entity'sine ERP alanlarini eklemek ve urun agaci (Bill of Materials) altyapisini kurmak.
Mamul/yari mamul/hammadde ayrimi, BOM surumlemesi, ic ice BOM ve maliyet hesabi.

## Yaklasim

Mevcut Product entity'si genisletilir (Yaklasim A). Yeni alanlar nullable veya default degerli, mevcut MES kayitlari etkilenmez. BOM tablolari `erp.` schema'da.

---

## Domain

### Product genisletme

Mevcut `ProductionModel.cs` icerisindeki `Product` class'ina eklenen alanlar:

```csharp
public enum ProductType { RawMaterial = 1, SemiFinished = 2, Finished = 3 }
public enum ProductUnit { Piece = 1, Kg = 2, Meter = 3 }
```

| Alan | Tip | Default | Aciklama |
|------|-----|---------|----------|
| Type | ProductType | Finished | Urun tipi |
| Unit | ProductUnit | Piece | Olcu birimi |
| Weight | decimal? | null | Agirlik (kg) |
| Category | string? | null | Serbest metin, max 80 |
| Barcode | string? | null | Max 50, unique nullable |
| UnitCost | decimal? | null | Birim maliyet, precision 18,4 |

Migration mevcut kayitlara `Type=Finished`, `Unit=Piece` atar.

### BomHeader

```
erp.BomHeaders tablosu
```

| Alan | Tip | Aciklama |
|------|-----|----------|
| Id | Guid | PK |
| ProductId | Guid | FK -> Products. Mamul veya yari mamul |
| Version | int | 1, 2, 3... ayni urun icinde artan |
| ValidFrom | DateTimeOffset | Gecerlilik baslangici |
| ValidTo | DateTimeOffset? | null = hala gecerli |
| CreatedAt | DateTimeOffset | Olusturma zamani |
| CreatedBy | string | Kullanici, max 450 |
| Notes | string? | Max 500 |

Unique: (ProductId, Version). Ayni urun icin ayni anda tek gecerli BOM (ValidTo == null).

### BomLine

```
erp.BomLines tablosu
```

| Alan | Tip | Aciklama |
|------|-----|----------|
| Id | Guid | PK |
| BomHeaderId | Guid | FK -> erp.BomHeaders |
| ComponentId | Guid | FK -> Products. Hammadde veya yari mamul |
| Quantity | decimal | Miktar, precision 18,6 |
| SortOrder | int | Siralama |
| Notes | string? | Max 500 |

### Is kurallari

- BOM yalnizca `Finished` veya `SemiFinished` urunlere olusturulur.
- BomLine.ComponentId, `RawMaterial` veya `SemiFinished` olabilir.
- Dongusal BOM reddedilir: A->B->A gibi recursive zincir yasaktir. Olusturma aninda kontrol.
- Yeni BOM surumu olusturulunca eski surumun ValidTo'su set edilir.

### Maliyet hesabi

- Hammadde: dogrudan `UnitCost` alani.
- Yari mamul: kendi BOM'undaki satirlarin (component.UnitCost * quantity) toplami.
- Mamul: ayni sekilde recursive. BOM yoksa veya UnitCost null ise maliyet hesaplanamaz.

---

## Application

### ProductService

Pattern: `CompanyService` ile ayni. `IProductRepository` interface + `ProductService` class.

**Repository interface:**

```csharp
public interface IProductRepository
{
    Task<IReadOnlyList<Product>> ListAsync(string? search, ProductType? typeFilter, CancellationToken token);
    Task<Product?> GetAsync(Guid id, CancellationToken token);
    Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token);
    Task<bool> BarcodeExistsAsync(string barcode, Guid? excludeId, CancellationToken token);
    Task AddAsync(Product product, CancellationToken token);
    Task AddBomAsync(BomHeader bom, CancellationToken token);
    Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token);
    Task<IReadOnlyList<BomHeader>> GetBomHistoryAsync(Guid productId, CancellationToken token);
    Task SaveAsync(CancellationToken token);
}
```

**Service methods:**
- `ListAsync(search?, typeFilter?)` — urun listesi
- `GetAsync(id)` — urun detay + aktif BOM
- `CreateAsync(SaveProduct)` — yeni urun
- `UpdateAsync(id, SaveProduct)` — urun guncelleme
- `CreateBomAsync(productId, lines[], notes?)` — yeni BOM surumu, eski surumu kapatir, dongu kontrolu
- `CalculateCostAsync(productId)` — recursive BOM maliyet hesabi

**DTO'lar:**
- SaveProduct: Code, Name, Type, Unit, Weight, Category, Barcode, IdealCycleSeconds, UnitCost
- ProductSummary: Id, Code, Name, Type, Unit, Category, UnitCost, HasBom
- ProductDetail: tum alanlar + aktif BOM satirlari + BOM gecmisi
- BomLineInput: ComponentId, Quantity, SortOrder, Notes
- CostBreakdown: ComponentCode, ComponentName, Quantity, UnitCost, LineCost, children (recursive)

---

## Infrastructure

### ProductMapping

`erp.` schema'da BOM tablolari. Product genisletme default schema'da (mevcut tablo).

```csharp
internal static class ProductMapping
{
    public static void Map(ModelBuilder model) { ... }
}
```

Product entity'sine eklenen EF konfigurasyonu:
- Weight: precision 18,3
- UnitCost: precision 18,4
- Category: max 80
- Barcode: max 50, unique filtered (null haric)

BomHeader: `erp.BomHeaders` tablosu, unique (ProductId, Version).
BomLine: `erp.BomLines` tablosu, FK'lar Restrict.

### SqlProductRepository

Pattern: `SqlCompanyRepository` ile ayni. `ProductionDbContext` uzerinden.

### Migration

`AddProductExtensionsAndBom` — Product'a yeni kolonlar + erp.BomHeaders + erp.BomLines tablolari.

---

## Web

### ProductsController

Route: `/urunler`. Pattern: `CompaniesController` ile ayni.

| Action | HTTP | Route | Aciklama |
|--------|------|-------|----------|
| Index | GET | /urunler | Liste + filtre (tip, arama) |
| Create | GET/POST | /urunler/yeni | Yeni urun formu |
| Details | GET | /urunler/{id} | Detay + aktif BOM + maliyet |
| Edit | GET/POST | /urunler/{id}/duzenle | Duzenleme formu |
| CreateBom | POST | /urunler/{id}/bom | Yeni BOM surumu |
| BomHistory | GET | /urunler/{id}/bom-gecmisi | BOM surumu listesi |

### View'lar

3 Razor view, mevcut Tailwind tasarim sistemiyle uyumlu:

**Index:** Kart grid veya tablo. Tip badge'leri (Hammadde/Yari Mamul/Mamul). Arama + tip filtresi.
**Details:** Urun bilgileri + aktif BOM (component listesi, miktar, maliyet). BOM yoksa "BOM tanimlanmadi" mesaji.
**Edit:** Urun formu. BOM olusturma ayri form (component secimi + miktar).

### Sidebar

ERP bolumune "Urunler" linki eklenir (Firmalar'in altina).

---

## Tests

In-memory repository ile xUnit testleri. `ProductServiceTests.cs`:

1. Urun olusturma ve getirme
2. Duplicate kod reddi
3. Duplicate barkod reddi
4. Urun guncelleme
5. BOM olusturma (mamul + 2 hammadde)
6. BOM surumleme (yeni surum eski surumu kapatir)
7. Hammaddeye BOM olusturma reddi
8. Dongusal BOM reddi (A->B->A)
9. Maliyet hesabi (tek seviye)
10. Maliyet hesabi (ic ice: mamul -> yari mamul -> hammadde)
11. Bos kod validasyonu

---

## Kapsam disi

- Urun silme (bagli is emirleri var, soft delete sonraki paketlerde)
- Stok hareketi (Paket 6.3)
- Urun resmi/dosya eklentisi
- BOM onay akisi
