# Geliştirme durumu

## 10 Aralık 2026 — Paket 2, sac lotu blokajı ve kalite incelemesi

- Paket 1’in son doğrulanan commit’i `07cb866`. Bildirim düzeltmesi, eksik bildirim ve iş emri kapanışı çalışıyor.
- Kalite sorumlusu sac lotunu gerekçesiyle bloke eder. Bloke sac için yeni üretim kaydı reddedilir. Yalnızca o sacla üretilip bildirimi bulunan parça lotları kalite inceleme listesine girer.
- Kalite sorumlusu etkilenen lotu, iş emrini, üretim bildirimlerini ve bekleme süresini görür. Karantina ya da serbest bırakma kararı, gerekçesiyle kaydedilir. Karar lot izlenebilirliğinde görünür.
- Blokaj öncesi gerçekten üretilmiş ve sonradan bildirilen lot, ilk inceleme yoksa bir kez inceleme listesine girer. Mevcut karar geçmişi korunur.
- Doğrulama: 15/15 xUnit testi geçti. Geçici SQL Server veritabanında sac blokajı, kapsam dışı lot, operatör yetki reddi, karantina onayı ve geçmiş bildirim uçtan uca doğrulandı. Graphify kaynak kodla yenilendi.
- EF Core migration `20261210061256_MaterialLotQualityReview`. Yerel demo açılmadan önce README’deki veritabanı güncelleme adımını çalıştır.
- Bu dilimin commit ve push işlemlerini proje sahibi yapacak.
- Sıradaki dilim, doğrudan parça lotu blokajı ve kesin ıskarta kararını üretim kayıtlarına yansıtma.
