using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text.RegularExpressions;
using SigortaPoliceYonetimi.Models;

namespace SigortaPoliceYonetimi.Data
{
    /// <summary>İşlem kayıtları sayfasındaki süzgeç: arama, tür grubu ve tarih aralığı (iki gün de dahildir).</summary>
    public class IslemKaydiSuzgeci
    {
        /// <summary>Kişi adında ve açıklamada aranır.</summary>
        public string Arama { get; set; }
        /// <summary><see cref="IslemKayitlari.Gruplar"/> içinden; boşsa hepsi.</summary>
        public string Grup { get; set; }
        public DateTime Ilk { get; set; }
        public DateTime Son { get; set; }

        /// <summary>Varsayılan aralık: son 30 gün.</summary>
        public IslemKaydiSuzgeci()
        {
            Son = DateTime.Today;
            Ilk = Son.AddDays(-30);
        }
    }

    /// <summary>Yönetici: işlem kayıtlarını (Loglar) süzerek sayfa sayfa okur. Kayıtlar buradan değiştirilemez, silinemez.</summary>
    public class IslemKayitlari
    {
        /// <summary>Bir seferde okunan kayıt sayısı.</summary>
        public const int SayfaBoyu = 100;

        private const string Guvenlik = "Giriş ve güvenlik", Police = "Poliçe", Musteri = "Müşteri", Hasar = "Hasar",
            Odeme = "Ödeme", Kullanici = "Kullanıcı", Diger = "Diğer";

        /// <summary>Süzgeçteki işlem türü grupları.</summary>
        public static readonly string[] Gruplar = { Guvenlik, Police, Musteri, Hasar, Odeme, Kullanici, Diger };

        private class Tur
        {
            public string Ad, Grup;
            public bool Olumsuz;
        }

        /// <summary>Loglar.Islem kodlarının ekrandaki adı ve grubu. Yeni bir kod eklenince buraya da yazılır.</summary>
        private static readonly Dictionary<string, Tur> Turler = new Dictionary<string, Tur>(StringComparer.OrdinalIgnoreCase);

