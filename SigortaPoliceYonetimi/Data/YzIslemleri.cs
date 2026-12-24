using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SigortaPoliceYonetimi.Models;

namespace SigortaPoliceYonetimi.Data
{
    /// <summary>Hasar fotoğrafının yapay zeka ön analizi: hazırlama, analiz ve sonucu kaydetme. Hasarın kararını değiştirmez.</summary>
    public class YzIslemleri
    {
        /// <summary>Tek analizde gönderilen en çok fotoğraf (en yeniler).</summary>
        public const int EnCokFotograf = 3;
        private const int UzunKenar = 1280;
        private const long EnCokPiksel = 60000000;

        private readonly VeriTabani vt = new VeriTabani();
        private readonly HasarIslemleri hasarlar = new HasarIslemleri();
        private readonly IHasarAnalizci analizci;

        public YzIslemleri() : this(new GeminiAnalizci()) { }

        /// <summary>Başka bir analiz yöntemiyle (testler, ileride kendi modelimiz).</summary>
        public YzIslemleri(IHasarAnalizci analizci)
        {
            if (analizci == null) throw new ArgumentNullException(nameof(analizci));
            this.analizci = analizci;
        }

        public IHasarAnalizci Analizci { get { return analizci; } }

        /// <summary>
        /// Hasarın fotoğraflarını analiz eder ve sonucu kaydeder. Yalnız karar bekleyen hasarda, hasar uzmanı ve yönetici yapabilir.
        /// Analiz sırasında hasar karara bağlanırsa sonuç kaydedilmez.
        /// </summary>
        public async Task<HasarAnalizi> AnalizEtAsync(int hasarId, CancellationToken iptal)
        {
            Oturum.YetkiIste(KullaniciRolu.HasarUzmani);
            HasarAnalizIstegi istek = await Task.Run(() => IstekHazirla(hasarId), iptal);
            HasarAnalizi sonuc = await analizci.AnalizEtAsync(istek, iptal);
            await Task.Run(() => Kaydet(hasarId, sonuc));
            return sonuc;
        }

        private HasarAnalizIstegi IstekHazirla(int hasarId)
        {
            Hasar h = hasarlar.Getir(hasarId);
            if (h == null) throw new InvalidOperationException("Hasar kaydı bulunamadı. Listeyi yenileyin.");
            if (h.Durum != Hasar.Beklemede) throw new InvalidOperationException("Karara bağlanmış hasar yeniden analiz edilemez.");
            List<byte[]> hazir = new List<byte[]>();
            foreach (byte[] f in Enumerable.Reverse(hasarlar.FotografBaytlari(hasarId)))
            {
                byte[] temiz = FotografHazirla(f);
                if (temiz != null) hazir.Add(temiz);
                if (hazir.Count == EnCokFotograf) break;
            }
            if (hazir.Count == 0) throw new InvalidOperationException("Analiz için JPG ya da PNG bir fotoğraf ekleyin.");
            return new HasarAnalizIstegi(h.Police.Tur, KisiselBilgiGizle(h.Aciklama), hazir);
        }

        private void Kaydet(int hasarId, HasarAnalizi a)
        {
            vt.IslemIcinde(b =>
            {
                int n = b.ExecuteNonQuery(@"
                    UPDATE Hasarlar SET YzHasarTuru = @tur, YzSiddet = @siddet, YzTahminiTutar = @tutar, YzOzet = @ozet, YzUyari = @uyari,
                           YzTarih = GETDATE(), YzKaynak = @kaynak
                    WHERE HasarId = @id AND Durum = N'Beklemede'",
                    VeriTabani.Parametre("@tur", a.HasarTuru), VeriTabani.Parametre("@siddet", a.Siddet), VeriTabani.Parametre("@tutar", a.TahminiTutar),
                    VeriTabani.Parametre("@ozet", a.Ozet), VeriTabani.Parametre("@uyari", a.Uyari),
                    VeriTabani.Parametre("@kaynak", analizci.Ad), VeriTabani.Parametre("@id", hasarId));
                if (n == 0) throw new InvalidOperationException("Hasar bu sırada karara bağlandı; analiz kaydedilmedi.");
                b.Logla("YzAnaliz", "Hasar #" + hasarId + " için yapay zeka ön analizi yapıldı (" + analizci.Ad + ").");
            });
        }

