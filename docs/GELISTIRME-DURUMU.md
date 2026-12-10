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

## 10 Aralık 2026 — Paket 2, doğrudan parça lotu blokajı ve kesin ıskarta

- Sac lotu blokajı ve kalite incelemesi `66ec32c` commit’iyle tamamlandı.
- Kalite sorumlusu iş emrinin lot bölümünde parça lotunu gerekçeli karantinaya alabilir. Yeni üretim bildirimi o parça lotunda reddedilir. Sac lotu kullanılabilir durumdaysa ayrı bir parça lotuyla üretime devam edilir.
- Kesin ıskarta, karantina altında ilgili üretim bildiriminin sağlam adedinden hatalıya aktarılır. 98 sağlam + 2 hatalı ve 3 ek ıskarta örneğinin sonucu 95 sağlam + 5 hatalıdır. Üretim zamanı, vardiya ve ilk bildirim referansı korunur.
- Kesinleşen ıskarta, bildirim sürümü, kullanıcı ve gerekçeyle kaydedilir. Tekrar gönderim çift sayılmaz. Sonraki operatör düzeltmesi kalite kararını korur.
- Doğrulama: 18/18 xUnit testi geçti. SQL Server MVC testi önceki sürümde yazılmış bildirimin migration sonrası korunduğunu, yetki kontrolünü, lot blokajını, kesin ıskartayı ve aynı sacla yeni parça lotuna devamı doğruladı. Graphify AST güncellendi.
- Migration `20261210063202_PartLotBlockAndQualityScrap`. Mevcut demo veritabanı için README’deki güncelleme adımı geçerlidir.
- Bu dilimin commit ve push işlemlerini proje sahibi yapacak.
- Sıradaki görev Paket 3’ün ilk dilimi olan vardiya planı, planlı molalar ve duruş kaydı. Vardiya şablonundan açma, gerekçeli istisna, duruşu başlatma ve bitirme, neden kaydı ve süre çakışması kontrolleri OEE hesabına temel oluşturacak.
