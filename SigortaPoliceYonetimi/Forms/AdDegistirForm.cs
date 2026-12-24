using System;
using System.Drawing;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;
using SigortaPoliceYonetimi.Models;

namespace SigortaPoliceYonetimi.Forms
{
    /// <summary>Hesap ayarları: kişi kendi adını ve soyadını düzenler. Kaydedilince sonuç OK olur.</summary>
    public class AdDegistirForm : HesapPenceresi
    {
        private readonly HesapIslemleri islemler = new HesapIslemleri();
        private readonly TextBox txtAd, txtSoyad;

        public AdDegistirForm()
        {
            EksikBilgi kayitli = islemler.EksikBilgiler(Oturum.KullaniciId ?? 0);
            Text = "Ad ve soyadı düzenle";
            StartPosition = FormStartPosition.CenterParent;
            YaziEkle(this, "Ad ve soyad", BaslikYazisi, Tema.Metin, 30, 20, 380);
            int y = 66;
            if (Oturum.MusteriMi)
            {
                YaziEkle(this, "Yalnız hesabınızda görünen ad değişir. Poliçelerinizdeki müşteri adının değişmesi için acentenize başvurun.",
                    Tema.Yazi, Tema.IkincilMetin, 30, 62, 380).Height = 36;
                y = 108;
            }
            txtAd = KutuEkle(this, "Ad", 30, y, 380, 50, 0);
            txtSoyad = KutuEkle(this, "Soyad", 30, y + SatirBoyu, 380, 50, 1);
            txtAd.Name = "txtAd";
            txtSoyad.Name = "txtSoyad";
            txtAd.Text = kayitli.Ad;
            txtSoyad.Text = kayitli.Soyad;
            y += 6 + 2 * SatirBoyu;
            Button btnKaydet = DugmeEkle(this, "Kaydet", 30, y, 380, 2, true);
            btnKaydet.Click += Kaydet_Click;
            Button btnVazgec = DugmeEkle(this, "Vazgeç", 30, y + 50, 380, 3, false);
            btnVazgec.DialogResult = DialogResult.Cancel;
            ClientSize = new Size(440, y + 110);
            AcceptButton = btnKaydet;
            CancelButton = btnVazgec;
        }

        private void Kaydet_Click(object sender, EventArgs e)
        {
            KutuCercevesi.HatalariTemizle(this);
            string adHatasi = Kullanici.AdKurali(txtAd.Text, "Adınızı"), soyadHatasi = Kullanici.AdKurali(txtSoyad.Text, "Soyadınızı");
            if (adHatasi != null) KutuCercevesi.HataGoster(txtAd, adHatasi);
            if (soyadHatasi != null) KutuCercevesi.HataGoster(txtSoyad, soyadHatasi);
            if (adHatasi != null || soyadHatasi != null) return;
            try
            {
                islemler.AdDegistir(Oturum.KullaniciId ?? 0, txtAd.Text, txtSoyad.Text);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is UnauthorizedAccessException)
            {
                Mesaj.Uyari(this, "Ad değiştirilemedi", ex.Message);
            }
            catch (Exception ex) { BeklenmeyenHata("Ad değiştirilemedi", ex); }
        }
    }
}
