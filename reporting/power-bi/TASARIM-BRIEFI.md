# Power BI Vardiya Performansı · Tam tasarım promptu

Aşağıdaki promptu baştan sona tasarım aracına verebilirsin. [Düzenlenebilir Power BI projesi](VardiyaOee.pbip), [örnek CSV’ler](ornek-veri) ve [sentetik önizleme](onizleme.png) bu promptun referanslarıdır.

## Rol ve hedef

Kıdemli bir BI rapor tasarımcısı gibi çalış. **Pres Hattı Üretim Takibi** projesi için **Vardiya Performansı** adlı tek sayfalık bir Power BI raporu tasarla. Birincil kullanıcı vardiya sorumlusu, ikincil kullanıcı kalite sorumlusu. Raporu Türkçe ve bir endüstriyel üretim ortamında günlük kullanıma uygun hazırla.

Kullanıcı ilk bakışta seçili vardiyanın OEE sonucunu, en fazla üretim kaybına yol açan duruş nedenini ve dikkat gerektiren lotları görebilsin. Tasarım modern, kurumsal ve sakin görünsün. Öncelik büyük ve okunaklı sayılar, anlaşılır grafikler ve net kalite durumları olsun.

Başlangıç dosyası olarak `VardiyaOee.pbip` projesini kullan. Veriyi SQL Server görünümlerinden alan mevcut modeli koru. Görsel tasarım ortamında canlı bağlantı kuramıyorsan örnek CSV’leri kullan ve çıktıya **Sentetik örnek veri** etiketi ekle.

## Masaüstü tuvali ve yerleşim

1280 × 720 tuval kullan. Tüm ölçüler piksel. Koordinatların başlangıcı sayfanın sol üst köşesi. Başlangıç alanlarını aşağıdaki gibi kur. Metin sığmazsa kart iç boşluğunu ayarla ve sütun hizalarını koru.

| Alan | X, Y | Genişlik × yükseklik | İçerik |
|---|---:|---:|---|
| Başlık şeridi | 24, 24 | 1232 × 88 | Sayfa adı, vardiya seçici, seçim veya veri durumu |
| OEE kartı | 24, 132 | 296 × 104 | En belirgin kart |
| Kullanılabilirlik kartı | 336, 132 | 296 × 104 | Çalışabilen üretim süresinin oranı |
| Performans kartı | 648, 132 | 296 × 104 | İş emrindeki ideal çevrime göre performans |
| Kalite kartı | 960, 132 | 296 × 104 | İdeal süre ağırlıklı kalite oranı |
| Adet özeti | 24, 252 | 1232 × 76 | Sağlam adet, ıskarta adet, adet bazında sağlam oranı |
| Duruş grafiği | 24, 348 | 464 × 300 | Duruş nedenine göre OEE kaybı |
| Lot tablosu | 504, 348 | 752 × 300 | İş emri, lot, kalite durumu ve adetler |
| Alt bilgi | 24, 672 | 1232 × 24 | Planlanan üretim süresi, çalışma süresi ve hesap zamanı |

Başlık şeridinde solda **Vardiya performansı**, altında seçili hat ve vardiya kodu olsun. Sağda tek seçimli **Vardiya seç** açılır kontrolü yer alsın. Seçim satırı Türkiye saatiyle başlangıç tarihi ve saati, hat kodu ve vardiya kodunu göstersin. Örnek seçenek `11.12.2026 · 08:00 · PRES-01 · VARDIYA-01`.

## Görsel sistem

| Öğe | Önerilen uygulama |
|---|---|
| Sayfa zemini | Açık taş `#F3F5F4` |
| Kart ve panel yüzeyi | Beyaz `#FFFFFF` |
| Başlık ve ana metin | Koyu yeşil `#15312B` |
| İkincil metin | Gri yeşil `#4F665E` |
| OEE kartı ve duruş grafiği | Petrol yeşili `#087563` |
| Iskarta ve kritik kalite metni | Koyu kırmızı `#9D342E` |
| Kenarlık ve ayırıcı | `#D5E0DB`, yaklaşık 1 px |
| Yazı tipi | Segoe UI veya Türkçe karakterleri destekleyen benzer bir sans-serif |
| Tipografi | Sayfa başlığı 26–30 pt, panel başlığı 14–16 pt, KPI değeri 28–32 pt, tablo ve filtre 11–12 pt |
| Boşluk | 24 px sayfa kenarı, 16 px kart aralığı, kart içinde yaklaşık 16 px |
| Köşe ve gölge | Desteklenen görsellerde 8–10 px yuvarlak köşe ve ince kenarlık kullan. Yerleşimi gölgeye bağlama. |

