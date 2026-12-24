# Sigorta360 – 1.0 sonrası liste

24 Aralık 2026'da Fable (danışman) ile hazırlandı. Branch: `surum-1.1` (çalışma adı; görünen sürüm numarası Hiro'nun onayıyla konur).

## 1. Hocanın isteği

| # | İş | Durum |
|---|---|---|
| H1 | Kullanıcıda ve kayıt ekranında ad ile soyad ayrı kutuda, ikisi de zorunlu. Soyadı eksik eski hesaplardan ilk girişte istenir | Kod ve testler tamam; eski hesaptan isteme Ajan C'de |

## 2. Modern SaaS uygulamalarında olup bizde eksik olanlar

| # | Eksik | Neden gerekli | Durum |
|---|---|---|---|
| S1 | İşlem kayıtları ekranı | Kim, ne zaman, ne yaptı; kayıtlar var ama gösteren ekran yok | Yapılıyor |
| S2 | Veritabanı yedeği düğmesi | Bilgisayar bozulursa kayıtlar gitmesin | Yapılıyor |
| S3 | Yönetici şifre sıfırlayınca ilk girişte zorunlu değişim | Yöneticinin bildiği şifre kullanılmaya devam etmesin | Yapılıyor |
| S4 | Boşta kalınca oturumu kilitleme (varsayılan 30 dk, kapatılabilir) | Masa başından kalkınca ekran açık kalmasın | Yapılıyor |
| S5 | Kişinin kendi adını ve soyadını düzenlemesi | Bugün yalnız yönetici değiştirebiliyor | Yapılıyor |
| S6 | Telefon, adres, e-posta, doğum tarihi, plaka ve fotoğrafların şifrelenmesi | Yalnız TC şifreli | **Karar bekliyor** |
| S7 | Telefon bağlantısında HTTPS | QR girişinde şifre Wi-Fi'da açık gidiyor | **Karar bekliyor** |
| S8 | E-posta ile bildirim | Bugün yalnız uygulama içi | **Karar bekliyor** (Gmail ayarı gerekir) |
| S9 | Kalıcı hesap silme ve "verilerimi indir" | KVKK | **Karar bekliyor** |
| S10 | Listelerde sayfalama | Kayıt çoğalınca yavaşlama | **Karar bekliyor** (şimdi etkisi yok) |

## 3. Güvenlik testleri

| # | Test | Beklenen | Durum |
|---|---|---|---|
| GT1 | Yetki: her işlem oturumsuz ve yanlış rolle denenir | Hepsi reddedilir | Yapılıyor |
| GT2 | Sahiplik: müşteri başka müşterinin poliçe, hasar, ödeme ve belgesini ister | Hiçbiri açılmaz | Yapılıyor |
| GT3 | SQL injection ve özel karakterler (`'` `%` `_` `[` `--`) | Yalnız metin olarak aranır | Yapılıyor |
| GT4 | Excel formül enjeksiyonu (`=`, `+`, `-`, `@` ile başlayan metin) | Hücrede metin kalır | Yapılıyor |
| GT5 | Telefon sunucusu: hız sınırı, QR süresi ve tek kullanım, dosya türü ve boyutu, yalnız yerel uçlar | Sınırlar çalışır | Yapılıyor |
| GT6 | Hesap kilidi her giriş yolunda; kod deneme sınırı | 5 hatada kilit | Yapılıyor |
| GT7 | TC, şifre ve kod kayıtlarda, hata dosyasında ve çıktılarda geçmez | Hiç geçmez | Yapılıyor |
| GT8 | Kütüphanelerde bilinen açık; repoda gizli bilgi | Yok | Yapılıyor |

## 4. Sonraki sıra
1. Yapay zeka özelliği (yöntemi Hiro seçecek)
2. Hafta 6: 20 maddelik test, rapor, demo (biçimi Hiro belirleyecek)
3. Gerçek telefon, Google ve e-posta denemeleri
4. Asıl `SigortaDB`'nin ve masaüstündeki 0.9'un geçirilmesi
