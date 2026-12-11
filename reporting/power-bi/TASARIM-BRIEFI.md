# Vardiya Performansı · Power BI tasarım promptu

Bu prompt, tek sayfalık Power BI raporunun görsel düzenini hazırlamak için kullanılabilir. Başlangıç dosyası `VardiyaOee.pbip`. `onizleme.png` sentetik bir vardiyayla hazırlanmış görsel taslaktır.

## Prompt

Pres Hattı Üretim Takibi projesi için **Vardiya Performansı** adlı tek sayfalık bir Power BI Desktop raporu tasarla. Ana kullanıcı vardiya sorumlusu. Ekrana baktığında üç soruyu yanıtlayabilsin. Vardiyanın OEE sonucu ne? Üretim kaybı hangi duruş nedenlerinden geliyor? Hangi parça lotları kalite incelemesinde veya karantinada?

- **Yerleşim.** 1280 × 720 masaüstü tuvalinde üstte sayfa adı ve tek vardiya seçici, bir alt sırada OEE, kullanılabilirlik, performans ve kalite kartları olsun. OEE kartı görsel önceliği alsın. Sağlam, ıskarta ve adet bazında sağlam oranını kartların altında göster. Alt bölümde solda kayıp dakikaya göre azalan yatay duruş grafiği, sağda lot tablosu yer alsın.
- **Vardiya seçimi.** Seçicide Türkiye saatiyle tarih ve başlangıç saati, hat ve vardiya kodu göster. OEE yüzdeleri için tek vardiya seçimi gereksin. Vardiya seçilmediyse seçim uyarısı, payda sıfırsa hesaplanamadı durumu göster. Uygulama veri sorununu işaretlediyse kullanıcıyı bilgilendir.
- **Duruş grafiği.** Ana ölçü, üretimden düşülen OEE kaybı olsun. İpucunda vardiyaya denk gelen toplam süreyi de göster. Duruş planlı molayla kesiştiğinde iki süre farklı olabilir. Dakikaları açıkça etiketle.
- **Lot tablosu.** Parça lotu, iş emri, kalite durumu, sağlam ve ıskarta sütunlarını göster. Karantinada, inceleme bekliyor, serbest ve inceleme yok durumları metinle okunabilsin. Renk, metne eşlik etsin.
- **Görsel dil.** Açık taş arka plan `#F3F5F4`, koyu başlık `#15312B`, vurgu `#087563`, ıskarta göstergesi için koyu kırmızı `#9D342E`. Segoe UI veya benzer okunabilir bir font kullan. Sayfa kenarlarında 24 px boşluk ve net görsel başlıklar kullan. Tablo metinleri 11 pt civarı, değerler 24–32 pt olsun.
- **Telefon düzeni.** Power BI Mobile görünümünde seçim ve OEE kartı üstte, kalan kartlar, duruş grafiği ve lot tablosu aşağı doğru sıralansın. Daha dar tabloda lot, durum ve ıskarta görünür kalsın.
- **Kaynak ve biçim.** Mevcut modeldeki `Vardiya`, `Duruş` ve `Lot Kalitesi` tablolarını kullan. İki alt tablo `ShiftId` üzerinden tek yönlü filtrelenir. Oranları iki ondalıkla yüzde biçiminde, adetleri tam sayı olarak biçimlendir. Üretim iş kuralları uygulamanın hesaplayıcısından gelir.
- **Kabul örneği.** İlk durumda 10.260 sağlam, 540 ıskarta ve %76,00 OEE göster. Üç ek kesin ıskarta sonrası 10.257 sağlam, 543 ıskarta ve %75,98 OEE beklenir. Sentetik vardiyada kullanılabilirlik %90,00, performans %88,89, kalite %94,97 olur. 75 dakikalık duruştan planlı molaya denk gelen 30 dakika çıkarıldığında OEE kaybı 45 dakikadır.
- **Teslim.** Bir sayfalık düzeni Power BI Desktop’ta yenile. SQL kaynağına ait örnek vardiyayı doğrula ve son düzeni hem PBIX dosyası hem ekran görüntüsü olarak paylaş. Örnek çıktıda yalnızca sentetik veri kullan.