OEE kartında petrol yeşili yüzey ve beyaz değer kullan. Diğer üç kartta beyaz yüzey, koyu değer ve ikincil renkli başlık kullan. Adet özetinde ıskarta değerini koyu kırmızıyla vurgula. Grafik etiketleri ve durum ifadeleri renksiz görüntüde de anlaşılır olsun.

## Görseller ve alan bağları

| Görsel | Başlık veya alan | Modeldeki kaynak |
|---|---|---|
| Tek seçimli vardiya filtresi | Vardiya seç | `Vardiya[Vardiya Seçimi]` |
| OEE kartı | OEE | `Vardiya[OEE Oranı]` |
| Kullanılabilirlik kartı | Kullanılabilirlik | `Vardiya[Kullanılabilirlik Oranı]` |
| Performans kartı | Performans | `Vardiya[Performans Oranı]` |
| Kalite kartı | Kalite | `Vardiya[Kalite Oranı]` |
| Üretim adetleri | Sağlam adet, Iskarta adet | `Vardiya[Sağlam Adet]`, `Vardiya[Iskarta Adet]` |
| Adet bazında kalite | Adet bazında sağlam oranı | `Vardiya[Adet Bazında Kalite]` |
| Veri durumu | Vardiya seçimi veya inceleme uyarısı | `Vardiya[Rapor Durumu]` ve kaynak `HasIssues` |
| Duruş grafiği | Kategori ve çubuk değeri | `Duruş[Duruş Nedeni]`, `Duruş[OEE Kaybı (dk)]` |
| Duruş grafiği ipucu | Vardiya içi toplam duruş | `Duruş[Vardiya İçi Duruş (dk)]` |
| Lot tablosu | Parça lotu, iş emri, kalite durumu, sağlam, ıskarta | `Lot Kalitesi[Parça Lotu]`, `Lot Kalitesi[İş Emri]`, `Lot Kalitesi[Kalite Durumu]`, `Lot Kalitesi[Lot Sağlam]`, `Lot Kalitesi[Lot Iskarta]` |
| Alt bilgi | Planlanan üretim, çalışma süresi ve veri hesap zamanı | SQL görünümündeki `PlannedSeconds`, `RunSeconds` ve `CalculatedAt` alanları |

Alt bilgi için saniyeleri dakikaya çevir. Modelde `CalculatedAt` alanı henüz kullanılmıyorsa `reporting.ShiftOee` görünümünden ekle ve Türkiye saatiyle göster. Bu zaman, uygulamanın vardiya verisini hesapladığı anı ifade etsin. Bir vardiya hâlâ sürüyorsa değerlerin hesap anına kadar oluşan süreyi içerdiğini belirt.

### Duruş grafiği

Yerleşik yatay çubuk grafik kullan. Duruş nedenlerini yüksekten düşüğe **OEE kaybı (dk)** ile sırala. Eksen sıfırdan başlasın. Her çubuğun değerini sonunda göster. Epucu, aynı duruşun vardiya içi toplam süresini de içersin. Bir duruşun 30 dakikası planlı molaya denk geliyorsa bu 30 dakika OEE kaybına eklenmez.

Duruş nedeni etiketleri **Arıza**, **Kalıp değişimi / ayar**, **Malzeme bekleme**, **Kalite kontrolü** ve **Diğer** olarak gösterilsin. Gerçek satır yoksa **Bu vardiyada duruş kaydı yok** yaz.

### Lot tablosu

Sütunları **Parça lotu**, **İş emri**, **Kalite durumu**, **Sağlam**, **Iskarta** sırasıyla yerleştir. Adetleri sağa hizala, metin için yeterli sütun genişliği bırak. Varsayılan sıralamada karantinadaki ve inceleme bekleyen lotlar önce gelsin. Aynı grupta daha yüksek ıskarta adedi önce gösterilsin. Bu sıralama yerleşik tabloda doğrudan uygulanamıyorsa bir sıralama alanı ekle. Sıralamayı iş kuralı veya ek bir kalite kararı olarak kullanma.

| Durum etiketi | Arka plan | Metin |
|---|---|---|
| Karantinada | `#FCEBE7` | `#9D342E` |
| İnceleme bekliyor | `#FFF1D5` | `#714200` |
| Serbest | `#E5F3EB` | `#115945` |
| İnceleme yok | `#E9EFEC` | `#41564D` |

## Filtreler, durumlar ve sayı kuralları

