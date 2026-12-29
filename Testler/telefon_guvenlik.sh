#!/bin/bash
# Telefon sunucusu güvenlik testleri (GT5, Git Bash). Yalnız SigortaDB_TestA ve 127.0.0.1:5091 kullanılır; asıl veritabanına,
# asıl TC anahtarına ve 5080'deki sunucuya dokunulmaz. Projenin bin/obj klasörlerine yazılmaz.
# Önce test_guvenlik (ya da başka bir A testi) çalışmış olmalı: TestA'daki TC'ler onun anahtarıyla şifrelenir.
# Kullanım: bash Testler/telefon_guvenlik.sh <TC test anahtarı> [boş çalışma klasörü]
ANAHTAR="$1"; KOK="$(cd "$(dirname "$0")/.." && pwd)"; DB=SigortaDB_TestA; PORT=5091; U="http://127.0.0.1:$PORT"
S='np:\\.\pipe\MSSQL$SQLEXPRESS\sql\query'
[ -f "$ANAHTAR" ] || { echo "Kullanım: telefon_guvenlik.sh <TC test anahtarı> [çalışma klasörü]"; exit 2; }
case "$(cygpath -m "$ANAHTAR" | tr A-Z a-z)" in *programdata*) echo "DURDURULDU: asıl anahtar kullanılamaz."; exit 2;; esac
ANAHTAR="$(cygpath -m "$(realpath "$ANAHTAR")")"
netstat -ano | grep -qE "[:.]$PORT .*LISTENING" && { echo "DURDURULDU: $PORT kapısı dolu."; exit 2; }
if [ -n "$2" ]; then mkdir -p "$2"; CAL="$(cd "$2" && pwd)"; else CAL="$(mktemp -d)"; fi
GECTI=0; KALDI=0; WPID=""
bak() { if [ "$2" = 1 ]; then GECTI=$((GECTI+1)); echo "GEÇTİ  $1"; else KALDI=$((KALDI+1)); echo "KALDI  $1${3:+  → $3}"; fi; }
bilgi() { echo "BİLGİ  $1"; }
sq() { sqlcmd -S "$S" -E -C -b -h -1 -W -d $DB -Q "SET NOCOUNT ON; SET QUOTED_IDENTIFIER ON; $1" | tr -d '\r'; }
[ "$(sq "SELECT DB_NAME()")" = "$DB" ] || { echo "DURDURULDU: test veritabanına ulaşılamadı."; exit 2; }

# ---------- Kopyadan yayınla (klasör düzeni korunduğu için TcSifreleme.cs bağlantısı kopyayı gösterir) ----------
M="$CAL/SigortaPoliceYonetimi.Mobil"; rm -rf "$M" "$CAL/yayin"; mkdir -p "$M" "$CAL/SigortaPoliceYonetimi/Data"
(cd "$KOK/SigortaPoliceYonetimi.Mobil" && tar cf - --exclude=./bin --exclude=./obj .) | tar xf - -C "$M"
cp "$KOK/SigortaPoliceYonetimi/Data/TcSifreleme.cs" "$CAL/SigortaPoliceYonetimi/Data/"
sed -i -e "s/Database=[A-Za-z_]*;/Database=$DB;/" -e "s#http://0.0.0.0:5080#$U#" "$M/appsettings.json"
(cd "$M" && dotnet publish -c Release -o "$(cygpath -m "$CAL/yayin")" -nologo -v:q 2>&1 | grep -E "error|warn" | sort -u)
EXE="$CAL/yayin/SigortaPoliceYonetimi.Mobil.exe"; [ -f "$EXE" ] || { echo "DURDURULDU: yayınlanamadı."; exit 2; }
grep -q "Database=$DB;" "$CAL/yayin/appsettings.json" || { echo "DURDURULDU: ayar dosyası test veritabanını göstermiyor."; exit 2; }

