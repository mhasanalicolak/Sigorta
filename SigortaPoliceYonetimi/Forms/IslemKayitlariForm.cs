using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;

namespace SigortaPoliceYonetimi.Forms
{
    /// <summary>Yönetici sayfası: işlem kayıtları. Yalnız okunur; Kullanıcılar sayfasıyla aynı düzendedir.</summary>
    public class IslemKayitlariForm : Form
    {
        private readonly IslemKayitlari islemler = new IslemKayitlari();
        private readonly SatirSecimi secim;
        private IslemKaydiSuzgeci suzgec = new IslemKaydiSuzgeci();
        private DateTime bugun = DateTime.Today;
        private string kayitYazisi = "";
        private bool yuklendi, tarihAyarlaniyor, takvimAcik;
        private DateTimePicker degisenTarih;
        private readonly Timer tarihSayaci = new Timer { Interval = 300 };

        private readonly Panel pnlUst = new Panel { Name = "pnlUst", Dock = DockStyle.Top, Height = 54, TabIndex = 0 };
        private readonly Panel pnlAlt = new Panel { Name = "pnlAlt", Dock = DockStyle.Bottom, Height = 50, TabIndex = 2 };
        private readonly Label lblTur = new Label { Text = "İşlem türü:", AutoSize = true, TabIndex = 0 };
        private readonly ComboBox cmbTur = new ComboBox { Name = "cmbTur", DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, TabIndex = 1, AccessibleName = "İşlem türü" };
        private readonly Label lblTarih = new Label { Text = "Tarih:", AutoSize = true, TabIndex = 2 };
        private readonly DateTimePicker dtpIlk = TarihKutusu("dtpIlk", "Başlangıç tarihi", 3);
        private readonly Label lblAra2 = new Label { Text = "–", AutoSize = true, TabIndex = 4 };
        private readonly DateTimePicker dtpSon = TarihKutusu("dtpSon", "Bitiş tarihi", 5);
        private readonly Label lblAra = new Label { Text = "Ara (kişi / açıklama):", AutoSize = true, TabIndex = 6 };
        private readonly TextBox txtAra = new TextBox { Name = "txtAra", Width = 230, MaxLength = 100, TabIndex = 7 };
        private readonly Label lblKayitSayisi = new Label { Name = "lblKayitSayisi", AutoSize = true, Location = new Point(12, 17) };
        private readonly Button btnDaha = new Button
        {
            Name = "btnDahaFazla", Text = "Daha fazla göster", Bounds = new Rectangle(820, 9, 156, 32),
            Anchor = AnchorStyles.Top | AnchorStyles.Right, TabIndex = 1
        };
        private readonly DataGridView dgvKayitlar = new DataGridView
        {
            Name = "dgvIslemKayitlari", Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false, RowHeadersVisible = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None, TabIndex = 1
        };

        public IslemKayitlariForm()
        {
            Text = "İşlem kayıtları";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1000, 560);
            MinimumSize = new Size(935, 0);   // süzgeç çubuğunun sığdığı genişlik
            StartPosition = FormStartPosition.CenterParent;

            pnlUst.Controls.AddRange(new Control[] { lblTur, cmbTur, lblTarih, dtpIlk, lblAra2, dtpSon, lblAra, txtAra });
            pnlAlt.Width = ClientSize.Width;   // sağa yaslı düğmeden önce: çapa boşluğu gerçek genişlikle hesaplansın
            pnlAlt.Controls.AddRange(new Control[] { lblKayitSayisi, btnDaha });
            Controls.AddRange(new Control[] { dgvKayitlar, pnlUst, pnlAlt });
            cmbTur.Items.Add("Tümü");
            cmbTur.Items.AddRange(IslemKayitlari.Gruplar);
            cmbTur.SelectedIndex = 0;
            dtpIlk.Value = suzgec.Ilk;
            dtpSon.Value = suzgec.Son;

            Tema.Uygula(this);
            Tema.ButonaIkonKoy(btnDaha, Tema.Ikon.Asagi);
            SuzgeciDiz();

