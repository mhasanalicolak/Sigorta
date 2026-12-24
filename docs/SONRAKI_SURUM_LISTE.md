# Sigorta360 – 1.0 sonrası liste

24 Aralık 2026'da Fable (danışman) ile hazırlandı. Branch: `surum-1.1` (çalışma adı; görünen sürüm numarası Hiro'nun onayıyla konur).

## 1. Hocanın isteği

| # | İş | Durum |
|---|---|---|
| H1 | Kullanıcıda ve kayıt ekranında ad ile soyad ayrı kutuda, ikisi de zorunlu. Soyadı eksik eski hesaplardan ilk girişte istenir | ✅ Yapıldı |

## 2. Modern SaaS uygulamalarında olup bizde eksik olanlar

| # | Eksik | Neden gerekli | Durum |
|---|---|---|---|
| S1 | İşlem kayıtları ekranı | Kim, ne zaman, ne yaptı; kayıtlar var ama gösteren ekran yok | ✅ Yapıldı |
| S2 | Veritabanı yedeği düğmesi | Bilgisayar bozulursa kayıtlar gitmesin | ✅ Yapıldı |
| S3 | Yönetici şifre sıfırlayınca ilk girişte zorunlu değişim | Yöneticinin bildiği şifre kullanılmaya devam etmesin | ✅ Yapıldı |
| S4 | Boşta kalınca oturumu kilitleme (varsayılan 30 dk, kapatılabilir) | Masa başından kalkınca ekran açık kalmasın | ✅ Yapıldı |
| S5 | Kişinin kendi adını ve soyadını düzenlemesi | Bugün yalnız yönetici değiştirebiliyor | ✅ Yapıldı |
| S6 | Telefon, adres, e-posta, doğum tarihi, plaka ve fotoğrafların şifrelenmesi | Yalnız TC şifreli | **Karar bekliyor** |
| S7 | Telefon bağlantısında HTTPS | QR girişinde şifre Wi-Fi'da açık gidiyor | **Karar bekliyor** |
| S8 | E-posta ile bildirim | Bugün yalnız uygulama içi | **Karar bekliyor** (Gmail ayarı gerekir) |
| S9 | Kalıcı hesap silme ve "verilerimi indir" | KVKK | **Karar bekliyor** |
| S10 | Listelerde sayfalama | Kayıt çoğalınca yavaşlama | **Karar bekliyor** (şimdi etkisi yok) |

## 3. Güvenlik testleri

| # | Test | Beklenen | Durum |
|---|---|---|---|
| GT1 | Yetki: her işlem oturumsuz ve yanlış rolle denenir | Hepsi reddedilir | ✅ Yapıldı |
| GT2 | Sahiplik: müşteri başka müşterinin poliçe, hasar, ödeme ve belgesini ister | Hiçbiri açılmaz | ✅ Yapıldı |
| GT3 | SQL injection ve özel karakterler (`'` `%` `_` `[` `--`) | Yalnız metin olarak aranır | ✅ Yapıldı |
| GT4 | Excel formül enjeksiyonu (`=`, `+`, `-`, `@` ile başlayan metin) | Hücrede metin kalır | ✅ Yapıldı |
| GT5 | Telefon sunucusu: hız sınırı, QR süresi ve tek kullanım, dosya türü ve boyutu, yalnız yerel uçlar | Sınırlar çalışır | ✅ Yapıldı |
| GT6 | Hesap kilidi her giriş yolunda; kod deneme sınırı | 5 hatada kilit | ✅ Yapıldı |
| GT7 | TC, şifre ve kod kayıtlarda, hata dosyasında ve çıktılarda geçmez | Hiç geçmez | ✅ Yapıldı |
| GT8 | Kütüphanelerde bilinen açık; repoda gizli bilgi | Yok | ✅ Yapıldı |

## 4. Sonraki sıra
1. ✅ Yapay zeka ön analizi (Gemini, Hiro seçti): kod tamam, gerçek anahtarla denenmedi
2. Hafta 6: 20 maddelik test, rapor, demo (biçimi Hiro belirleyecek)
3. Gerçek telefon, Google ve e-posta denemeleri
4. Asıl `SigortaDB`'nin ve masaüstündeki 0.9'un geçirilmesi

## 5. Güvenlik testlerinin sonucu (24–25 Aralık)
Masaüstü 166/166, telefon 73/73 (düzeltmelerden sonra). Bulunup düzeltilenler: başka hesaba Google/telefon bağlama, başkasının hasarı için fotoğraf QR'ı, oturumsuz ödeme sorgusu, günlük kod sınırı (5), telefondan sınırsız fotoğraf (hasar başına 10), hata mesajlarında iç bilgi, açıklı alt paket.

**Hiro'nun kararını bekleyen:** test modunda şifre sıfırlama kodunun ekranda görünmesi (gerçek kullanımda kapatılmalı); şifre kilidi varken Google ile girişin açık olması.