GUNLUK="$CAL/sunucu.log"; : > "$GUNLUK"; : > "$CAL/yanitlar.txt"
durdur() { [ -n "$WPID" ] && taskkill //F //PID "$WPID" > /dev/null 2>&1; WPID=""; }
trap durdur EXIT
baslat() {   # hız sınırı sayacı bellekte durduğu için her bölüm yeni süreçle başlar
  durdur
  (cd "$CAL/yayin" && MSYS_NO_PATHCONV=1 exec ./SigortaPoliceYonetimi.Mobil.exe --Adres "$U" --TcAnahtarYolu "$ANAHTAR" \
    --ConnectionStrings:SigortaDB "Server=.\\SQLEXPRESS;Database=$DB;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=5" >> "$GUNLUK" 2>&1) &
  local i; for i in $(seq 40); do curl -s -m 2 -o /dev/null "$U/api/saglik" && break; sleep 0.25; done
  WPID="$(netstat -ano | grep -E "127\.0\.0\.1:$PORT .*LISTENING" | awk '{print $NF}' | head -1)"
  [ -n "$WPID" ] && tasklist //FI "PID eq $WPID" //NH | grep -qi "SigortaPoliceYonet" || { echo "DURDURULDU: sunucu başlamadı."; WPID=""; exit 2; }
}
cd "$CAL" || exit 2
# KOD ve GOVDE'yi doldurur
ist() { KOD="$(curl -s -m 60 -o govde.txt -D baslik.txt -w '%{http_code}' "$@")"; GOVDE="$(cat govde.txt)"; { echo "--- ${*: -1}"; head -c 3000 govde.txt; echo; } >> yanitlar.txt; }
bekle() { bak "$1" "$([ "$KOD" = "$2" ] && { [ -z "$3" ] || echo "$GOVDE" | grep -q "$3"; } && echo 1)" "kod $KOD, $(echo "$GOVDE" | head -c 160)"; }
tok() { head -c 16 /dev/urandom | od -An -tx1 | tr -d ' \n'; }
qr() { local t; t="$(tok)"; sq "INSERT INTO QrOturumlari (Token, Amac, HasarId, SonGecerlilik) VALUES ('$t', N'$1', $2, DATEADD(SECOND, $3, GETDATE()))" > /dev/null; echo "$t"; }

# ---------- Deneme verileri ----------
EK="$(date +%H%M%S)"; SIFRE="Gt5Parola$EK"; KUL="gt5_$EK"
OZET="$(printf %s "$SIFRE" | sha256sum | cut -c1-64 | tr a-f A-F)"
sq "INSERT INTO Kullanicilar (KullaniciAdi, SifreHash, Ad, Soyad, Rol) VALUES (N'$KUL', '$OZET', N'Deneme', N'Kişi', N'Acente')" > /dev/null
HASAR="$(sq "INSERT INTO Hasarlar (PoliceId, HasarTarihi, Aciklama, TalepTutari, Durum) VALUES (1, CAST(GETDATE() AS DATE), N'Telefon güvenlik denemesi', 1000, N'Beklemede'); SELECT CAST(SCOPE_IDENTITY() AS INT)")"
printf '\xFF\xD8\xFF\xE0\x00\x10JFIF\x00\x01\x01\x00\x00\x01\x00\x01\x00\x00\xFF\xD9' > iyi.jpg
printf 'MZ\x90\x00\x03\x00\x00\x00\x04\x00\x00\x00\xFF\xFF\x00\x00 program' > exe.jpg
printf '<!DOCTYPE html><html><script>alert(1)</script></html>' > html.jpg
printf '<svg xmlns="http://www.w3.org/2000/svg" onload="alert(1)"></svg>' > svg.jpg
printf 'GIF89a\x01\x00\x01\x00\x00\x00\x00\x00\x00\x00' > gif.jpg
printf '\xFF\xD8\xFF<html><script>alert(1)</script></html>' > karisik.jpg
: > bos.jpg
(printf '\xFF\xD8\xFF\xE0'; head -c 10485760 /dev/zero) > buyuk.jpg
(printf '\xFF\xD8\xFF\xE0'; head -c 8388608 /dev/zero) > sekiz.jpg

baslat
echo "--- Adres ve başlıklar"
bak "Yalnız 127.0.0.1 dinleniyor" "$([ "$(netstat -ano | grep -E "[:.]$PORT .*LISTENING" | grep -vc "127\.0\.0\.1:$PORT")" = 0 ] && echo 1)"
T="$(qr Fotograf $HASAR 600)"
ist "$U/api/qr/$T"; bekle "Sunucu test veritabanına bağlı" 200 '"amac":"Fotograf"'
[ "$KOD" = 200 ] || exit 2
for y in / /hasar /q/abc /foto/abc /ortak.js "/api/qr/$T" /yok; do
  ist "$U$y"; B="$(tr -d '\r' < baslik.txt)"
  EKSIK=""; for b in "X-Content-Type-Options: nosniff" "X-Frame-Options: DENY" "Referrer-Policy: no-referrer" "Content-Security-Policy: default-src 'none'"; do echo "$B" | grep -qiF "$b" || EKSIK="$EKSIK $b;"; done
  echo "$B" | grep -qi "unsafe-inline\|unsafe-eval" && EKSIK="$EKSIK CSP gevşek;"
  case "$y" in /ortak.js) ;; *) echo "$B" | grep -qi "Cache-Control: no-store" || EKSIK="$EKSIK no-store;";; esac
  bak "Güvenlik başlıkları ${y%%$T}" "$([ -z "$EKSIK" ] && echo 1)" "$EKSIK"