- Vardiya seçici tüm kartları, duruş grafiğini ve lot tablosunu birlikte filtrelesin. `Vardiya[ShiftId]` alanından `Duruş` ve `Lot Kalitesi` tablolarına tek yönlü bire çok ilişkileri koru. Bir lot veya çubuk seçiminin üstteki vardiya OEE kartlarını değiştirmesini önle.
- Yüzde kartları tek bir vardiyadan beslensin. Birden fazla vardiya görünüyorsa yüzde ortalaması veya toplamı gösterme. **OEE oranları için bir vardiya seç** mesajını göster. Tarih ve hat için ek filtre kullanırsan vardiya seçiciyi daraltsınlar.
- Seçili vardiyada hesaplanabilir değer sıfırsa **%0,00** göster. Payda sıfır ya da ölçü boşsa **Hesaplanamadı** göster. Bu iki durumu birbirine dönüştürme.
- Model boşsa **Rapor verisi yok**. Vardiya seçili olup üretim bildirimi yoksa **Bu vardiyada üretim bildirimi yok**. Veri kalite uyarısı varsa **Veri incelemesi gerekli**. Böylece kullanıcı veri eksikliğini düşük performansla karıştırmaz.
- OEE ve bileşenleri SQL’deki 0–1 oranlarından iki ondalıklı yüzde olarak göster. Adetler tam sayı, binlik ayırıcı nokta, ondalık ayırıcı virgül olsun. Örnekler **10.257**, **%75,98**, **45 dk**.
- Kalite kartı ideal süre ağırlıklı ölçüyü kullanır. Adet bazında sağlam oranı ayrı bir göstergedir. İki farklı ideal çevrim süresi olan vardiyada bu iki yüzde aynı olmak zorunda değildir.
- OEE, duruş veya kesin ıskarta hesabını Power BI’da yeniden kurma. Üretim kuralları ve güncel adetler uygulamadan gelir. Power BI ölçüleri seçim, görüntüleme ve birim dönüşümünü yönetir.

## Telefon yerleşimi

Power BI telefon yerleşimini yaklaşık 390 px genişliğinde tek sütun olarak kurgula. Yatay kaydırmaya gerek kalmadan ana bilgilere ulaşılabilsin.

1. Sayfa adı, hat ve vardiya seçici.
2. Veri durumu ve tam genişlikte OEE kartı.
3. Kullanılabilirlik ve performans kartları, ardından kalite kartı.
4. Sağlam ve ıskarta özeti, sonra adet bazında sağlam oranı.
5. Duruş grafiği.
6. Lot tablosu. Dar alanda öncelikle parça lotu, kalite durumu ve ıskarta adedi görünür kalsın.
7. Hesap zamanı ve seçili vardiya bilgisi.

Telefon yerleşiminde etkileşimli alanlar yaklaşık 44 px veya daha büyük olsun. Kısa başlıklar kullan, oranların son hanesini kesme ve grafik etiketlerini çubuklarla çakıştırma.

## Sentetik kabul örneği

Tasarım taslağında `PRES-01`, `VARDIYA-01`, `UE-024` ve `PL-UE-024-001` değerlerini kullanabilirsin. Örnek vardiya 08.00–16.00. Planlı mola 30 dakika. 75 dakikalık arızanın 30 dakikası molaya denk gelir. Planlanan üretim 450 dakika, çalışma 405 dakika, OEE kaybı 45 dakikadır.

| Gösterge | İlk bildirim | Üç ek kesin ıskarta sonrası |
|---|---:|---:|
| Sağlam adet | 10.260 | 10.257 |
| Iskarta adet | 540 | 543 |
| Kullanılabilirlik | %90,00 | %90,00 |
| Performans | %88,89 | %88,89 |
| Kalite | %95,00 | %94,97 |
| OEE | %76,00 | %75,98 |

Kabul testinde toplam adedin 10.800 kaldığını, kalite kararının OEE’ye yansıdığını ve duruş grafiğinde yalnızca 45 dakikanın kayıp sayıldığını göster. Planlı mola kesişimi grafik ipucundan anlaşılabilsin.

## İstenen çıktı

- Editlenebilir tek sayfalık Power BI projesi ve mümkünse **`VardiyaOee.pbix`**.
- Masaüstü ve telefon için tamamlanmış önizleme. Vardiya seçili örnek durumu ve boş veri veya seçimsiz durumu ayrı göster.
- Her görsel için kullanılan alanlar, ilişkiler, sıralama ve filtre etkileşimlerinin kısa özeti.
- Sentetik kabul örneğinin sonucu. Gerçek müşteri, çalışan veya fabrika verisi kullanma. SQL ile yenileme yapılmadıysa önizlemeyi **Tasarım taslağı · sentetik veri** olarak etiketle.

Görsel tasarım aracı Power BI dosyasını kaydedemiyorsa son görünümleri ve aynı düzeni Power BI Desktop’ta kurmaya yetecek bileşen özelliklerini teslim et.