        // ---------------- Kişisel bilgiyi azaltma ----------------

        private static readonly Regex Eposta = new Regex(@"[^\s@]+@[^\s@]+\.[^\s@]+", RegexOptions.CultureInvariant);
        private static readonly Regex Iban = new Regex(@"\bTR(?:[ -]?\d){24}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Plaka = new Regex(@"\b(?:0[1-9]|[1-7]\d|8[01])[ -]?[A-ZÇĞİÖŞÜ]{1,3}[ -]?\d{2,5}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex PoliceNo = new Regex(@"\b[A-Z]{3}-\d{4}-\d{4,}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Telefon = new Regex(@"\b0?5\d{2}[ .-]?\d{3}[ .-]?\d{2}[ .-]?\d{2}\b", RegexOptions.CultureInvariant);   // noktalı yazım; tarihler etkilenmesin
        private static readonly Regex UzunSayi = new Regex(@"\+?\d(?:[ ()-]{0,2}\d){6,}", RegexOptions.CultureInvariant);

        /// <summary>Açıklamadaki e-posta, IBAN, poliçe no, plaka, telefon ve TC gibi uzun sayıları "[gizlendi]" yapar.</summary>
        public static string KisiselBilgiGizle(string metin)
        {
            string t = metin ?? "";
            foreach (Regex r in new[] { Eposta, Iban, PoliceNo, Telefon, UzunSayi, Plaka }) t = r.Replace(t, "[gizlendi]");
            return t;
        }

        /// <summary>
        /// Fotoğrafı yeniden çizer: uzun kenar en çok 1280 px, yön düzeltilmiş, konum ve cihaz bilgisi olmayan JPEG.
        /// Okunamayan ya da desteklenmeyen (WEBP) içerikte null.
        /// </summary>
        public static byte[] FotografHazirla(byte[] veri)
        {
            try
            {
                using (MemoryStream giris = new MemoryStream(veri))
                using (Image kaynak = Image.FromStream(giris, false, false))
                {
                    if ((long)kaynak.Width * kaynak.Height > EnCokPiksel) return null;
                    const int yonAlani = 0x0112;   // EXIF: telefonu yan tutunca kaydedilen dönüş
                    if (kaynak.PropertyIdList.Contains(yonAlani))
                    {
                        byte[] y = kaynak.GetPropertyItem(yonAlani).Value;
                        int yon = y != null && y.Length > 0 ? y[0] : 1;
                        if (yon == 3) kaynak.RotateFlip(RotateFlipType.Rotate180FlipNone);
                        else if (yon == 6) kaynak.RotateFlip(RotateFlipType.Rotate90FlipNone);
                        else if (yon == 8) kaynak.RotateFlip(RotateFlipType.Rotate270FlipNone);
                    }
                    double oran = Math.Min(1.0, (double)UzunKenar / Math.Max(kaynak.Width, kaynak.Height));
                    using (Bitmap yeni = new Bitmap(Math.Max(1, (int)(kaynak.Width * oran)), Math.Max(1, (int)(kaynak.Height * oran)), PixelFormat.Format24bppRgb))
                    {
                        using (Graphics g = Graphics.FromImage(yeni))
                        {
                            g.Clear(Color.White);
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(kaynak, new Rectangle(0, 0, yeni.Width, yeni.Height));
                        }
                        using (MemoryStream cikis = new MemoryStream())
                        using (EncoderParameters p = new EncoderParameters(1))
                        {
                            p.Param[0] = new EncoderParameter(Encoder.Quality, 85L);
                            yeni.Save(cikis, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), p);
                            return cikis.ToArray();
                        }
                    }
                }
            }
            // GDI+ bozuk resimde OutOfMemoryException da fırlatır (bellekle ilgisi yoktur)
            catch (Exception ex) when (ex is ArgumentException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)
            {
                return null;
            }
        }
    }
}