done
ist "$U/hasar"; bak "CSP'de sayfa betiğinin özeti var" "$(grep -qi "sha256-" baslik.txt && echo 1)"
grep -qi "^Server:" baslik.txt && bilgi "Sunucu yazılımı başlıkta görünüyor: $(grep -i '^Server:' baslik.txt | tr -d '\r')"

echo "--- Dosya ve yol sızıntısı"
for y in /appsettings.json /..%2fappsettings.json /%2e%2e/appsettings.json /SigortaPoliceYonetimi.Mobil.dll /wwwroot/hasar.html '/ortak.js::$DATA' /..%5cappsettings.json; do
  ist --path-as-is "$U$y"; bak "Kapalı: $y" "$([ "$KOD" -ge 400 ] && echo 1)" "kod $KOD"
done

echo "--- QR anahtarı"
ist "$U/api/qr/$(tok)"; bekle "Bilinmeyen anahtar" 404 "QR kodu"
ist "$U/api/qr/%27%20OR%201%3D1%20--"; bekle "SQL metni anahtar olarak" 404
ist "$U/api/qr/$(printf 'a%.0s' $(seq 4000))"; bekle "4000 karakterlik anahtar" 404
ist "$U/api/qr/%25"; bekle "% anahtar olarak" 404
ESKI="$(qr Fotograf $HASAR -5)"; GIRIS="$(qr Giris NULL 600)"
ist -F "fotograflar=@iyi.jpg" "$U/api/qr/$ESKI/foto"; bekle "Süresi geçmiş anahtarla fotoğraf" 400 "resi dolmu"
ist -F "fotograflar=@iyi.jpg" "$U/api/qr/$GIRIS/foto"; bekle "Giriş anahtarıyla fotoğraf" 400
sq "UPDATE QrOturumlari SET Durum = N'Iptal' WHERE Token = '$ESKI'; UPDATE QrOturumlari SET SonGecerlilik = DATEADD(MINUTE, 5, GETDATE()) WHERE Token = '$ESKI'" > /dev/null
ist -F "fotograflar=@iyi.jpg" "$U/api/qr/$ESKI/foto"; bekle "İptal edilmiş anahtarla fotoğraf" 400

