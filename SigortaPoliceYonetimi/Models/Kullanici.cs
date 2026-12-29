using System;

namespace SigortaPoliceYonetimi.Models
{
    /// <summary>Uygulama kullanıcısının rolü. Veritabanındaki Rol sütunuyla aynı adlar.</summary>
    public enum KullaniciRolu
    {
        Acente,
        HasarUzmani,
        Yonetici,
        /// <summary>Kendi hesabını açan müşteri; yalnız kendi poliçe, hasar ve ödemelerini görür.</summary>
        Musteri
    }

    /// <summary>Sisteme giriş yapan kullanıcı (acente, hasar uzmanı veya yönetici).</summary>
    public class Kullanici
    {
        public int KullaniciId { get; private set; }
        public string KullaniciAdi { get; private set; }
        public string AdSoyad { get; private set; }
        public KullaniciRolu Rol { get; private set; }
        /// <summary>Müşteri hesabının bağlı olduğu müşteri kaydı (personelde ve bağlanmamış hesapta null).</summary>
        public int? MusteriId { get; private set; }

        public Kullanici(int kullaniciId, string kullaniciAdi, string adSoyad, string rol, int? musteriId = null)
        {
            if (kullaniciId <= 0)
                throw new ArgumentException("Geçersiz kullanıcı numarası.", nameof(kullaniciId));
            if (string.IsNullOrWhiteSpace(kullaniciAdi))
                throw new ArgumentException("Kullanıcı adı boş olamaz.", nameof(kullaniciAdi));

            KullaniciRolu r;
            if (!Enum.TryParse(rol, out r))
                throw new ArgumentException("Bilinmeyen rol: " + rol, nameof(rol));

            KullaniciId = kullaniciId;
            KullaniciAdi = kullaniciAdi;
            AdSoyad = adSoyad;
            Rol = r;
            MusteriId = musteriId;
        }

        /// <summary>
        /// Ad ya da soyad kuralı: zorunlu, 2–50 karakter; harf, boşluk, kesme işareti, tire ve nokta. Uygunsa null döner.
        /// </summary>
        /// <param name="ne">Mesajın başı: "Adınızı", "Soyadı" gibi.</param>
        public static string AdKurali(string deger, string ne)
        {
            string d = AdDuzelt(deger);
            if (d.Length == 0) return ne + " yazın.";
            if (d.Length < 2 || d.Length > 50) return "2–50 karakter olmalıdır.";
            int harf = 0;
            foreach (char c in d)
            {
                if (char.IsLetter(c)) harf++;
                else if (" '’-.".IndexOf(c) < 0) return "Yalnız harf yazın.";
            }
            return harf < 2 ? "En az 2 harf olmalıdır." : null;
        }

        /// <summary>Baştaki, sondaki ve arka arkaya gelen boşlukları temizler.</summary>
        public static string AdDuzelt(string deger)
        {
            return string.Join(" ", (deger ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Kullanıcının rolü verilen rollerden biri mi? Yönetici her şeye yetkilidir.</summary>
        public bool Yetkili(params KullaniciRolu[] roller)
        {
            if (Rol == KullaniciRolu.Yonetici) return true;
            return Array.IndexOf(roller, Rol) >= 0;
        }

        /// <summary>Rolün ekranda görünen adı.</summary>
        public string RolAdi
        {
            get
            {
                switch (Rol)
                {
                    case KullaniciRolu.HasarUzmani: return "Hasar Uzmanı";
                    case KullaniciRolu.Yonetici: return "Yönetici";
                    case KullaniciRolu.Musteri: return "Müşteri";
                    default: return "Acente";
                }
            }
        }

        public override string ToString()
        {
            return AdSoyad + " (" + RolAdi + ")";
        }
    }

    /// <summary>Açık oturumu (giriş yapan kullanıcıyı) uygulama boyunca tutar.</summary>
    public static class Oturum
    {
        public static Kullanici Aktif { get; private set; }

        /// <summary>Giriş yapılmamışsa null (loglarda kullanıcı boş kalır).</summary>
        public static int? KullaniciId
        {
            get { return Aktif == null ? (int?)null : Aktif.KullaniciId; }
        }

        public static void Ac(Kullanici kullanici)
        {
            if (kullanici == null) throw new ArgumentNullException(nameof(kullanici));
            Aktif = kullanici;
        }

        public static void Kapat()
        {
            Aktif = null;
        }

        /// <summary>Oturumdaki kişinin adı değişince çalışır (hesap kartı ve karşılama yazısı yenilensin).</summary>
        public static event Action AdYenilendi;

        /// <summary>Kendi adını değiştiren kişinin açık oturumunu günceller.</summary>
        public static void AdDegisti(string adSoyad)
        {
            if (Aktif == null || Aktif.AdSoyad == adSoyad) return;
            Aktif = new Kullanici(Aktif.KullaniciId, Aktif.KullaniciAdi, adSoyad, Aktif.Rol.ToString(), Aktif.MusteriId);
            if (AdYenilendi != null) AdYenilendi();
        }

        /// <summary>Oturumdaki kişi müşteri mi? (Yetkili(Musteri) yöneticide de true döndüğü için ayrı denetlenir.)</summary>
        public static bool MusteriMi
        {
            get { return Aktif != null && Aktif.Rol == KullaniciRolu.Musteri; }
        }

        /// <summary>
        /// Veri değiştiren işlemlerin başında çağrılır: oturum yoksa ya da rol uygun değilse
        /// <see cref="UnauthorizedAccessException"/> fırlatır. Düğmeyi gizlemek tek başına yetki denetimi değildir.
        /// </summary>
        public static void YetkiIste(params KullaniciRolu[] roller)
        {
            if (Aktif == null) throw new UnauthorizedAccessException("Bu işlem için giriş yapmanız gerekiyor.");
            if (!Aktif.Yetkili(roller)) throw new UnauthorizedAccessException("Bu işlem için yetkiniz yok (" + Aktif.RolAdi + ").");
        }

        /// <summary>Oturumdaki kullanıcı verilen rollerden birine sahip mi?</summary>
        public static bool Yetkili(params KullaniciRolu[] roller)
        {
            return Aktif != null && Aktif.Yetkili(roller);
        }
    }
}
