using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Models;

namespace SigortaPoliceYonetimi.Forms
{
    /// <summary>Yapay zeka ön analizinin ayrıntısı. Yalnız bilgi verir; hasarı onaylamaz, tutarı kendiliğinden doldurmaz.</summary>
    public class YzSonucForm : HesapPenceresi
    {
        private const int Gen = 420, Sol = 30;
        private int y = 20;

        /// <param name="yenilenebilir">"Yeniden analiz et" düğmesi görünsün mü? Basılırsa sonuç Retry olur.</param>
        public YzSonucForm(DataRow yz, bool yenilenebilir)
        {
            Text = "Yapay zeka ön analizi";
            StartPosition = FormStartPosition.CenterParent;
            bool hasarVar = yz["YzSiddet"] != DBNull.Value, ornek = yz["YzTarih"] == DBNull.Value;
            YaziEkle(this, "Yapay zeka ön analizi", BaslikYazisi, Tema.Metin, Sol, y, Gen);
            y += 42;
            Satir(ornek ? "Örnek veridir; gerçek bir analiz değildir."
                : yz["YzKaynak"] + " · " + Convert.ToDateTime(yz["YzTarih"]).ToString("dd.MM.yyyy HH:mm"), Tema.Yazi, Tema.IkincilMetin, 12);
            if (hasarVar)
            {
                Alan("Hasar türü", yz["YzHasarTuru"].ToString());
                Alan("Şiddet", HasarAnalizi.SiddetAdi(yz["YzSiddet"].ToString()));
                Alan("Yaklaşık tutar", yz["YzTahminiTutar"] == DBNull.Value ? "Tahmin edilemedi" : new Prim(Convert.ToDecimal(yz["YzTahminiTutar"])).ToString());
            }
            if (yz["YzOzet"] != DBNull.Value) Alan("Özet", yz["YzOzet"].ToString());
            if (yz["YzUyari"] != DBNull.Value) Kutu(yz["YzUyari"].ToString());
            Satir("Yapay zeka önerisidir, hata yapabilir. Kararı siz verirsiniz.", Tema.KalinYazi, Tema.IkincilMetin, 14);
            Button kapat = DugmeEkle(this, "Kapat", Sol, y, Gen, 0, true);
            kapat.DialogResult = DialogResult.OK;
            AcceptButton = CancelButton = kapat;
            y += 50;
            if (yenilenebilir)
            {
                DugmeEkle(this, "Yeniden analiz et", Sol, y, Gen, 1, false).DialogResult = DialogResult.Retry;
                y += 44;
            }
            ClientSize = new Size(Gen + 2 * Sol, y + 12);
        }

        private static int Boy(string metin, Font f, int gen)
        {
            return TextRenderer.MeasureText(metin, f, new Size(gen, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height + 4;
        }

        private void Satir(string metin, Font f, Color renk, int alt)
        {
            Label l = YaziEkle(this, metin, f, renk, Sol, y, Gen);
            l.Height = Boy(metin, f, Gen);
            y = l.Bottom + alt;
        }

        private void Alan(string ad, string deger)
        {
            YaziEkle(this, ad, EtiketYazisi, Tema.IkincilMetin, Sol, y, Gen);
            y += 21;
            Satir(deger, AltYazi, Tema.Metin, 10);
        }

        private void Kutu(string metin)
        {
            int boy = Boy(metin, Tema.Yazi, Gen - 40) + 24;
            KartPanel k = new KartPanel { Bounds = new Rectangle(Sol, y, Gen, boy), BackColor = Tema.UyariZemini, Dolgu = Tema.UyariZemini, Cerceve = Tema.RozetKenari(Tema.UyariZemini, Tema.Uyari) };
            YaziEkle(k, metin, Tema.Yazi, Tema.Uyari, 16, 12, Gen - 36).Height = boy - 20;
            Controls.Add(k);
            y += boy + 14;
        }
    }
}