echo "--- Dosya türü ve boyutu"
for d in exe html svg gif bos; do ist -F "fotograflar=@$d.jpg;type=image/jpeg" "$U/api/qr/$T/foto"; bekle "$d içeriği jpg adıyla reddedilir" 400 "Yaln"; done
ist -F "fotograflar=@iyi.jpg" -F "fotograflar=@html.jpg" "$U/api/qr/$T/foto"; bekle "Bir iyi bir sahte dosya birlikte reddedilir" 400
ist -F "fotograflar=@buyuk.jpg" "$U/api/qr/$T/foto"; bekle "10 MB üstü fotoğraf" 400 "10 MB"
ist -F "fotograflar=@sekiz.jpg" -F "fotograflar=@sekiz.jpg" -F "fotograflar=@sekiz.jpg" -F "fotograflar=@sekiz.jpg" "$U/api/qr/$T/foto"; bekle "Toplam 32 MB" 413 "30 MB"
A11=(); for i in $(seq 11); do A11+=(-F "fotograflar=@iyi.jpg"); done
ist "${A11[@]}" "$U/api/qr/$T/foto"; bekle "11 fotoğraf" 400 "10 foto"
ist --form-string "x=1" "$U/api/qr/$T/foto"; bekle "Fotoğrafsız istek" 400
bak "Reddedilen hiçbir dosya yazılmadı" "$([ "$(sq "SELECT COUNT(*) FROM HasarFotograflari WHERE HasarId = $HASAR")" = 0 ] && echo 1)"
ist -F 'fotograflar=@iyi.jpg;filename="..\..\kotu.exe"' "$U/api/qr/$T/foto"; bekle "Gerçek fotoğraf kabul edilir" 200
bak "Dosya adı sunucuda üretilir" "$([ "$(sq "SELECT COUNT(*) FROM HasarFotograflari WHERE HasarId = $HASAR AND (DosyaYolu LIKE N'%kotu%' OR DosyaYolu LIKE N'%..%' OR DosyaYolu NOT LIKE N'%.jpg')")" = 0 ] && echo 1)"
ist -F "fotograflar=@karisik.jpg" "$U/api/qr/$T/foto"; bilgi "Başı JPEG, devamı HTML olan dosya: kod $KOD (yalnız ilk baytlara bakılıyor)"
for i in 1 2 3; do ist "${A11[@]:0:20}" "$U/api/qr/$T/foto"; done
N="$(sq "SELECT COUNT(*) FROM HasarFotograflari WHERE HasarId = $HASAR")"
bak "Tek QR ile eklenebilecek toplam fotoğraf sınırlı" "$([ "$N" -le 10 ] && echo 1)" "aynı anahtarla $N fotoğraf yazıldı, sınır yok"
sq "UPDATE Hasarlar SET Durum = N'Reddedildi' WHERE HasarId = $HASAR" > /dev/null
ist -F "fotograflar=@iyi.jpg" "$U/api/qr/$T/foto"; bekle "Karara bağlanmış hasara fotoğraf" 400

