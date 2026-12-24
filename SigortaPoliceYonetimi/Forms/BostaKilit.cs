using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;
using SigortaPoliceYonetimi.Models;

namespace SigortaPoliceYonetimi.Forms
{
    /// <summary>
    /// Boşta kalma süresinin hesabı. Pencere ve saat bilmez: "şimdi" ile "son girdi" dışarıdan verilir (Windows'un
    /// milisaniye sayacı; yaklaşık 49 günde başa döner, çıkarma işlemi buna dayanıklıdır).
    /// </summary>
    public class BostaKilitZamani
    {
        private uint baslangic, sonBakis;

        /// <summary>Kaç dakika boşta kalınca kilitlenir; 0 ise hiç kilitlenmez.</summary>
        public int Dakika { get; private set; }

        public BostaKilitZamani(int dakika, uint simdi) { Ayarla(dakika, simdi); }

        /// <summary>Süreyi değiştirir ve saymaya baştan başlar.</summary>
        public void Ayarla(int dakika, uint simdi)
        {
            if (dakika < 0) throw new ArgumentException("Süre eksi olamaz.", nameof(dakika));
            Dakika = dakika;
            Sifirla(simdi);
        }

        /// <summary>Saymaya baştan başlar (kilit açılınca).</summary>
        public void Sifirla(uint simdi) { baslangic = sonBakis = simdi; }

        /// <summary>
        /// Ekran şimdi kilitlenmeli mi? İki bakışın arası süreyi aştıysa da kilitlenir: bilgisayar uykudan bir tuşla
        /// uyandırılınca son girdi yeni görünür ama başında kimse yoktu.
        /// </summary>
        public bool Kilitlenmeli(uint simdi, uint sonGirdi)
        {
            unchecked
            {
                uint bakisArasi = simdi - sonBakis;
                sonBakis = simdi;
                if (Dakika == 0) return false;
                uint sinir = (uint)Dakika * 60000u;
                if (bakisArasi >= sinir) return true;
                uint girdiden = simdi - sonGirdi;
                if (girdiden > int.MaxValue) girdiden = 0;   // girdi, saat okunduktan hemen sonra geldi
                return Math.Min(girdiden, simdi - baslangic) >= sinir;
            }
        }
    }

    /// <summary>
    /// Kilit penceresi: ana pencerenin yerini kaplar, şifre ister. Kapatma düğmesi yoktur; Esc ve Alt+F4 işe yaramaz.
    /// Ne zaman açılıp kapanacağını <see cref="OturumKilidi"/> yönetir.
    /// </summary>
    public class BostaKilit : HesapPenceresi
    {
        private const int KartGen = 420, KartBoy = 424, Ic = 32, IcGen = KartGen - 2 * Ic;
        private readonly KartPanel kart = new KartPanel { Size = new Size(KartGen, KartBoy) };
        private readonly Panel pnlSifre = AltPanel(), pnlCikis = AltPanel();
        private readonly TextBox txtSifre;
        private readonly Label lblHata, lblBaslik, lblAlt;
        private readonly Button btnVazgec;
        private bool kapanabilir, denetleniyor;

        /// <summary>Şifre doğrulandı.</summary>
        public event Action Acildi;
        /// <summary>Kişi oturumu kapatmayı onayladı.</summary>
        public event Action OturumKapansin;

        /// <summary>Uygulama önde değilken kilitlenirse kişinin başka programdaki işi bölünmesin.</summary>
        internal bool OdakAlmadanAc { get; set; }
        protected override bool ShowWithoutActivation { get { return OdakAlmadanAc; } }

