# Malzeme İhtiyaç Planı arayüz tasarım promptu

Tek pres hattıyla başlayan Türkçe bir üretim takip uygulaması için iki ilişkili ekran tasarla. Kullanıcılar vardiya sorumlusu ve satın alma çalışanı. Vardiya sorumlusu sipariş karşılamayı inceler. Satın alma çalışanı hangi hammaddenin kaç birim alınacağını ve hangi tarihte sipariş verilmesi gerektiğini görür.

Mevcut uygulamanın koyu renkli sol menüsünü, açık çalışma alanını ve tipografisini temel al. Kurumsal, ölçülü bir görünüm kullan. Ürün kodları ve sayısal sütunlar kolay taranabilsin. Ekranları 1440 px masaüstü ve 390 px telefon için göster. Görsel ağırlığı sonuç tablosu ve form alanlarına ver.

## Malzeme İhtiyaç Planı

- Başlığa **Malzeme İhtiyaç Planı** yaz. Yakınında **Temin Ayarları** bağlantısı olsun.
- Üst bölümde **Plan Bitiş Tarihi** ve birincil **İhtiyacı Hesapla** düğmesi yer alsın. Yüklenirken düğme hesaplamanın sürdüğünü bildirsin. Hesap sonucu, seçilen plan tarihi ve açık sipariş kalemi sayısı görülebilsin.
- Sonuç sırası **Hammadde**, **İhtiyaç Tarihi**, **Brüt İhtiyaç**, **Karşılanan**, **Net İhtiyaç**, **Alım Önerisi** ve **Sipariş Tarihi** olsun. Hammadde kodunun altında ad ve stok birimi yazsın. Birimler adet, kg veya metre olabilir. Sayıları sağa hizala ve alım önerisini hafifçe vurgula.
- Örnek satır için **SAC-01 · Çelik sac · kg**, 19.12.2026 ihtiyaç tarihi, 25 kg brüt, 8 kg karşılanan, 17 kg net, 20 kg alım önerisi ve 16.12.2026 sipariş tarihi göster. Örnekte asgari alım 20 kg ve temin süresi 3 takvim günüdür.
- Geçmiş sipariş tarihinde **Gecikmiş** etiketi kullan. Temin süresi eksikse sipariş tarihi hücresinde **Temin süresi gir** bağlantısı göster. Bağlantı ilgili hammaddeyi seçili açsın. Tam karşılanan satırda alım önerisi sıfır görünmeli.
- Eksik ürün ağacı varsa tablonun üzerinde **Eksik ürün ağacı** kutusu kullan. Mamul kodu, karşılanamayan miktar ve ihtiyaç tarihini yaz. Bu durumda mevcut tablo, hesaplanabilen diğer ürünleri göstermeye devam etsin. Döngü hatasında okunabilir bir mesaj ve tarih filtresi kalsın.
- Boş durumları ayrı tasarla. Birinde seçilen bitiş tarihine kadar onaylı açık sipariş bulunmaz. Diğerinde siparişler mamul veya yarı mamul stoğuyla karşılanır.
- Telefonda her satırı hammadde kodu ve ihtiyaç tarihiyle başlayan bir karta dönüştür. Net ihtiyaç ve alım önerisi kartın ilk okunan iki miktarı olsun. Diğer miktarların etiketleri kart içinde görünür kalsın.

## Hammadde Temin Ayarları

- **Malzeme İhtiyaç Planı** geri bağlantısı, hammadde seçimi ve **Ayarları Aç** düğmesi yer alsın. Arama ve seçme alanında ürün kodu ve adı birlikte görünsün.
- Seçilen ürünün kodu, adı ve birimi form başlığında yer alsın. Forma **Asgari Alım Miktarı** ve **Temin Süresi (takvim günü)** alanlarını ekle. Kaydet düğmesini formun sonunda göster.
- Asgari alım boş kalabilir. Temin süresi boşken hesap miktar önerisi üretir ve sipariş tarihi için ayar ister. Sıfır gün, aynı gün temin anlamına gelir. Geçersiz değerde hata ilgili alan ve form özetiyle görülebilsin. Kaydetme başarılıysa kısa onay mesajı göster.
- Klavye odak halkası, açık etiketler ve okunur renk kontrastı kullan. Durumu renkle birlikte metinle belirt.

## İş emri detayında Üretim Stoku

Paket 9.2 için mevcut iş emri detayına **Üretim Stoku** bölümü tasarla. İş emri üstündeki hedef, sağlam ve hatalı adet kartları mevcut düzende kalsın. Üretim Stoku bölümü ilk lot onayına ve iş emri kapanışına bağlansın.

- Başlangıç durumunda atanmış vardiya sorumlusuna **Üretim Deposu** seçtir. Depo adı ve kodunu birlikte göster. Operatör seçilen depoyu okuyabilsin ve ilk lot onayında hedef için bileşen rezervasyonu yapılacağını görebilsin.
- Açık iş emrinde bileşen kodu ve adı, hedef için ayrılan miktar ve işlenen tüketimi göster. Örnek veri olarak **SAC-01 · Çelik sac**, hedef için **20 kg** ve kapanışta işlenen **16 kg** kullan.
- Kapanış formunda **Toplam İşçilik Maliyeti (TL)** alanı, son kontrol onayı ve tek bir kapanış düğmesi olsun. Kapanış sonrası **Stoğa İşlenen Mamul**, **Son Stok Kaydı**, **Malzeme Maliyeti**, **İşçilik** ve **Mamul Birim Maliyeti** görünsün. Örnek hesap **6 adet**, **64 TL malzeme**, **32 TL işçilik**, **16 TL/adet**.
- Kalite bekletmesindeki sağlam adedi ayrı bir uyarı olarak göster. Sonradan düzeltilen MES adedi ile depoya işlenen adet farklıysa **Stok Farkını İşle** onayını yalnızca vardiya sorumlusu için göster.
- Telefon görünümünde depo seçimi ve kapanış formu tek sütuna geçsin. Miktarları etiketleriyle birlikte hizala. Bekletme veya eksik stok durumunu renk ve açıklayıcı metinle belirt.