echo "--- QR ile giriş"
onayla() { ist --form-string "kullaniciAdi=$2" --form-string "sifre=$3" "$U/api/qr/$1/onayla"; }
for i in 1 2 3 4; do onayla $GIRIS $KUL yanlis$i; done; bekle "4 hatada kilit yok" 400 "veya "
onayla $GIRIS $KUL yanlis5; bekle "5. hatada kilit" 400 "ok fazla hatal"
onayla $GIRIS $KUL "$SIFRE"; bekle "Kilitliyken doğru şifre girmez" 400 "ok fazla hatal"
bak "Kilit masaüstüyle ortak" "$([ "$(sq "SELECT COUNT(*) FROM Kullanicilar WHERE KullaniciAdi = N'$KUL' AND KilitBitis > GETDATE()")" = 1 ] && echo 1)"
bak "Hatalı denemeler anahtarı onaylamadı" "$([ "$(sq "SELECT Durum FROM QrOturumlari WHERE Token = '$GIRIS'")" = Bekliyor ] && echo 1)"
sq "UPDATE Kullanicilar SET KilitBitis = NULL, HataliGirisSayisi = 0 WHERE KullaniciAdi = N'$KUL'" > /dev/null
F="$(qr Fotograf $HASAR 600)"; onayla $F $KUL "$SIFRE"; bekle "Fotoğraf anahtarıyla giriş" 400
E="$(qr Giris NULL -5)"; onayla $E $KUL "$SIFRE"; bekle "Süresi geçmiş anahtarla giriş" 400 "resi dolmu"
for i in 1 2; do curl -s -m 30 -o es$i.txt -w '%{http_code}\n' --form-string "kullaniciAdi=$KUL" --form-string "sifre=$SIFRE" "$U/api/qr/$GIRIS/onayla" > kod$i.txt & P[$i]=$!; done; wait ${P[1]} ${P[2]}
bak "Aynı anahtarla aynı anda iki onaydan yalnız biri geçer" "$([ "$(cat kod1.txt kod2.txt | tr -d "\r" | sort | tr '\n' ' ')" = "200 400 " ] && echo 1)" "$(cat kod1.txt kod2.txt | tr '\n' ' ')"
onayla $GIRIS $KUL "$SIFRE"; bekle "Kullanılmış anahtar" 400 "zaten"
for i in 1 2 3 4 5; do onayla "$(qr Giris NULL 600)" "yok_$EK" yanlis; done; bekle "Kayıtlı olmayan ad da 5. denemede aynı yazıyı alır" 400 "ok fazla hatal"