        public BostaKilit()
        {
            Kullanici ben = Oturum.Aktif;
            Text = "Sigorta360 – Kilitli";
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = MinimizeBox = ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(KartGen + 60, KartBoy + 80);
            ClientSize = new Size(1000, 640);
            BackColor = Tema.MenuZemini;

            kart.Controls.Add(new Avatar(ben == null ? "" : ben.AdSoyad, 56) { Location = new Point((KartGen - 56) / 2, 26), TabStop = false });
            lblBaslik = Ortala(YaziEkle(kart, "Ekran kilitli", BaslikYazisi, Tema.Metin, Ic, 90, IcGen));
            lblAlt = Ortala(YaziEkle(kart, ben == null ? "" : ben.AdSoyad + " · " + ben.KullaniciAdi, Tema.Yazi, Tema.IkincilMetin, Ic, 128, IcGen));
            lblAlt.AutoEllipsis = true;

            // Şifre
            txtSifre = KutuEkle(pnlSifre, "Şifreniz", Ic, 0, IcGen, 50, 0);
            txtSifre.Name = "txtSifre";
            txtSifre.UseSystemPasswordChar = true;
            txtSifre.KeyDown += (s, e) =>
            {
                // AcceptButton değil: Windows'un kendi dosya penceresi açıkken kilitlenirse o çalışmaz, bu çalışır
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                KilidiAc();
            };
            lblHata = YaziEkle(pnlSifre, "", Tema.Yazi, Tema.Hata, Ic, 60, IcGen);
            lblHata.Name = "lblHata";
            lblHata.Height = 34;
            Button btnAc = DugmeEkle(pnlSifre, "Kilidi aç", Ic, 98, IcGen, 1, true);
            btnAc.Click += (s, e) => KilidiAc();
            Button btnBaska = DugmeEkle(pnlSifre, "Başka hesapla gir", Ic, 150, IcGen, 2, false);
            btnBaska.Click += (s, e) => CikisiSor(true);
            Ortala(YaziEkle(pnlSifre, "Şifrenizi bilmiyorsanız (Google ile giriyorsanız) oturumu\nkapatıp yeniden girebilirsiniz.",
                Tema.Yazi, Tema.IkincilMetin, Ic, 196, IcGen)).Height = 36;

            // Oturumu kapatma onayı: ayrı pencere açılmaz, kilit tek pencerede kalır
            Label soru = YaziEkle(pnlCikis, "Oturumunuz kapanır ve giriş ekranı açılır. Kaydetmediğiniz bilgiler kaybolur.",
                AltYazi, Tema.Metin, Ic, 6, IcGen);
            soru.Height = 60;
            Ortala(soru);
            Button btnKapat = DugmeEkle(pnlCikis, "Oturumu kapat", Ic, 98, IcGen, 1, true);
            Tema.ButonBoya(btnKapat, Tema.ButonTuru.Tehlike);
            btnKapat.Click += (s, e) => { if (OturumKapansin != null) OturumKapansin(); };
            btnVazgec = DugmeEkle(pnlCikis, "Vazgeç", Ic, 150, IcGen, 0, false);
            btnVazgec.Click += (s, e) => CikisiSor(false);
            pnlCikis.Visible = false;

            kart.Controls.Add(pnlSifre);
            kart.Controls.Add(pnlCikis);
            Controls.Add(kart);
            ActiveControl = txtSifre;
        }

        private static Panel AltPanel()
        {
            return new Panel { Bounds = new Rectangle(1, 164, KartGen - 2, KartBoy - 180), BackColor = Tema.Yuzey };
        }

        private static Label Ortala(Label l) { l.TextAlign = ContentAlignment.TopCenter; return l; }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (kart != null) kart.Location = new Point(Math.Max(0, (ClientSize.Width - kart.Width) / 2), Math.Max(0, (ClientSize.Height - kart.Height) / 2));
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (pnlSifre.Visible && txtSifre.Enabled) txtSifre.Focus();
        }

        private void CikisiSor(bool sor)
        {
            txtSifre.Clear();
            lblHata.Text = "";
            lblBaslik.Text = sor ? "Oturum kapatılsın mı?" : "Ekran kilitli";
            pnlSifre.Visible = !sor;
            pnlCikis.Visible = sor;
            if (sor) btnVazgec.Focus(); else txtSifre.Focus();   // alışkanlıkla basılan Enter oturumu kapatmasın
        }

        /// <summary>Şifreyi denetler; şifre denemeden sonra kutudan silinir, hiçbir yerde saklanmaz.</summary>
        private async void KilidiAc()
        {
            if (denetleniyor) return;
            string sifre = txtSifre.Text;
            txtSifre.Clear();
            lblHata.Text = "";
            if (sifre.Length == 0) { lblHata.Text = "Şifrenizi yazın."; txtSifre.Focus(); return; }
            string hata = null;
            denetleniyor = true;
            Mesgul(true);
            try
            {
                if (!await Task.Run(() => new KullaniciIslemleri().EkranKilidiniAc(sifre))) hata = "Şifre yanlış.";
            }
            catch (GirisReddedildiException ex) { hata = ex.Message; }
            catch (Exception ex)
            {
                LogYazici.HataYaz(ex);
                hata = "Şifre denetlenemedi. Veritabanı bağlantısını kontrol edip yeniden deneyin.";
            }
            denetleniyor = false;
            if (Kapandi || IsDisposed) return;
            Mesgul(false);
            if (hata == null) { if (Acildi != null) Acildi(); return; }
            lblHata.Text = hata;
            txtSifre.Focus();
        }