            DisariAktarma.ButonEkle(pnlAlt, "Islem_kayitlari", () => new[] { new AktarilacakTablo("İşlem kayıtları", dgvKayitlar) });
            secim = SatirSecimi.Ekle(dgvKayitlar);
            secim.SecimDegisti += KayitSayisiniGoster;

            cmbTur.SelectedIndexChanged += (s, e) => Listele();
            TarihBagla(dtpIlk);
            TarihBagla(dtpSon);
            Disposed += (s, e) => tarihSayaci.Dispose();   // sayfa kapanınca bekleyen sorgu çalışmaz
            tarihSayaci.Tick += (s, e) => TarihUygula();
            btnDaha.Click += (s, e) => DahaFazla();
            dgvKayitlar.CellFormatting += Renklendir;
            ListeYardimcisi.GecikmeliArama(txtAra, Listele);
            ListeYardimcisi.Kisayollar(this, dgvKayitlar, txtAra, Listele, null, null);
            Load += (s, e) => { yuklendi = true; Listele(); };
            btnDaha.Enabled = false;
        }

        private static DateTimePicker TarihKutusu(string ad, string aciklama, int sekme)
        {
            return new DateTimePicker { Name = ad, AccessibleName = aciklama, Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy", Width = 118, TabIndex = sekme };
        }

        /// <summary>Etiket ve çerçeveli kutuları aynı orta çizgiye dizer (diğer listelerle aynı boşluklar).</summary>
        private void SuzgeciDiz()
        {
            foreach (Control k in new Control[] { cmbTur, dtpIlk, dtpSon, txtAra }) KutuCercevesi.Yerlestir(k);
            int x = 12;
            foreach (Control c in new Control[] { lblTur, cmbTur, lblTarih, dtpIlk, lblAra2, dtpSon, lblAra, txtAra })
            {
                bool kutu = !(c is Label);
                if (!kutu) c.Size = c.PreferredSize;
                int pay = kutu ? KutuCercevesi.PayX : 0;
                c.Location = new Point(x + pay, (pnlUst.Height - c.Height) / 2);
                x = c.Right + pay + (kutu && c != dtpIlk ? 16 : 8);
            }
        }

        // ---------------- Listeleme ----------------

        /// <summary>
        /// Takvimde ay gezerken ve elle yazarken tarih her adımda değişir; takvim kapanınca ya da yazma bitince bir kez uygulanır.
        /// </summary>
        private void TarihBagla(DateTimePicker kutu)
        {
            kutu.DropDown += (s, e) => { takvimAcik = true; tarihSayaci.Stop(); };
            kutu.CloseUp += (s, e) => { takvimAcik = false; if (degisenTarih != null) TarihUygula(); };
            kutu.ValueChanged += (s, e) =>
            {
                if (tarihAyarlaniyor) return;
                degisenTarih = kutu;
                tarihSayaci.Stop();
                if (!takvimAcik) tarihSayaci.Start();
            };
        }

        /// <summary>Ters aralık yazılamaz: bir tarih ötekini geçerse öteki de ona gelir.</summary>
        private void TarihUygula()
        {
            tarihSayaci.Stop();
            DateTimePicker degisen = degisenTarih;
            degisenTarih = null;
            if (degisen != null && dtpIlk.Value.Date > dtpSon.Value.Date) TarihYaz(degisen == dtpIlk ? dtpSon : dtpIlk, degisen.Value.Date);
            Listele();
        }

        private void TarihYaz(DateTimePicker kutu, DateTime tarih)
        {
            tarihAyarlaniyor = true;
            try { kutu.Value = tarih; }
            finally { tarihAyarlaniyor = false; }
        }

        /// <summary>İlk sayfayı baştan okur.</summary>
        private void Listele()
        {
            if (!yuklendi) return;
            if (degisenTarih != null && !takvimAcik) { TarihUygula(); return; }   // bekleyen tarih de uygulansın
            // Sayfa gece yarısını geçerek açık kaldıysa "bugüne kadar" seçimi yeni günü de kapsasın
            if (bugun != DateTime.Today)
            {
                if (dtpSon.Value.Date == bugun) TarihYaz(dtpSon, DateTime.Today);
                bugun = DateTime.Today;
            }
            suzgec = new IslemKaydiSuzgeci
            {
                Arama = txtAra.Text, Grup = cmbTur.SelectedIndex <= 0 ? "" : (string)cmbTur.SelectedItem,
                Ilk = dtpIlk.Value.Date, Son = dtpSon.Value.Date
            };
            try
            {
                DataTable t = islemler.Listele(suzgec);
                int toplam = t.Rows.Count < IslemKayitlari.SayfaBoyu ? t.Rows.Count : islemler.Say(suzgec);
                ListeYardimcisi.BosDurum(dgvKayitlar, "İşlem kaydı bulunamadı", "Aramayı temizleyin ya da tarih aralığını genişletin.");
                ListeYardimcisi.Bagla(dgvKayitlar, t, "LogId");
                SutunlariBicimle();
                SayiyiYaz(t.Rows.Count, toplam);
            }
            catch (Exception ex) { Yuklenemedi(ex); }
            KayitSayisiniGoster();
        }

        /// <summary>Sıradaki kayıtları listenin altına ekler; seçim, işaretler ve kaydırma yeri değişmez.</summary>
        private void DahaFazla()
        {
            DataTable t = dgvKayitlar.DataSource as DataTable;
            if (t == null || t.Rows.Count == 0) return;
            try
            {
                DataTable yeni = islemler.Listele(suzgec, t.Rows[t.Rows.Count - 1]);
                foreach (DataRow r in yeni.Rows) t.ImportRow(r);
                SayiyiYaz(t.Rows.Count, yeni.Rows.Count < IslemKayitlari.SayfaBoyu ? t.Rows.Count : islemler.Say(suzgec));
            }
            catch (Exception ex) { Yuklenemedi(ex); }
            KayitSayisiniGoster();
        }

        private void SayiyiYaz(int gosterilen, int toplam)
        {
            btnDaha.Enabled = gosterilen < toplam;
            kayitYazisi = gosterilen < toplam
                ? "Toplam " + toplam.ToString("N0", ListeBicimi.Tr) + " kayıttan ilk " + gosterilen.ToString("N0", ListeBicimi.Tr) + " tanesi"
                : gosterilen.ToString("N0", ListeBicimi.Tr) + " kayıt";
            lblKayitSayisi.ForeColor = Tema.Metin;
        }

        private void Yuklenemedi(Exception ex)
        {
            kayitYazisi = ListeBicimi.Yuklenemedi(dgvKayitlar, "İşlem kayıtları", ex);
            lblKayitSayisi.ForeColor = Tema.Hata;
        }

        private void SutunlariBicimle()
        {
            DataGridView g = dgvKayitlar;
            ListeBicimi.Gizle(g, "LogId", "Olumsuz");
            ListeBicimi.Sabit(g, "Tarih", 140);
            ListeBicimi.Sabit(g, "Kişi", 170);
            ListeBicimi.Sabit(g, "İşlem", 200);
            ListeBicimi.Esnek(g, "Açıklama", 260, 100);
            if (g.Columns.Contains("Tarih")) g.Columns["Tarih"].DefaultCellStyle.Format = "dd.MM.yyyy HH:mm";
            // Yalnız yüklenen kayıtlar sıralanırdı; sıra hep yeniden eskiyedir
            foreach (DataGridViewColumn c in g.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        /// <summary>Başarısız ve reddedilen işlemler kırmızı yazılır.</summary>
        private void Renklendir(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !dgvKayitlar.Columns.Contains("Olumsuz")) return;
            if (true.Equals(dgvKayitlar.Rows[e.RowIndex].Cells["Olumsuz"].Value)) ListeBicimi.Renk(e, Tema.Hata);
        }

        private void KayitSayisiniGoster() { lblKayitSayisi.Text = ListeBicimi.IsaretliOneki(secim) + kayitYazisi; }
    }
}