baslat
echo "--- Hasar bildirimi ve bozuk istekler"
TC="$(sq "SELECT 1" > /dev/null; grep -oE "N'Ahmet', *N'Yılmaz', *'[0-9]{11}'" "$KOK/Veritabani/SigortaDB.sql" | grep -oE "[0-9]{11}" | head -1)"   # kurgusal örnek kayıt
dog() { ist --form-string "tc=$1" --form-string "policeNo=$2" "$U/api/hasar/dogrula"; }
dog "$TC" KSK-2026-0001; bekle "Doğru TC ve poliçe (deneme geçerli)" 200 '"gecerli":true'
bak "Müşterinin soyadı ve TC'si yanıtta açık değil" "$(echo "$GOVDE" | grep -q "\*\*\*" && ! echo "$GOVDE" | grep -q "$TC\|lmaz" && echo 1)"
dog "$TC" KNT-2026-0001; Y1="$KOD$GOVDE"; dog 10000000146 KSK-2026-0001; bak "Hangisinin yanlış olduğu söylenmez" "$([ "$Y1" = "$KOD$GOVDE" ] && [ "$KOD" = 400 ] && echo 1)"
dog "' OR 1=1 --" "' OR 1=1 --"; bekle "SQL metni" 400
ONCE="$(sq "SELECT COUNT(*) FROM Hasarlar")"
has() { ist --form-string "tc=$TC" --form-string "policeNo=KSK-2026-0001" --form-string "tarih=$1" --form-string "talep=$2" --form-string "aciklama=$3" -F "fotograflar=@iyi.jpg" "$U/api/hasar"; }
BUG="$(date +%F)"
has 2099-01-01 1000 "Deneme açıklaması"; bekle "Gelecek tarih" 400
has "$BUG" -5 "Deneme açıklaması"; bekle "Eksi tutar" 400
has "$BUG" 99999999999999999999999999999999 "Deneme açıklaması"; bekle "Taşan tutar" 400
has "$BUG" 1000 kisa; bekle "Kısa açıklama" 400
ist -H "Content-Type: application/json" -d '{"tc":1}' "$U/api/hasar"; bekle "JSON gövde" 400
ist -H "Content-Type: multipart/form-data; boundary=x" -d 'bozuk' "$U/api/hasar"; bekle "Bozuk form" 400
ist -H "Content-Type: multipart/form-data" -d 'bozuk' "$U/api/hasar"; bekle "Sınırı olmayan form" 400
ist -X DELETE "$U/api/hasar"; bekle "Yanlış yöntem" 405
bak "Hatalı isteklerin hiçbiri hasar yazmadı" "$([ "$(sq "SELECT COUNT(*) FROM Hasarlar")" = "$ONCE" ] && echo 1)"
XSS='<img src=x onerror=alert(1)> deneme'
has "$BUG" 1000 "$XSS"; bekle "Etiketli açıklama yazı olarak kaydedilir" 200
sq "UPDATE Musteriler SET Ad = N'<script>alert(1)</script>' WHERE MusteriId = 1" > /dev/null
dog "$TC" KSK-2026-0001; bak "Etiketli ad tarayıcıda sayfa sayılmaz (tür JSON, nosniff)" "$([ "$KOD" = 200 ] && grep -qi "Content-Type: application/json" baslik.txt && grep -qi "nosniff" baslik.txt && echo 1)"
sq "UPDATE Musteriler SET Ad = N'Ahmet' WHERE MusteriId = 1" > /dev/null
bak "Sayfalarda veriyi HTML olarak basan kod yok" "$(! grep -rnE "innerHTML|outerHTML|insertAdjacentHTML|document\.write|eval\(|new Function|srcdoc" "$M/wwwroot" > /dev/null && echo 1)"

baslat
echo "--- Hız sınırı"
KODLAR=""; for i in $(seq 21); do dog 10000000146 "YOK-$i"; KODLAR="$KODLAR$KOD "; done
bak "İlk 20 deneme işlenir, 21. deneme 429" "$([ "$KODLAR" = "$(printf '400 %.0s' $(seq 20))429 " ] && echo 1)" "$KODLAR"
bak "429 yanıtı anlaşılır" "$(echo "$GOVDE" | grep -q '"hata"' && echo 1)"
ist -H "X-Forwarded-For: 10.9.8.7" --form-string "tc=1" --form-string "policeNo=1" "$U/api/hasar/dogrula"; bekle "Sahte X-Forwarded-For sınırı aşamaz" 429
onayla "$(tok)" x y; bekle "Giriş onayı aynı sınırı paylaşır" 429
ist -H "X-Forwarded-For: 10.9.8.7" "$U/api/saglik"; bilgi "/api/saglik yerelden: kod $KOD"
ist -H "Host: baska-site.ornek" "$U/api/saglik"; bilgi "Başka alan adıyla (Host) istek: kod $KOD"
bak "Yerel uçlar bağlantının gerçek adresine bakar (kod)" "$(grep -q 'RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)' "$M/Program.cs" && [ "$(grep -c 'AddEndpointFilter(YalnizBuBilgisayar)' "$M/Program.cs")" = 2 ] && ! grep -q "UseForwardedHeaders" "$M/Program.cs" && echo 1)"
durdur

echo "--- İzler"
bak "Yanıtlarda iç bilgi yok" "$(! grep -aqiE "Exception|   at |SqlClient|SQLEXPRESS|SigortaDB|[A-Z]:\\\\|dbo\." yanitlar.txt && echo 1)" "$(grep -aoiE "Exception|SqlClient|SQLEXPRESS|SigortaDB|dbo\." yanitlar.txt | sort | uniq -c | tr '\n' ' ')"
bak "Sunucu günlüğünde TC, şifre ve QR anahtarı yok" "$([ -n "$TC" ] && ! grep -aqF -e "$TC" -e "$SIFRE" -e "$T" -e "$GIRIS" "$GUNLUK" && echo 1)"
bak "Loglar tablosunda TC, şifre ve QR anahtarı yok" "$([ "$(sq "SELECT COUNT(*) FROM Loglar WHERE Aciklama LIKE N'%$TC%' OR Aciklama LIKE N'%$SIFRE%' OR Aciklama LIKE N'%$T%' OR Aciklama LIKE N'%$GIRIS%'")" = 0 ] && echo 1)"
bilgi "Sunucu günlüğündeki hata sayısı: $(grep -ac "^fail:" "$GUNLUK")"
echo; echo "ÖZET: $GECTI geçti, $KALDI kaldı"; [ $KALDI = 0 ]
