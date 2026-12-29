using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;

namespace SigortaPoliceYonetimi.Forms
{
    /// <summary>Yönetici penceresi: veritabanı yedeği alır ve son yedeğin tarihini gösterir. Geri yükleme burada yapılmaz.</summary>
    public class YedekForm : HesapPenceresi
    {
        private const int Sol = 30, Gen = 420;
        private readonly YedekIslemleri islemler = new YedekIslemleri();
        private readonly Label lblSonYedek, lblSonuc;
        private readonly Button btnYedekAl;

        public YedekForm()
        {
            Text = "Sigorta360 – Veritabanı yedeği";
            StartPosition = FormStartPosition.CenterParent;
            YaziEkle(this, "Veritabanı yedeği", BaslikYazisi, Tema.Metin, Sol, 20, Gen);
            Paragraf("Bütün kayıtların bir kopyası, veritabanının bulunduğu bilgisayarda SQL Server'ın yedek klasörüne yazılır. "
                + "Alınan dosyayı USB bellek gibi ayrı bir yere kopyalayın.", 62, 52);
            YaziEkle(this, "Son yedek", EtiketYazisi, Tema.IkincilMetin, Sol, 126, Gen);
            lblSonYedek = YaziEkle(this, "Okunuyor…", AltYazi, Tema.Metin, Sol, 147, Gen);
            lblSonYedek.Name = "lblSonYedek";

            btnYedekAl = DugmeEkle(this, "Yedek al", Sol, 184, Gen, 0, true);
            btnYedekAl.Name = "btnYedekAl";
            btnYedekAl.Click += YedekAl;
            lblSonuc = Paragraf("", 234, 72);
            lblSonuc.Name = "lblSonuc";

            Paragraf("TC kimlik numaraları şifreli olduğu için TC anahtarının yedeğini de ayrıca saklayın (Hesap ayarları).", 312, 36);
            Paragraf("Geri yükleme SQL Server Management Studio'dan yapılır.", 352, 20);
            Button btnKapat = DugmeEkle(this, "Kapat", Sol + Gen - 110, 386, 110, 1, false);
            btnKapat.DialogResult = DialogResult.Cancel;
            CancelButton = btnKapat;
            AcceptButton = btnYedekAl;
            ClientSize = new Size(Gen + 2 * Sol, 442);
            Load += (s, e) => SonYedegiYaz();
        }

        private Label Paragraf(string yazi, int y, int boy)
        {
            Label l = YaziEkle(this, yazi, Tema.Yazi, Tema.IkincilMetin, Sol, y, Gen);
            l.Height = boy;
            return l;
        }

        private void SonYedegiYaz()
        {
            try
            {
                DateTime? t = islemler.SonYedek();
                lblSonYedek.Text = t.HasValue ? t.Value.ToString("d MMMM yyyy, HH:mm", ListeBicimi.Tr)
                    : islemler.GecmisOkundu ? "Henüz yedek alınmadı" : "Bilinmiyor";
            }
            catch (UnauthorizedAccessException ex)
            {
                lblSonYedek.Text = ex.Message;
                btnYedekAl.Enabled = false;
            }
        }

        private async void YedekAl(object sender, EventArgs e)
        {
            Mesgul(true);
            btnYedekAl.Text = "Yedek alınıyor…";
            SonucYaz("Yedek alınıp doğrulanıyor. Bu işlem birkaç dakika sürebilir; pencereyi kapatmayın.", Tema.IkincilMetin);
            lblSonuc.Enabled = true;   // sürerken okunaklı kalsın
            string yol = null;
            Exception hata = null;
            try { yol = await Task.Run(() => islemler.YedekAl()); }
            catch (Exception ex) { hata = ex; }
            if (Kapandi) return;

            Mesgul(false);
            btnYedekAl.Text = "Yedek al";
            btnYedekAl.Focus();
            if (hata == null)
            {
                Basarili(yol);
                SonYedegiYaz();
                return;
            }
            SonucYaz("Yedek alınamadı.", Tema.Hata);
            if (hata is InvalidOperationException)
            {
                LogYazici.HataYaz(hata);
                Mesaj.Hata(this, "Yedek alınamadı", hata.Message);
            }
            else if (hata is UnauthorizedAccessException) Mesaj.Uyari(this, "Yetkiniz yok", hata.Message);
            else BeklenmeyenHata("Yedek alınamadı", hata);
        }

        private void Basarili(string yol) { SonucYaz("Yedek alındı ve doğrulandı:\n" + yol, Tema.Basari); }

        private void SonucYaz(string yazi, Color renk)
        {
            lblSonuc.ForeColor = renk;
            lblSonuc.Text = yazi;
        }
    }
}
