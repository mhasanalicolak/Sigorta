using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using SigortaPoliceYonetimi.Models;

namespace SigortaPoliceYonetimi.Data
{
    /// <summary>
    /// Yönetici: veritabanının tam yedeğini alır ve doğrular. Dosyayı SQL Server kendi yedek klasörüne yazar.
    /// Geri yükleme uygulamadan yapılmaz.
    /// </summary>
    public class YedekIslemleri
    {
        /// <summary>Yedek alma ve doğrulamanın her biri için üst süre (saniye).</summary>
        private const int SureSiniri = 1800;

        private static int suruyor;
        private readonly VeriTabani vt = new VeriTabani();

        /// <summary>Son <see cref="SonYedek"/> çağrısında yedek geçmişi okunabildi mi? (Okunamadıysa "Bilinmiyor", okunduysa "hiç alınmadı".)</summary>
        public bool GecmisOkundu { get; private set; }

        /// <summary>
        /// Yedeği alır, doğrular ve dosyanın tam yolunu döndürür. Uzun sürebilir; arka planda çağrılmalıdır.
        /// Yetki, disk ve doğrulama sorunlarında <see cref="InvalidOperationException"/> ile anlaşılır bir açıklama döner.
        /// </summary>
        public string YedekAl()
        {
            return YedekAl(null);
        }

        /// <param name="klasor">Boşsa SQL Server'ın varsayılan yedek klasörü kullanılır.</param>
        internal string YedekAl(string klasor)
        {
            Oturum.YetkiIste();
            int? kullaniciId = Oturum.KullaniciId;   // yedek sürerken oturum kapanabilir
            if (Interlocked.CompareExchange(ref suruyor, 1, 0) != 0)
                throw new InvalidOperationException("Şu anda bir yedek alınıyor. Bitmesini bekleyin.");
            try
            {
                string yol;
                using (SqlConnection baglanti = new SqlConnection(vt.BaglantiDizesi))
                {
                    baglanti.Open();
                    yol = YoluBul(baglanti, klasor);
                    try
                    {
                        Calistir(baglanti, "BACKUP DATABASE ' + QUOTENAME(DB_NAME()) + N' TO DISK = @yol WITH COPY_ONLY, CHECKSUM, FORMAT, INIT", yol);
                    }
                    catch (SqlException ex)
                    {
                        string neden = YedekHatasi(ex);
                        if (neden == null) throw;
                        throw new InvalidOperationException(neden, ex);
                    }
                    try
                    {
                        Calistir(baglanti, "RESTORE VERIFYONLY FROM DISK = @yol WITH CHECKSUM", yol);
                    }
                    catch (SqlException ex)
                    {
                        throw new InvalidOperationException("Yedek dosyası yazıldı ama doğrulanamadı: " + DosyaAdi(yol)
                            + ". Bu dosyaya güvenmeyin, yedeği yeniden alın.", ex);
                    }
                }
                Logla(DosyaAdi(yol), kullaniciId);
                return yol;
            }
            finally { Interlocked.Exchange(ref suruyor, 0); }
        }