        /// <summary>Oturum kapanırken düğmeler kapanır; açık pencereler kapatılana kadar içerik gizli kalır.</summary>
        internal void KapaniyorGoster()
        {
            lblBaslik.Text = "Oturum kapatılıyor…";
            pnlSifre.Visible = pnlCikis.Visible = false;
        }

        /// <summary>Kilidi yöneten sınıf pencereyi kapatır (kişi kapatamaz).</summary>
        internal void KilitBitti()
        {
            kapanabilir = true;
            Mesgul(false);
            Close();
            Dispose();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int CS_NOCLOSE = 0x200;   // başlıktaki X ve sistem menüsündeki "Kapat" (Alt+F4) kapalı
                CreateParams p = base.CreateParams;
                p.ClassStyle |= CS_NOCLOSE;
                return p;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.F4)) return true;
            if (keyData == Keys.Escape)   // ortak tabandaki "Esc kapatır" burada geçerli değil
            {
                if (pnlCikis.Visible) CikisiSor(false);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!kapanabilir && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.ApplicationExitCall) e.Cancel = true;
        }
    }

    /// <summary>
    /// Ana pencere açıkken ekran kilidini yönetir: boşta kalmayı izler, Ctrl+L'yi dinler, kilitlenince uygulamanın bütün
    /// pencerelerini kapatmadan gizler. Pencereler Windows'a (DWM) gizletilir: "Visible = false" yapılsaydı açık
    /// ekle/düzenle pencereleri kapanır, yazılanlar kaybolurdu. Kilit penceresi ShowDialog ile açılmaz; kilitliyken arka
    /// plandaki bir iş mesaj penceresi açarsa kilit donmasın diye.
    /// </summary>
    internal sealed class OturumKilidi : IDisposable, IMessageFilter
    {
        private const int BaktigiAralik = 5000, KilitliyenAralik = 250, CikistaAralik = 100;

        private readonly AnaForm ana;
        private readonly BostaKilitZamani zaman;
        private readonly Timer saat = new Timer { Interval = BaktigiAralik };
        private readonly HashSet<IntPtr> gizlenen = new HashSet<IntPtr>();
        private readonly Dictionary<Form, double> saydamlik = new Dictionary<Form, double>();
        private readonly NativeMethods.KancaIslevi etkinlesmeIslevi, gosterimIslevi;   // çöp toplayıcı silmesin diye alanda durur
        private IntPtr etkinlesmeKancasi, gosterimKancasi, kilitTutamaci, oncekiPencere;
        private BostaKilit pencere;
        private bool cikiliyor;
        private int cikisDenemesi;

        public bool Kilitli { get { return pencere != null; } }

        /// <summary>Kişi kilit ekranından oturumu kapattı; ana pencere kapanabilir.</summary>
        public bool Cikiliyor { get { return cikiliyor; } }

        public OturumKilidi(AnaForm ana, int dakika)
        {
            this.ana = ana;
            zaman = new BostaKilitZamani(dakika, Simdi);
            etkinlesmeIslevi = EtkinlesmeKancasi;
            gosterimIslevi = GosterimKancasi;
            saat.Tick += (s, e) => Bak();
            saat.Start();
            Application.AddMessageFilter(this);
        }

        private static uint Simdi { get { return unchecked((uint)Environment.TickCount); } }

        /// <summary>Bilgisayardaki son fare ya da klavye girdisi (yalnız bu uygulamadaki değil).</summary>
        private static uint SonGirdi()
        {
            NativeMethods.LASTINPUTINFO b = new NativeMethods.LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.LASTINPUTINFO)) };
            return NativeMethods.GetLastInputInfo(ref b) ? b.dwTime : Simdi;
        }

        public void SureAyarla(int dakika) { zaman.Ayarla(dakika, Simdi); }

        private void Bak()
        {
            if (cikiliyor) CikisiSurdur();
            else if (Kilitli) KilidiKoru();
            else if (zaman.Kilitlenmeli(Simdi, SonGirdi())) Kilitle(false);
        }

        // ---------------- Kilitleme ----------------

        /// <param name="elle">Kişi Ctrl+L ile kilitlediyse true.</param>
        public void Kilitle(bool elle)
        {
            if (Kilitli || Oturum.Aktif == null || ana.IsDisposed || !ana.Visible) return;

            bool onde = BizimMi(NativeMethods.GetForegroundWindow());
            oncekiPencere = onde ? NativeMethods.GetActiveWindow() : IntPtr.Zero;
            BostaKilit k = new BostaKilit { OdakAlmadanAc = !onde };
            k.Bounds = ana.WindowState == FormWindowState.Normal ? ana.Bounds : ana.RestoreBounds;
            k.WindowState = ana.WindowState;
            k.Acildi += () => ana.BeginInvoke(new Action(() => KilidiKaldir(true)));
            k.OturumKapansin += CikisiBaslat;
            kilitTutamaci = k.Handle;
            pencere = k;

            uint isParcacigi = NativeMethods.GetCurrentThreadId();
            etkinlesmeKancasi = NativeMethods.SetWindowsHookEx(NativeMethods.WH_CBT, etkinlesmeIslevi, IntPtr.Zero, isParcacigi);
            gosterimKancasi = NativeMethods.SetWindowsHookEx(NativeMethods.WH_CALLWNDPROC, gosterimIslevi, IntPtr.Zero, isParcacigi);

            k.Show();
            // Uygulama arkadaysa kilit de arkada, ana pencerenin yerinde kalır; kişinin baktığı programın önüne çıkmaz
            if (!onde)
                NativeMethods.SetWindowPos(kilitTutamaci, ana.Handle, 0, 0, 0, 0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOACTIVATE);
            HepsiniGizle();
            if (onde) k.Activate();
            saat.Interval = KilitliyenAralik;
            Task.Run(() => new KullaniciIslemleri().EkranKilidiLogla(elle));
        }

        /// <summary>Kilitliyken: kilit penceresi kullanılabilir kalır, başka pencere öne geçemez, gözden kaçan pencere gizlenir.</summary>
        private void KilidiKoru()
        {
            HepsiniGizle();
            // Arka planda açılan bir mesaj penceresi kilidi devre dışı bırakmış olabilir
            if (!NativeMethods.IsWindowEnabled(kilitTutamaci)) NativeMethods.EnableWindow(kilitTutamaci, true);
            IntPtr onde = NativeMethods.GetForegroundWindow();
            if (onde != kilitTutamaci && BizimMi(onde)) NativeMethods.SetForegroundWindow(kilitTutamaci);
        }

        private void HepsiniGizle()
        {
            NativeMethods.EnumThreadWindows(NativeMethods.GetCurrentThreadId(), (h, l) =>
            {
                if (NativeMethods.IsWindowVisible(h)) Gizle(h);
                return true;
            }, IntPtr.Zero);
        }

        private void Gizle(IntPtr h)
        {
            if (h == kilitTutamaci) return;
            gizlenen.Add(h);
            if (NativeMethods.Gizlet(h, true)) return;
            Form f = Control.FromHandle(h) as Form;   // çok eski Windows: pencere tam saydam yapılır
            if (f == null || saydamlik.ContainsKey(f)) return;
            saydamlik[f] = f.Opacity;
            f.Opacity = 0;
        }

        /// <summary>Kilidi kaldırır; bütün pencereler kaldığı gibi geri gelir.</summary>
        private void KilidiKaldir(bool geriDon)
        {
            if (!Kilitli) return;
            BostaKilit k = pencere;
            KancalariKaldir();
            foreach (IntPtr h in gizlenen) if (NativeMethods.IsWindow(h)) NativeMethods.Gizlet(h, false);
            foreach (KeyValuePair<Form, double> s in saydamlik) if (!s.Key.IsDisposed) s.Key.Opacity = s.Value;
            gizlenen.Clear();
            saydamlik.Clear();

            if (geriDon)
            {
                // Kilitliyken açılıp sahibi kilit penceresi olmuş pencere onunla birlikte kapanmasın
                foreach (Form f in Application.OpenForms.Cast<Form>().Where(f => f.Owner == k).ToList()) f.Owner = ana;
                if (NativeMethods.IsIconic(ana.Handle)) NativeMethods.ShowWindow(ana.Handle, NativeMethods.SW_RESTORE);
                IntPtr hedef = Hedef();
                if (hedef != IntPtr.Zero) NativeMethods.SetForegroundWindow(hedef);
            }
            pencere = null;
            kilitTutamaci = IntPtr.Zero;
            k.KilitBitti();
            zaman.Sifirla(Simdi);
            saat.Interval = BaktigiAralik;
        }

        /// <summary>Kilitten sonra öne gelecek pencere: önceki etkin pencere, o kullanılamıyorsa en son açılan etkin pencere.</summary>
        private IntPtr Hedef()
        {
            if (Kullanilir(oncekiPencere)) return oncekiPencere;
            Form f = Application.OpenForms.Cast<Form>().LastOrDefault(x => x != pencere && (x.Modal || x == ana) && x.IsHandleCreated && Kullanilir(x.Handle));
            return f == null ? IntPtr.Zero : f.Handle;
        }

        private static bool Kullanilir(IntPtr h)
        {
            return h != IntPtr.Zero && NativeMethods.IsWindow(h) && NativeMethods.IsWindowVisible(h) && NativeMethods.IsWindowEnabled(h);
        }

        private static bool BizimMi(IntPtr h)
        {
            uint surec;
            return h != IntPtr.Zero && NativeMethods.GetWindowThreadProcessId(h, out surec) == NativeMethods.GetCurrentThreadId();
        }

        // ---------------- Başka hesapla gir ----------------

        private void CikisiBaslat()
        {
            cikiliyor = true;
            pencere.KapaniyorGoster();
            saat.Interval = CikistaAralik;
        }

        /// <summary>
        /// Önce açık ekle/düzenle pencerelerini, hepsi kapanınca ana pencereyi kapatır. Pencereler Windows kapanıyormuş gibi
        /// kapatılır: "değişiklikler kaybolur" sorusu yeniden çıkmaz (kişi kilit ekranında onayladı) ve sonuç "Vazgeç" olur, kayıt yapılmaz.
        /// </summary>
        private void CikisiSurdur()
        {
            bool kaldi = WindowsPencereleriniKapat();
            foreach (Form f in Application.OpenForms.Cast<Form>().Where(f => f.Modal && f != pencere && f.IsHandleCreated).Reverse().ToList())
            {
                kaldi = true;
                ModaliKapat(f);
            }
            if (!kaldi) { saat.Stop(); ana.OturumuKapat(); }
            else if (++cikisDenemesi > 100) { saat.Stop(); Application.Exit(); }   // 10 sn'de kapanmayan pencere: içerik açılmasın
        }

        internal static void ModaliKapat(Form f)
        {
            NativeMethods.SendMessage(f.Handle, NativeMethods.WM_QUERYENDSESSION, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>Windows'un kendi pencerelerini (dosya seçme, mesaj kutusu) kapatır; böyle pencere varsa true.</summary>
        private static bool WindowsPencereleriniKapat()
        {
            bool var = false;
            NativeMethods.EnumThreadWindows(NativeMethods.GetCurrentThreadId(), (h, l) =>
            {
                StringBuilder sinif = new StringBuilder(32);
                NativeMethods.GetClassName(h, sinif, sinif.Capacity);
                if (sinif.ToString() != "#32770" || !NativeMethods.IsWindowVisible(h)) return true;
                var = true;
                NativeMethods.PostMessage(h, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);
            return var;
        }

        // ---------------- Klavye, fare ve pencere kancaları ----------------

        /// <summary>Ctrl+L kilitler (açık ekle/düzenle penceresinde de). Kilitliyken kilit penceresi dışına giden tuş ve tıklamalar atılır.</summary>
        public bool PreFilterMessage(ref Message m)
        {
            bool klavye = m.Msg >= 0x100 && m.Msg <= 0x109, fare = m.Msg >= 0x200 && m.Msg <= 0x20E;
            if (!klavye && !fare) return false;
            if (m.Msg == NativeMethods.WM_KEYDOWN && (Keys)(int)(long)m.WParam == Keys.L && Control.ModifierKeys == Keys.Control)
            {
                if (!Kilitli) ana.BeginInvoke(new Action(() => Kilitle(true)));
                return true;
            }
            return Kilitli && NativeMethods.GetAncestor(m.HWnd, NativeMethods.GA_ROOT) != kilitTutamaci;
        }

        /// <summary>Kilitliyken bu uygulamanın başka penceresi etkinleşemez, odak alamaz.</summary>
        private IntPtr EtkinlesmeKancasi(int kod, IntPtr w, IntPtr l)
        {
            if ((kod == NativeMethods.HCBT_ACTIVATE || (kod == NativeMethods.HCBT_SETFOCUS && w != IntPtr.Zero))
                && NativeMethods.GetAncestor(w, NativeMethods.GA_ROOT) != kilitTutamaci)
                return (IntPtr)1;
            return NativeMethods.CallNextHookEx(IntPtr.Zero, kod, w, l);
        }

        /// <summary>Kilitliyken açılan pencereyi (arka plandaki işin mesajı, kısa bildirim) görünmeden hemen önce gizler.</summary>
        private IntPtr GosterimKancasi(int kod, IntPtr w, IntPtr l)
        {
            if (kod >= 0)
            {
                // CWPSTRUCT: lParam, wParam, mesaj, pencere
                int mesaj = Marshal.ReadInt32(l, 2 * IntPtr.Size);
                bool gorunecek = mesaj == NativeMethods.WM_SHOWWINDOW && Marshal.ReadIntPtr(l, IntPtr.Size) != IntPtr.Zero;
                if (mesaj == NativeMethods.WM_WINDOWPOSCHANGING)   // WINDOWPOS: iki tutamaç, dört sayı, bayraklar
                    gorunecek = (Marshal.ReadInt32(Marshal.ReadIntPtr(l), 2 * IntPtr.Size + 16) & NativeMethods.SWP_SHOWWINDOW) != 0;
                if (gorunecek)
                {
                    IntPtr h = Marshal.ReadIntPtr(l, 3 * IntPtr.Size);
                    if (NativeMethods.GetAncestor(h, NativeMethods.GA_ROOT) == h) Gizle(h);
                }
            }
            return NativeMethods.CallNextHookEx(IntPtr.Zero, kod, w, l);
        }

        private void KancalariKaldir()
        {
            if (etkinlesmeKancasi != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(etkinlesmeKancasi);
            if (gosterimKancasi != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(gosterimKancasi);
            etkinlesmeKancasi = gosterimKancasi = IntPtr.Zero;
        }

        /// <summary>Ana pencere kapanınca izleme durur; kilit penceresi varsa kapanır.</summary>
        public void Dispose()
        {
            saat.Stop();
            KilidiKaldir(false);
            saat.Dispose();
            Application.RemoveMessageFilter(this);
        }

        private static class NativeMethods
        {
            public const int WH_CALLWNDPROC = 4, WH_CBT = 5, HCBT_ACTIVATE = 5, HCBT_SETFOCUS = 9, SW_RESTORE = 9;
            public const int WM_CLOSE = 0x10, WM_QUERYENDSESSION = 0x11, WM_SHOWWINDOW = 0x18, WM_WINDOWPOSCHANGING = 0x46, WM_KEYDOWN = 0x100;
            public const int SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
            public const uint GA_ROOT = 2;

            public delegate IntPtr KancaIslevi(int kod, IntPtr w, IntPtr l);
            public delegate bool PencereIslevi(IntPtr pencere, IntPtr l);

            [StructLayout(LayoutKind.Sequential)]
            public struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

            [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LASTINPUTINFO bilgi);
            [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
            [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int tur, KancaIslevi islev, IntPtr modul, uint isParcacigi);
            [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr kanca);
            [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr kanca, int kod, IntPtr w, IntPtr l);
            [DllImport("user32.dll")] public static extern bool EnumThreadWindows(uint isParcacigi, PencereIslevi islev, IntPtr l);
            [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr p);
            [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr p);
            [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr p);
            [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr p);
            [DllImport("user32.dll")] public static extern bool EnableWindow(IntPtr p, bool acik);
            [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr p, int komut);
            [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr p, IntPtr sonra, int x, int y, int gen, int boy, int bayrak);
            [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr p, uint tur);
            [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
            [DllImport("user32.dll")] public static extern IntPtr GetActiveWindow();
            [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr p);
            [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr p, out uint surec);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr p, StringBuilder ad, int boy);
            [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr p, int mesaj, IntPtr w, IntPtr l);
            [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr p, int mesaj, IntPtr w, IntPtr l);
            [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr p, int ozellik, ref int deger, int boyut);

            /// <summary>Pencereyi "görünür" durumunu bozmadan ekrandan gizler ya da geri getirir (DWMWA_CLOAK, Windows 8 ve sonrası).</summary>
            public static bool Gizlet(IntPtr p, bool gizle)
            {
                int deger = gizle ? 1 : 0;
                try { return DwmSetWindowAttribute(p, 13, ref deger, sizeof(int)) == 0; }
                catch (DllNotFoundException) { return false; }
            }
        }
    }
}