        static IslemKayitlari()
        {
            Ekle(Guvenlik, false,
                "Giris", "Giriş yapıldı",
                "GirisGoogle", "Google ile giriş",
                "GirisQr", "Telefonla (QR) giriş",
                "QrGirisOnay", "Telefondan giriş onayı",
                "BluetoothOnay", "Bağlı telefon doğrulandı",
                "Cikis", "Çıkış yapıldı",
                "SifreDegisti", "Şifre değiştirildi",
                "SifreSifirlamaIstegi", "Şifre sıfırlama kodu istendi",
                "SifreSifirlandi", "Şifre sıfırlandı",
                "EpostaDogrulandi", "E-posta doğrulandı",
                "GoogleBagla", "Google hesabı bağlandı",
                "TelefonBagla", "Telefon bağlandı",
                "TelefonKaldir", "Telefon bağlantısı kaldırıldı",
                "EkranKilitlendi", "Ekran kilitlendi",
                "EkranKilidiAcildi", "Ekran kilidi açıldı",
                "BostaKilitAyari", "Ekran kilidi ayarı değişti");
            Ekle(Guvenlik, true,
                "GirisBasarisiz", "Başarısız giriş",
                "GoogleGirisBasarisiz", "Başarısız Google girişi",
                "QrGirisBasarisiz", "Başarısız telefonla giriş",
                "GirisReddedildi", "Giriş reddedildi",
                "BluetoothRed", "Bağlı telefon bulunamadı",
                "SifreDegistirmeBasarisiz", "Şifre değiştirilemedi",
                "EkranKilidiHatali", "Ekran kilidinde yanlış şifre",
                "HesapKilitlendi", "Hesap kilitlendi");
            Ekle(Police, false,
                "PoliceEkle", "Poliçe düzenlendi",
                "PoliceGuncelle", "Poliçe güncellendi",
                "PoliceIptal", "Poliçe iptal edildi",
                "PoliceSil", "Poliçe silindi",
                "PoliceKapandi", "Poliçe süresi doldu");
            Ekle(Musteri, false,
                "MusteriEkle", "Müşteri eklendi",
                "MusteriGuncelle", "Müşteri güncellendi",
                "MusteriSil", "Müşteri silindi",
                "PoliceBagla", "Müşteri kaydı bağlandı");
            Ekle(Musteri, true, "PoliceBaglaBasarisiz", "Müşteri kaydı bağlanamadı");
            Ekle(Hasar, false,
                "HasarBildirim", "Hasar bildirildi",
                "HasarBildirimTelefon", "Telefondan hasar bildirildi",
                "HasarKaydi", "Hasar kaydı açıldı",
                "HasarKarar", "Hasar kararı",
                "HasarOnay", "Hasar onaylandı",
                "YzAnaliz", "Yapay zeka ön analizi",
                "FotografEkle", "Hasar fotoğrafı eklendi",
                "FotografEkleTelefon", "Telefondan fotoğraf eklendi");
            Ekle(Hasar, true, "HasarDogrulamaBasarisiz", "Hasar bilgileri eşleşmedi");
            Ekle(Odeme, false,
                "OdemeAl", "Ödeme alındı",
                "TaksitPlani", "Taksit planı yapıldı");
            Ekle(Kullanici, false,
                "KayitOl", "Müşteri hesabı açıldı",
                "KullaniciEkle", "Kullanıcı eklendi",
                "KullaniciGuncelle", "Kullanıcı güncellendi",
                "AdDegisti", "Ad ve soyad değiştirildi",
                "AdTamamlandi", "Eksik ad ve soyad tamamlandı",
                "HesapAcildi", "Hesap yeniden açıldı",
                "HesapKapatildi", "Hesap kapatıldı",
                "KilitAcildi", "Hesap kilidi açıldı",
                "HesapSilmeIstegi", "Hesap silme isteği",
                "HesapSilmeIptal", "Hesap silme isteği iptal oldu");
            Ekle(Diger, false,
                "TarifeGuncelle", "Tarife güncellendi",
                "TcSifreleme", "TC numaraları şifrelendi",
                "TcAnahtarYedegi", "TC anahtarı yedeklendi",
                "VeritabaniYedegi", "Veritabanı yedeklendi",
                "YzAnahtari", "Yapay zeka anahtarı değişti");
        }

        private static void Ekle(string grup, bool olumsuz, params string[] kodVeAd)
        {
            for (int i = 0; i < kodVeAd.Length; i += 2)
                Turler.Add(kodVeAd[i], new Tur { Ad = kodVeAd[i + 1], Grup = grup, Olumsuz = olumsuz });
        }

        private readonly VeriTabani vt = new VeriTabani();

        /// <summary>Kişisi olmayan kayıtta: hatalı denemede kim olduğu bilinmez, diğerlerini uygulama kendisi yazmıştır.</summary>
        private const string Kaynak = @"
                FROM   Loglar l
                LEFT   JOIN Kullanicilar k ON k.KullaniciId = l.KullaniciId
                CROSS  APPLY (SELECT CASE WHEN k.KullaniciId IS NOT NULL THEN COALESCE(NULLIF(LTRIM(RTRIM(k.AdSoyad)), N''), k.KullaniciAdi)
                                          WHEN l.Islem LIKE N'%Basarisiz' OR l.Islem LIKE N'%Reddedildi' OR l.Islem LIKE N'%Telefon' THEN N'Bilinmiyor'
                                          ELSE N'Sistem' END AS Ad) kisi
                WHERE  l.Tarih >= @ilk AND l.Tarih < @bitis
                  AND  (@ara = N'%%' OR kisi.Ad LIKE @ara OR l.Aciklama LIKE @ara)";

        /// <summary>Süzgece uyan toplam kayıt sayısı.</summary>
        public int Say(IslemKaydiSuzgeci suzgec)
        {
            Oturum.YetkiIste();
            List<SqlParameter> p = Parametreler(suzgec);
            string grup = GrupKosulu(suzgec.Grup, p);
            return Convert.ToInt32(vt.ExecuteScalar("SELECT COUNT(*)" + Kaynak + grup, p.ToArray()));
        }

        /// <summary>Süzgece uyan en yeni <see cref="SayfaBoyu"/> kayıt, yeniden eskiye.</summary>
        public DataTable Listele(IslemKaydiSuzgeci suzgec)
        {
            return Listele(suzgec, null);
        }

