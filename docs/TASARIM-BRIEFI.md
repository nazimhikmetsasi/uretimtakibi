# Üretim Takibi MES — Arayüz Tasarım Brief'i

## Proje özeti

Fabrika üretim takibi (MES) sistemi. Operatörler üretim bildirimi yapar, vardiya sorumluları plan ve duruş yönetir, kalite sorumluları lot incelemesi ve ıskarta kararı verir. Sistem ERP ile entegredir.

## Hedef

Modern, premium, kurumsal ve responsive arayüz. Masaüstü (1920×1080 öncelikli), tablet (1024×768) ve telefon (375×812) düzenleri. Karanlık tema opsiyonel ama ana tema açık/beyaz olmalı.

## Teknoloji

ASP.NET Core MVC, Razor view'lar, server-side rendering. CSS framework olarak Tailwind CSS veya Bootstrap 5 kullanılabilir. JavaScript minimum — sadece etkileşim gerektiren yerlerde (mola girişi, canlı güncelleme).

## Renk paleti önerisi

- Birincil: Koyu mavi (#1E3A5F) — güven, kurumsal
- Vurgu: Turuncu (#F59E0B) — uyarı, dikkat
- Başarı: Yeşil (#10B981)
- Hata/Tehlike: Kırmızı (#EF4444)
- Arka plan: Açık gri (#F8FAFC)
- Kart: Beyaz (#FFFFFF) gölge ile

## Kullanıcı rolleri

| Rol | Görevi | Eriştiği ekranlar |
|-----|--------|-------------------|
| **Operatör** | Üretim bildirimi, duruş kaydı | İş emirleri, iş emri detay, vardiyalar |
| **Vardiya sorumlusu** | Plan yönetimi, OEE takibi, duruş yönetimi | İş emirleri, vardiyalar, OEE, izlenebilirlik |
| **Kalite sorumlusu** | Lot blokajı, karantina, ıskarta kararı | Kalite inceleme, izlenebilirlik |

---

## Ekran 1: Giriş (Login)

**Amaç:** Kullanıcı kimlik doğrulama
**URL:** /Account/Login

**İçerik:**
- Sol taraf: Fabrika görseli veya firma logosu alanı (dekoratif)
- Sağ taraf: Giriş formu
  - Kullanıcı adı (metin girişi)
  - Parola (gizli giriş)
  - "Giriş yap" butonu (birincil renk, tam genişlik)
- Alt: "Üretim Takibi" yazısı

**Masaüstü:** İki sütun, ortalanmış kart
**Telefon:** Tek sütun, tam genişlik form

---

## Ekran 2: Ana düzen (Layout — tüm sayfalarda)

**Amaç:** Navigasyon ve genel çerçeve

**Sol kenar çubuğu (sidebar):**
- Üstte: Firma logosu + "Üretim Takibi" yazısı
- Menü öğeleri (role göre görünür):
  - 📋 İş Emirleri (tüm roller)
  - 🔍 İzlenebilirlik (Supervisor, Quality)
  - ⏱️ Vardiyalar (Operator, Supervisor)
  - ✅ Kalite (Quality)
- Altta: Kullanıcı adı + "Oturumu kapat" butonu

**Üst çubuk (header):**
- Sayfa başlığı (breadcrumb ile)
- Sağda: Kullanıcı adı ve rolü

**Masaüstü:** Sabit sidebar (240px), içerik alanı geniş
**Tablet:** Daraltılabilir sidebar (ikon modu)
**Telefon:** Altta tab bar (4 menü), sidebar yok

---

## Ekran 3: İş Emirleri Listesi

**Amaç:** Tüm iş emirlerini görmek, detaya gitmek
**URL:** /Orders
**Rol:** Tüm roller

**İçerik:**
- Sayfa başlığı: "İş Emirleri"
- Boş durum: "Gösterilecek iş emri yok." mesajı (ikon ile)
- Dolu durum: Kart listesi (tablo değil, her iş emri bir kart)

**Her kart gösterir:**
- İş emri numarası (büyük, tıklanabilir — detaya gider)
- Ürün adı
- Üretim hattı
- Durum rozeti: Açık (mavi), Kapalı (gri), Hedef ulaşıldı (yeşil)
- ERP emri ise "ERP" etiketi

**Masaüstü:** 2-3 sütun grid
**Tablet:** 2 sütun
**Telefon:** Tek sütun, tam genişlik kartlar

---

## Ekran 4: İş Emri Detayı

**Amaç:** Üretim akışını yönetmek — sac lotu onaylama, üretim bildirimi, adet takibi, lot geçmişi
**URL:** /Orders/Details/{id}
**Rol:** Operatör (bildirim), Supervisor (kapatma), Quality (ıskarta)

**Üst bölüm — Özet kartları (4 KPI):**
- Hedef adet | Sağlam adet | Hatalı adet | İlerleme (%)
- Her biri ayrı kart, büyük rakam, küçük etiket
- Hedef ulaşıldıysa yeşil şerit: "Hedef adede ulaşıldı"
- Aktif vardiya bilgisi: "Aktif üretim vardiyası: VARDIYA-01"

**Sol sütun — İşlem formları (Operatör görür):**

*Sac lotu onaylama:*
- Başlık: "Sac Lotunu Onayla"
- Aktif kasa lotu bilgisi (varsa): "PL-UE-024-001 açık. Yeni sac onaylandığında kapanır."
- Malzeme lotu seçimi (dropdown)
- Birincil buton: "İş emrini başlat ve lotu onayla" veya "Yeni lotu onayla"

*Üretim bildirimi (aktif lot varsa ve karantinada değilse):*
- Başlık: "Üretim Bildirimi"
- Aktif kasa lotu: "PL-UE-024-001"
- Sağlam adet girişi (sayı)
- Hatalı adet girişi (sayı)
- Birincil buton: "Bildirimi Kaydet"

*Karantina uyarısı (aktif lot karantinada):*
- Kırmızı uyarı kutusu: "Aktif parça lotu karantinada. Yeni bir parça lotu aç."

**İş emri kapatma (Supervisor, hedef ulaşıldıysa):**
- Uyarı kartı: "Adetleri ve lotları kontrol et. Aktif parça lotu da kapanır."
- Onay checkbox'ı: "Son kontrolü yaptım"
- Tehlikeli buton (kırmızı kenarlık): "İş emrini onayla ve kapat"

**Alt bölüm — Parça lotları tablosu:**
- Sütunlar: Parça lotu | Sac lotu | Durum | Kalite | Sağlam | Hatalı
- Durum rozeti: Açık (mavi), Kapalı (gri), Karantinada (kırmızı)
- Kalite rozeti: Serbest (yeşil), Karantinada (kırmızı), Bekliyor (sarı), – (gri)

**Her lot açılabilir detay (accordion):**
- Bildirim geçmişi: Tarih, vardiya, sağlam/hatalı, ERP durumu
- ERP gönderim durumu rozeti: "Bekliyor" (sarı) | "Gönderildi" (yeşil) | "Hata — yeniden denenecek" (kırmızı)
- Kalite sorumlusu görürse: "Parça lotunu karantinaya al" butonu + gerekçe alanı
- Kalite sorumlusu, lot karantinada ise: "Kesin ıskarta kaydet" formu (adet + gerekçe)
- Yetkili düzeltme: Sağlam/hatalı değiştirme formu + gerekçe
- Eksik bildirim ekleme: Tarih-saat + adetler + gerekçe

**Masaüstü:** İki sütun (sol: formlar, sağ: KPI + tablo)
**Telefon:** Tek sütun, KPI kartları yatay kaydırma, formlar accordion

---

## Ekran 5: Vardiyalar ve Duruşlar

**Amaç:** Hat bazında vardiya planı yönetimi ve duruş kaydı
**URL:** /Shifts
**Rol:** Operatör (duruş), Supervisor (plan yönetimi)

**Filtre çubuğu:**
- Üretim hattı seçimi (dropdown)
- Tarih seçimi (takvim)
- "Göster" butonu

**Bölüm 1 — Hat Duruşları:**

*Duruş başlatma (Operatör, açık duruş yoksa):*
- Neden seçimi (dropdown): Arıza, Malzeme bekleme, Kalıp değişimi, Diğer
- Alt neden (opsiyonel metin)
- Buton: "Duruşu Başlat" (turuncu)

*Açık duruş varsa:*
- Duruş bilgisi kartı: Neden + başlangıç saati
- Buton: "Duruşu Bitir" (yeşil)

*Eksik duruş ekleme:*
- Başlangıç ve bitiş tarih-saati
- Neden + gerekçe
- Buton: "Eksik Duruşu Kaydet"

*Duruş tablosu:*
- Sütunlar: Neden | Başlangıç | Bitiş | Süre (sa:dk:sn) | Geç kayıt gerekçesi
- Devam eden duruş vurgulanır
- Boş durum: "Seçilen tarih için duruş kaydı yok."

**Bölüm 2 — Vardiya Planı:**

*Her vardiya bir kart:*
- Vardiya kodu (büyük başlık)
- Plan saatleri: "06:00 – 14:00"
- Kapanış bilgisi (varsa)
- OEE raporu linki (Supervisor görür): "OEE raporunu aç →"
- Mola listesi (tablo): Başlangıç dk | Bitiş dk
- Plan geçmişi (accordion): Sürüm listesi, her biri gerekçe + saat + kullanıcı
- Planı düzelt (accordion/modal): Başlangıç, bitiş, molalar, gerekçe
- "Vardiyayı Kapat" butonu (plan süresi geçmişse)

*Şablondan vardiya açma:*
- Tarih seçimi
- Şablon seçimi (dropdown, her biri ad + saat + süre gösterir)
- Mevcut plansız vardiyaya bağlama (opsiyonel)
- Buton: "Vardiya Planını Oluştur"

*Şablon oluşturma:*
- Şablon adı, başlangıç saati, süre (dakika)
- Mola girişleri (dinamik ekleme/çıkarma — JavaScript)
- Buton: "Şablonu Kaydet"

**Masaüstü:** Filtre üstte, duruşlar sol, planlar sağ
**Telefon:** Tek sütun, tümü dikey

---

## Ekran 6: Vardiya OEE Raporu

**Amaç:** Tek vardiya için OEE metriklerini göstermek
**URL:** /Shifts/Oee?lineId={}&shiftId={}
**Rol:** Supervisor

**Üst — Geri bağlantısı:** "← Vardiya planına dön"

**Vardiya bilgisi:**
- Hat kodu + vardiya kodu
- Plan saatleri + plan sürümü
- Vardiya durumu: Açık veya kapanış tarihi

**KPI kartları (5 adet, yatay sıra):**
- OEE (%) — büyük, vurgulanmış
- Kullanılabilirlik (%)
- Performans (%)
- Kalite — ideal süre ağırlıklı (%)
- Adet bazında sağlam oranı (%)
- Her kart dairesel ilerleme göstergesi (gauge) ile

**İncelenecek kayıtlar (varsa):**
- Sarı/turuncu uyarı kutusu
- Madde listesi: Zaman veya çevrim süresi uyuşmazlıkları

**Vardiya süreleri (3 KPI):**
- Planlanan üretim süresi (dk)
- Çalışma süresi (dk)
- Üretim süresindeki duruş (dk)
- Mola listesi

**Duruş nedenleri tablosu:**
- Sütunlar: Neden | Vardiyaya denk gelen aralık | Vardiya içindeki süre (dk) | OEE kaybı (dk)
- Boş: "Bu vardiyada duruş yok."

**Üretim ve lotlar:**
- Sağlam adet + ıskarta adet (iki KPI kartı)
- Tablo: İş emri | Parça lotu | İdeal çevrim (sn) | Sağlam | Iskarta
- İş emri ve lot kodları tıklanabilir (ilgili detay sayfasına gider)

**Masaüstü:** KPI'lar üstte yatay, tablolar tam genişlik
**Telefon:** KPI'lar 2×3 grid, tablolar yatay kaydırmalı

---

## Ekran 7: Kalite İnceleme

**Amaç:** Sac lotu blokajı ve parça lotu kalite kararı
**URL:** /Quality
**Rol:** Quality

**Bölüm 1 — Sac Lotları:**
- Her sac lotu bir kart
- Bloke değilse: "Sac Lotunu Bloke Et" butonu (accordion açılır, gerekçe alanı)
- Bloke ise: Kırmızı rozet "BLOKE" + blokaj tarihi + gerekçe

**Bölüm 2 — Parça Lotu İncelemeleri:**
- Her inceleme bir kart
- Lot kodu (tıklanabilir — izlenebilirliğe gider)
- Sac lotu + iş emri bilgisi
- Karar verilmişse: Rozet "KARANTİNA" (kırmızı) veya "SERBEST" (yeşil) + tarih + gerekçe
- Karar verilmemişse:
  - Bekleme süresi: "45 dk bekliyor" (uzadıkça sarıdan kırmızıya döner)
  - Karar formu: Dropdown (Karantinaya al / Serbest bırak) + gerekçe + buton

**Masaüstü:** İki sütun (sac lotları sol, incelemeler sağ)
**Telefon:** Tek sütun, sekmeler (tab) ile ayrım

---

## Ekran 8: Lot İzlenebilirliği

**Amaç:** Parça lotunun tüm geçmişini tek sayfada görmek
**URL:** /izlenebilirlik?lot={code}
**Rol:** Supervisor, Quality

**Arama:**
- Lot numarası girişi + "Lotu Bul" butonu
- Placeholder: "PL-UE-024-001"

**Sonuç (lot bulunduysa):**

*Özet kartları:*
- Lot kodu (büyük)
- Kaynak sac lotu
- İş emri (tıklanabilir)
- Atanan vardiya

*Kalite durumu (varsa):*
- Doğrudan karantina bilgisi (gerekçe + tarih)
- Sac lotu kaynaklı inceleme sonucu (karar + gerekçe)

*Üretim bildirimleri tablosu:*
- Sütunlar: Üretim zamanı | Üretim vardiyası | Sağlam | Hatalı | Geçmiş
- Geçmiş: Accordion — kayıt geçmişi, düzeltmeler, ıskarta revizyonları

**Masaüstü:** Tam genişlik, özet kartlar üstte yatay
**Telefon:** Tek sütun, tablo yatay kaydırmalı

---

## Genel UI kuralları

1. **Başarı mesajları:** Yeşil banner, üstte, otomatik kapanır (5 sn)
2. **Hata mesajları:** Kırmızı banner, üstte, manuel kapatılır
3. **Boş durumlar:** Her zaman ikon + açıklayıcı mesaj (gri, ortalanmış)
4. **Formlar:** Her giriş alanında label üstte, placeholder içeride, hata mesajı altında
5. **Butonlar:** Birincil (mavi dolgu), İkincil (kenarlıklı), Tehlikeli (kırmızı kenarlık)
6. **Tablolar:** Zebra satırlar, sticky header, dar ekranda yatay kaydırma
7. **Tarih/saat:** Her yerde Türkiye saati (UTC+3), "11 Ara 2026 14:35" formatı
8. **Yükleme:** Skeleton loader, spinner değil
9. **Erişilebilirlik:** ARIA label'lar, focus göstergeleri, minimum kontrast oranı 4.5:1
10. **Animasyonlar:** Minimum — sadece geçişler (200ms ease), parlak efekt yok
