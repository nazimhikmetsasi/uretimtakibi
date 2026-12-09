# Geliştirme durumu

## 9 Aralık 2026 — Paket 1, ikinci bölüm

- Birinci bölümün commit’i `035177e`. Sentetik iş emri, sac lotu değişimi, üretim bildirimi ve izlenebilirlik çalışıyor.
- İkinci bölümün dosyaları proje klasöründe. Bu bölümün commit ve push işlemlerini proje sahibi yapacak. GitHub deposu `nazimhikmetsasi/uretimtakibi`.
- Düzeltme geçmişi ilk adetleri korur. Yeni sürüm, önceki ve güncel değerler, gerekçe, kullanıcı ve zaman saklanır. Toplamlar son sürümden hesaplanır. Aynı düzeltme tekrar geldiğinde yeni kayıt oluşmaz.
- Eksik bildirim ayrı satırdır. Gerçek üretim zamanı ile sisteme giriş zamanı ayrı saklanır. Açık lotta operatör kendi bildirimini düzeltebilir ve eksik bildirim ekleyebilir. Kapanış sonrası işlemlere ilgili vardiyaya atanmış sorumlu yetkilidir.
- Vardiya sorumlusu güncel emri kontrol edip onayladığında emir ve aktif parça lotu birlikte kapanır. Yeni bir bildirim veya düzeltme yapıldıysa eski kapanış onayı reddedilir.
- EF Core migration `20261209132346_ProductionAuditAndOrderClosure` mevcut kayıtları korur. Yerel demo veritabanına geçerken README’deki `dotnet ef database update` adımını yeniden çalıştır.
- Doğrulama: 12/12 xUnit testi. SQL Server 2025 Express üzerinde ilk sürümün kayıtlarını oluşturarak migration, düzeltme ve yeniden oynatma, eski kapanış onayının reddi, kapanış, geçmiş bildirim ve yetki sınırı doğrulandı.
- Graphify kaynak kodla yenilendi. Çıktılar `graphify-out/` altında.
- Sıradaki iş paketi, kalite ekranındaki lot blokajı ve ilişkili parça lotlarının incelemeye alınması.