        /// <summary>
        /// <paramref name="sonSatir"/>: gösterilen son satır; ondan daha eski kayıtlar okunur. Sıra numarası yerine son satır
        /// kullanıldığı için arada yeni kayıt yazılsa da satır atlanmaz ve tekrarlanmaz.
        /// </summary>
        public DataTable Listele(IslemKaydiSuzgeci suzgec, DataRow sonSatir)
        {
            Oturum.YetkiIste();
            List<SqlParameter> p = Parametreler(suzgec);
            string kosul = GrupKosulu(suzgec.Grup, p);
            if (sonSatir != null)
            {
                kosul += " AND l.Tarih <= @sonTarih AND (l.Tarih < @sonTarih OR l.LogId < @sonId)";
                p.Add(VeriTabani.Parametre("@sonTarih", sonSatir["Tarih"]));
                p.Add(VeriTabani.Parametre("@sonId", sonSatir["LogId"]));
            }
            p.Add(VeriTabani.Parametre("@adet", SayfaBoyu));
            DataTable t = vt.ExecuteQuery("SELECT TOP (@adet) l.LogId, l.Tarih, kisi.Ad AS [Kişi], CAST(l.Islem AS NVARCHAR(100)) AS [İşlem], l.Aciklama AS [Açıklama]"
                + Kaynak + kosul + " ORDER BY l.Tarih DESC, l.LogId DESC", p.ToArray());

            t.Columns.Add("Olumsuz", typeof(bool));
            t.Columns["İşlem"].MaxLength = -1;
            foreach (DataRow r in t.Rows)
            {
                string kod = (string)r["İşlem"];
                r["Olumsuz"] = OlumsuzMu(kod, r["Açıklama"] as string);
                Tur tur;
                if (Turler.TryGetValue(kod, out tur)) r["İşlem"] = tur.Ad;
            }
            t.AcceptChanges();
            return t;
        }

        /// <summary>Reddedilen ya da başarısız işlem mi? Hasar kararının ret olduğu yalnız açıklamadan anlaşılır.</summary>
        private static bool OlumsuzMu(string kod, string aciklama)
        {
            if (kod == "HasarKarar") return Regex.IsMatch(aciklama ?? "", "^Hasar #[0-9]+ " + Models.Hasar.DurumAdi(Models.Hasar.Reddedildi));
            Tur tur;
            if (Turler.TryGetValue(kod, out tur)) return tur.Olumsuz;
            return kod.EndsWith("Basarisiz", StringComparison.OrdinalIgnoreCase) || kod.EndsWith("Reddedildi", StringComparison.OrdinalIgnoreCase);
        }

        private static List<SqlParameter> Parametreler(IslemKaydiSuzgeci s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (s.Ilk.Date > s.Son.Date) throw new ArgumentException("Başlangıç tarihi bitiş tarihinden sonra olamaz.");
            return new List<SqlParameter>
            {
                VeriTabani.Parametre("@ilk", s.Ilk.Date), VeriTabani.Parametre("@bitis", s.Son.Date.AddDays(1)),
                VeriTabani.Parametre("@ara", "%" + VeriTabani.LikeKacis(s.Arama) + "%")
            };
        }

        /// <summary>Gruptaki kodlar parametre olarak eklenir. "Diğer", başka gruba girmeyen her şeydir (tanınmayan kodlar dahil).</summary>
        private static string GrupKosulu(string grup, List<SqlParameter> p)
        {
            if (string.IsNullOrEmpty(grup)) return "";
            if (!Gruplar.Contains(grup)) throw new ArgumentException("Geçersiz işlem türü: " + grup);
            bool diger = grup == Diger;
            List<string> adlar = new List<string>();
            foreach (KeyValuePair<string, Tur> t in Turler)
            {
                if (diger ? t.Value.Grup == Diger : t.Value.Grup != grup) continue;
                adlar.Add("@k" + adlar.Count);
                p.Add(VeriTabani.Parametre(adlar[adlar.Count - 1], t.Key));
            }
            return " AND l.Islem " + (diger ? "NOT IN (" : "IN (") + string.Join(", ", adlar) + ")";
        }
    }
}