        /// <summary>Bu veritabanının son tam yedeğinin tarihi; hiç alınmadıysa ya da yedek geçmişi okunamıyorsa null.</summary>
        public DateTime? SonYedek()
        {
            Oturum.YetkiIste();
            GecmisOkundu = false;
            try
            {
                // Windows'un disk kopyaları (snapshot) yedek dosyası bırakmadığı için sayılmaz
                object t = vt.ExecuteScalar(@"SELECT MAX(backup_finish_date) FROM msdb.dbo.backupset
                    WHERE database_name = DB_NAME() AND type = 'D' AND is_snapshot = 0");
                GecmisOkundu = true;
                return t == null || t == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(t);
            }
            catch (SqlException ex)
            {
                if (!Var(ex, 229, 230, 297, 300, 916)) LogYazici.HataYaz(ex);   // yetki yoksa sessizce geçilir
                return null;
            }
        }

        /// <summary>Tam yoldan yalnız dosya adı.</summary>
        internal static string DosyaAdi(string yol) { return yol.Substring(yol.LastIndexOfAny(new[] { '\\', '/' }) + 1); }

        // ---------------- İç işler ----------------

        /// <summary>&lt;klasör&gt;\&lt;veritabanı&gt;_yyyyMMdd_HHmmss.bak; saat sunucunun saatidir.</summary>
        private static string YoluBul(SqlConnection baglanti, string klasor)
        {
            using (SqlCommand k = new SqlCommand(
                "SELECT DB_NAME(), CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(4000)), GETDATE()", baglanti))
            using (SqlDataReader o = k.ExecuteReader())
            {
                o.Read();
                string ad = Regex.Replace(o.GetString(0), "[\\\\/:*?\"<>|]", "_");
                if (string.IsNullOrWhiteSpace(klasor)) klasor = o.IsDBNull(1) ? null : o.GetString(1);
                if (string.IsNullOrWhiteSpace(klasor))
                    throw new InvalidOperationException("SQL Server'ın yedek klasörü bulunamadı. Yedeği SQL Server Management Studio'dan alın.");
                string ayrac = klasor.StartsWith("/") ? "/" : "\\";
                return klasor.TrimEnd('\\', '/') + ayrac + ad + "_" + o.GetDateTime(2).ToString("yyyyMMdd_HHmmss",
                    System.Globalization.CultureInfo.InvariantCulture) + ".bak";
            }
        }

        /// <summary>Komutu veritabanı adı QUOTENAME ile, yol parametreyle verilerek çalıştırır.</summary>
        private static void Calistir(SqlConnection baglanti, string komut, string yol)
        {
            using (SqlCommand k = new SqlCommand("DECLARE @sql NVARCHAR(MAX) = N'" + komut + "'; EXEC sys.sp_executesql @sql, N'@yol NVARCHAR(4000)', @yol = @yol;", baglanti))
            {
                k.CommandTimeout = SureSiniri;
                k.Parameters.Add("@yol", SqlDbType.NVarChar, 4000).Value = yol;
                k.ExecuteNonQuery();
            }
        }

        /// <summary>SQL Server'ın hatasını kullanıcıya söylenecek yazıya çevirir; tanınmıyorsa null.</summary>
        private static string YedekHatasi(SqlException ex)
        {
            if (Var(ex, -2)) return "Yedek alma çok uzun sürdü ve durduruldu. Bilgisayar yoğun değilken tekrar deneyin.";
            if (Var(ex, 262, 229, 916))
                return "Veritabanı hesabınızın yedek alma yetkisi yok. SQL Server yöneticisinden yedek alma yetkisi isteyin.";
            if (Var(ex, 3257) || SistemHatasi(ex, 112))
                return "Yedek için diskte yeterli boş yer yok. Diskte yer açıp tekrar deneyin.";
            if (SistemHatasi(ex, 5)) return "SQL Server yedek klasörüne yazamıyor. Klasörün yazma iznini denetleyin.";
            if (SistemHatasi(ex, 2) || SistemHatasi(ex, 3)) return "SQL Server'ın yedek klasörü bulunamadı. Klasörün yerinde olduğunu denetleyin.";
            if (Var(ex, 3043, 824)) return "Veritabanında bozuk bir bölüm bulundu, yedek alınamadı. SQL Server yöneticisine haber verin.";
            if (Var(ex, 3201, 3202, 3271)) return "Yedek dosyası yazılamadı. Diski ve SQL Server'ın yedek klasörünü denetleyin.";
            if (Var(ex, 3013)) return "Yedek alınamadı. Biraz bekleyip tekrar deneyin.";
            return null;
        }

        private static bool Var(SqlException ex, params int[] numaralar)
        {
            return ex.Errors.Cast<SqlError>().Any(h => numaralar.Contains(h.Number));
        }

        /// <summary>Hata yazısında Windows'un hata numarası geçiyor mu? Yazı sunucunun dilinde gelir, "112(" kısmı değişmez.</summary>
        private static bool SistemHatasi(SqlException ex, int numara)
        {
            return ex.Errors.Cast<SqlError>().Any(h => (h.Number == 3201 || h.Number == 3202 || h.Number == 3271)
                && Regex.IsMatch(h.Message, @"\s" + numara + @"\s*\("));
        }

        /// <summary>Log yazılamasa da alınmış yedek geçerlidir; hata dosyaya not edilir.</summary>
        private void Logla(string dosya, int? kullaniciId)
        {
            try
            {
                using (LogYazici log = new LogYazici(vt.BaglantiDizesi))
                    log.Yaz("VeritabaniYedegi", "Veritabanı yedeği alındı ve doğrulandı: " + dosya, kullaniciId);
            }
            catch (SqlException ex) { LogYazici.HataYaz(ex); }
        }
    }
}
