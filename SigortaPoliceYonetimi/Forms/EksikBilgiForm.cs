using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;
using SigortaPoliceYonetimi.Models;

namespace SigortaPoliceYonetimi.Forms
{
    /// <summary>
    /// Giriş sonrası zorunlu adım: eksik ad soyad ve/veya yöneticinin verdiği şifrenin yerine yeni şifre. Yalnız eksik olan
    /// sorulur. Tamamlanınca sonuç OK olur; vazgeçilirse çağıran (Program) oturumu kapatır.
    /// </summary>
    public class EksikBilgiForm : HesapPenceresi
    {
        private readonly EksikBilgi eksik;
        private readonly TextBox txtAd, txtSoyad, txtYeni, txtYeni2;

        public EksikBilgiForm(EksikBilgi eksik)
        {
            if (eksik == null) throw new ArgumentNullException(nameof(eksik));
            this.eksik = eksik;
            Text = "Sigorta360 – Hesabınızı tamamlayın";
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;   // giriş ekranı kapandı: pencere arkada kalırsa bulunabilsin

            YaziEkle(this, eksik.AdGerekli && eksik.SifreGerekli ? "Hesabınızı tamamlayın" : eksik.SifreGerekli ? "Yeni şifre belirleyin" : "Adınızı tamamlayın",
                BaslikYazisi, Tema.Metin, 30, 20, 380);
            string neden = (eksik.AdGerekli ? "Hesabınızda soyadınız eksik. " : "")
                + (eksik.SifreGerekli ? "Şifrenizi yönetici verdi; kendi şifrenizi belirleyin." : "");
            YaziEkle(this, neden + (eksik.AdGerekli && !eksik.SifreGerekli ? "Devam etmek için adınızı ve soyadınızı yazın." : ""),
                Tema.Yazi, Tema.IkincilMetin, 30, 62, 380).Height = 36;
            int y = 104, sekme = 0;
            if (eksik.AdGerekli)
            {
                txtAd = KutuEkle(this, "Ad", 30, y, 380, 50, sekme++);
                txtSoyad = KutuEkle(this, "Soyad", 30, y + SatirBoyu, 380, 50, sekme++);
                txtAd.Name = "txtAd";
                txtSoyad.Name = "txtSoyad";
                txtAd.Text = eksik.Ad;
                txtSoyad.Text = eksik.Soyad;
                ActiveControl = eksik.Ad.Length == 0 ? txtAd : txtSoyad;
                y += 2 * SatirBoyu;
            }
            if (eksik.SifreGerekli)
            {
                YaziEkle(this, "En az 8 karakter; harf ve rakam içermeli.", Tema.Yazi, Tema.IkincilMetin, 30, y, 380);
                y += 26;
                txtYeni = KutuEkle(this, "Yeni şifre", 30, y, 380, 50, sekme++);
                txtYeni2 = KutuEkle(this, "Yeni şifre (tekrar)", 30, y + SatirBoyu, 380, 50, sekme++);
                txtYeni.Name = "txtYeni";
                txtYeni2.Name = "txtYeni2";
                txtYeni.UseSystemPasswordChar = txtYeni2.UseSystemPasswordChar = true;
                y += 2 * SatirBoyu;
            }
            Button btnKaydet = DugmeEkle(this, "Kaydet ve devam et", 30, y + 6, 380, sekme++, true);
            btnKaydet.Click += Kaydet_Click;
            Button btnVazgec = DugmeEkle(this, "Vazgeç ve giriş ekranına dön", 30, y + 56, 380, sekme, false);
            btnVazgec.DialogResult = DialogResult.Cancel;
            ClientSize = new Size(440, y + 116);
            AcceptButton = btnKaydet;
            CancelButton = btnVazgec;
        }

        private async void Kaydet_Click(object sender, EventArgs e)
        {
            KutuCercevesi.HatalariTemizle(this);
            string ad = null, soyad = null, yeni = null;
            bool hataVar = false;
            Action<TextBox, string> hata = (kutu, mesaj) =>
            {
                if (mesaj == null) return;
                KutuCercevesi.HataGoster(kutu, mesaj);
                hataVar = true;
            };
            if (eksik.AdGerekli)
            {
                ad = txtAd.Text;
                soyad = txtSoyad.Text;
                hata(txtAd, Kullanici.AdKurali(ad, "Adınızı"));
                hata(txtSoyad, Kullanici.AdKurali(soyad, "Soyadınızı"));
            }
            if (eksik.SifreGerekli)
            {
                yeni = txtYeni.Text;
                string kural = HesapIslemleri.SifreKurali(yeni);
                hata(txtYeni, kural);
                if (kural == null && yeni != txtYeni2.Text) hata(txtYeni2, "Şifreler aynı değil.");
            }
            if (hataVar) return;

            int id = Oturum.KullaniciId ?? 0;
            Mesgul(true);
            try
            {
                await Task.Run(() => new HesapIslemleri().EksikleriTamamla(id, ad, soyad, yeni));
                if (Kapandi) return;
                Mesgul(false);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                if (Kapandi) return;
                Mesgul(false);
                ArgumentException alan = ex as ArgumentException;
                if (alan != null)
                    KutuCercevesi.HataGoster(alan.ParamName == "ad" ? txtAd : alan.ParamName == "soyad" ? txtSoyad : txtYeni, ListeBicimi.IlkSatir(ex.Message));
                else if (ex is InvalidOperationException || ex is UnauthorizedAccessException) Mesaj.Uyari(this, "Bilgiler kaydedilemedi", ex.Message);
                else BeklenmeyenHata("Bilgiler kaydedilemedi", ex);
            }
        }
    }
}
