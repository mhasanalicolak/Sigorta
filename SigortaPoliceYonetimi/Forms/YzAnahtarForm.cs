using System;
using System.Drawing;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;

namespace SigortaPoliceYonetimi.Forms
{
    /// <summary>Yönetici: Gemini anahtarını girer ya da siler. Kayıtlı anahtar ekranda gösterilmez.</summary>
    public class YzAnahtarForm : HesapPenceresi
    {
        private readonly TextBox txtAnahtar;

        public YzAnahtarForm()
        {
            Text = "Yapay zeka anahtarı";
            StartPosition = FormStartPosition.CenterParent;
            bool var = GeminiAnahtari.Var;
            YaziEkle(this, "Gemini anahtarı", BaslikYazisi, Tema.Metin, 30, 20, 400);
            YaziEkle(this, "Google AI Studio'dan (aistudio.google.com) aldığınız anahtarı yapıştırın. Anahtar yalnız bu bilgisayarda şifreli saklanır; "
                + "kimseyle paylaşmayın.", Tema.Yazi, Tema.IkincilMetin, 30, 62, 400).Height = 52;
            txtAnahtar = KutuEkle(this, var ? "Yeni anahtar (kayıtlı bir anahtar var)" : "Anahtar", 30, 122, 400, 200, 0);
            txtAnahtar.UseSystemPasswordChar = true;
            int y = 128 + SatirBoyu;
            Button kaydet = DugmeEkle(this, "Kaydet", 30, y, 400, 1, true);
            kaydet.Click += (s, e) =>
            {
                try
                {
                    GeminiAnahtari.Kaydet(txtAnahtar.Text);
                    Mesaj.Bilgi(Owner, "Yapay zeka anahtarı kaydedildi.");
                    DialogResult = DialogResult.OK;
                }
                catch (ArgumentException ex) { KutuCercevesi.HataGoster(txtAnahtar, ListeBicimi.IlkSatir(ex.Message)); }
                catch (Exception ex) { BeklenmeyenHata("Anahtar kaydedilemedi", ex); }
            };
            AcceptButton = kaydet;
            y += 52;
            if (var)
            {
                Button sil = DugmeEkle(this, "Kayıtlı anahtarı sil", 30, y, 400, 2, false);
                sil.Click += (s, e) =>
                {
                    if (!Mesaj.Onay(this, "Anahtar silinsin mi?", "Yeni anahtar girilene kadar yapay zeka ön analizi çalışmaz.", "Anahtarı sil", true)) return;
                    try { GeminiAnahtari.Sil(); DialogResult = DialogResult.OK; }
                    catch (Exception ex) { BeklenmeyenHata("Anahtar silinemedi", ex); }
                };
                y += 46;
            }
            ClientSize = new Size(460, y + 16);
        }
    }
}
