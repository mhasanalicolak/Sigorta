// Giriş sonrası zorunlu adım (H1, S3), boşta kilit (S4) ve kendi adını düzenleme (S5) denemesi. Yalnız SigortaDB_TestC veritabanında çalışır.
//   bash testdb.sh C && bash derle.sh C ; sonra csc /r:SigortaPoliceYonetimi.exe test_oturum.cs  (C# 5 sözdizimi)
//   test_oturum.exe → kurallar ;  test_oturum.exe resim KLASÖR → pencereleri göstermeden resme çizer
using System;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;
using SigortaPoliceYonetimi.Forms;
using SigortaPoliceYonetimi.Models;

class TestOturum
{
    static int gecti, kaldi;
    static VeriTabani vt;
    static readonly HesapIslemleri hi = new HesapIslemleri();
    static readonly KullaniciYonetimi ky = new KullaniciYonetimi();
    static readonly KullaniciIslemleri ki = new KullaniciIslemleri();
    static Kullanici yon;
    const string S1 = "Deneme123", S2 = "Yenisi456", S3 = "Ucuncu789";
    const BindingFlags Gizli = BindingFlags.NonPublic | BindingFlags.Instance;

    static void Bak(string ad, bool kosul, string ayrinti = "")
    {
        if (kosul) gecti++; else kaldi++;
        Console.WriteLine((kosul ? "GEÇTİ  " : "KALDI  ") + ad + (ayrinti == "" ? "" : "  → " + ayrinti));
    }
    static void Hata<T>(string ad, Action isi, string parca) where T : Exception
    {
        try { isi(); Bak(ad, false, "hata bekleniyordu"); }
        catch (Exception ex)
        {
            string m = ex.Message.Split('\r', '\n')[0];
            Bak(ad, ex is T && m.IndexOf(parca, StringComparison.CurrentCultureIgnoreCase) >= 0, ex.GetType().Name + ": " + m);
        }
    }
    static object Tek(string sql) { return vt.ExecuteScalar(sql); }
    static int Sql(string sql) { return vt.ExecuteNonQuery(sql); }
    static object Alan(int id, string sutun) { return Tek("SELECT " + sutun + " FROM Kullanicilar WHERE KullaniciId = " + id); }
    static bool Bayrak(int id) { return (bool)Alan(id, "SifreDegismeli"); }
    static int LogSay(int id, string islem) { return (int)Tek("SELECT COUNT(*) FROM Loglar WHERE Islem = N'" + islem + "' AND KullaniciId = " + id); }
    static string Ek = DateTime.Now.ToString("HHmmssfff");

    [STAThread]
    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        vt = new VeriTabani();
        string db = Tek("SELECT DB_NAME()").ToString();
        if (db != "SigortaDB_TestC") { Console.WriteLine("DURDURULDU: test veritabanı değil (" + db + ")"); return 2; }
        Tarife.Yukleyici = () => new TarifeIslemleri().Hepsi(); TcIslemleri.Hazirla();
        yon = new Kullanici(3, "yonetici", "Test Yönetici", "Yonetici");
        if (a.Length == 2 && a[0] == "resim") { Resim(a[1]); return 0; }
        Action[] bolumler = { Zaman, DemoHesaplar, IlkSifre, EksikSoyad, IkisiBirden, UnuttumSifre, AdDuzenleme, KilitAcma, KilitSuresi, PencereGizleme };
        foreach (Action b in bolumler)
        {
            Console.WriteLine("--- " + b.Method.Name);
            Oturum.Kapat();
            try { b(); } catch (Exception ex) { Bak(b.Method.Name + " yarıda kaldı", false, ex.ToString()); }
        }
        Console.WriteLine("\nÖZET: " + gecti + " geçti, " + kaldi + " kaldı");
        return kaldi == 0 ? 0 : 1;
    }

    static int Personel(string ad)
    {
        Oturum.Ac(yon);
        int id = ky.Ekle(ad + Ek, "Ayşe", "Kaya", "", "Acente", S1);
        Oturum.Kapat();
        return id;
    }

    static void Zaman()
    {
        const uint dk = 60000;
        BostaKilitZamani z = new BostaKilitZamani(30, 1000);
        Bak("Yeni girdi varsa kilitlenmez", !z.Kilitlenmeli(1000 + 5 * dk, 1000 + 5 * dk));
        for (uint t = 5; t <= 34; t++) if (z.Kilitlenmeli(1000 + t * dk, 1000 + 5 * dk)) Bak("Süre dolmadan kilitlendi", false, t + ". dk");
        Bak("Bir milisaniye kala kilitlenmez", !z.Kilitlenmeli(1000 + 35 * dk - 1, 1000 + 5 * dk));
        Bak("Son girdiden tam 30 dakika sonra kilitlenir", z.Kilitlenmeli(1000 + 35 * dk, 1000 + 5 * dk));
        z.Sifirla(1000 + 36 * dk);
        Bak("Kilit açılınca baştan sayar", !z.Kilitlenmeli(1000 + 36 * dk + 10, 1000 + 5 * dk));

        z = new BostaKilitZamani(5, 100 * dk);
        Bak("Oturumdan önceki eski girdi sayılmaz (telefonla giriş)", !z.Kilitlenmeli(101 * dk, 1 * dk));
        Bak("Uyku: iki bakış arası süreyi aştıysa girdi yeni olsa da kilitlenir", z.Kilitlenmeli(107 * dk, 107 * dk));

        z = new BostaKilitZamani(0, 0);
        Bak("Kapalıysa hiç kilitlenmez", !z.Kilitlenmeli(500 * dk, 0));
        z.Ayarla(5, 500 * dk);
        Bak("Süre açılınca o andan sayar", !z.Kilitlenmeli(504 * dk, 0) && z.Kilitlenmeli(505 * dk, 0));

        uint son = uint.MaxValue - 2 * dk;   // sayaç başa dönüyor
        z = new BostaKilitZamani(5, son);
        Bak("Sayaç başa dönerken erken kilitlenmez", !z.Kilitlenmeli(unchecked(son + 4 * dk), son));
        Bak("Sayaç başa döndükten sonra zamanında kilitlenir", z.Kilitlenmeli(unchecked(son + 5 * dk), son));
        z = new BostaKilitZamani(5, 1000);
        Bak("Saat okunduktan hemen sonra gelen girdi yanlış kilitlemez", !z.Kilitlenmeli(1000 + 4 * dk + 59000, 1000 + 4 * dk + 59005));
        Hata<ArgumentException>("Eksi süre olmaz", () => new BostaKilitZamani(-1, 0), "eksi");
    }

    static void DemoHesaplar()
    {
        foreach (string ad in new[] { "acente", "uzman", "yonetici" })
        {
            Kullanici k = ki.GirisYap(ad, "1234");
            Bak(ad + " ek adım olmadan girer", k != null && !hi.EksikBilgiler(k.KullaniciId).Var && hi.BostaKilitDakika(k.KullaniciId) == 30);
        }
    }

    static void IlkSifre()
    {
        int id = Personel("ilk"), baska = Personel("baska");
        Bak("Yöneticinin açtığı hesapta bayrak 1", Bayrak(id));
        Bak("Geçici şifreyle oturum açılır", ki.GirisYap("ilk" + Ek, S1) != null);
        EksikBilgi e = hi.EksikBilgiler(id);
        Bak("Yalnız şifre istenir", e.Var && e.SifreGerekli && !e.AdGerekli);
        Hata<ArgumentException>("Yöneticinin verdiği şifre olmaz", () => hi.EksikleriTamamla(id, null, null, S1), "aynı");
        Hata<ArgumentException>("Boş geçilemez", () => hi.EksikleriTamamla(id, null, null, null), "8 karakter");
        Hata<ArgumentException>("Zayıf şifre", () => hi.EksikleriTamamla(id, null, null, "12345678"), "harf");
        Hata<InvalidOperationException>("İstenmeyen ad verilirse reddedilir", () => hi.EksikleriTamamla(id, "Ad", "Soyad", S2), "Hesap ayarları");
        Hata<UnauthorizedAccessException>("Başkasının şifresi değişmez", () => hi.EksikleriTamamla(baska, null, null, S2), "kendi");
        Bak("Reddedilenler hiçbir şey değiştirmedi", Bayrak(id) && ki.GirisYap("ilk" + Ek, S1) != null);
        hi.EksikleriTamamla(id, null, null, S2);
        Bak("Değişince bayrak 0, log ve bildirim var", !Bayrak(id) && LogSay(id, "SifreDegisti") == 1
            && (int)Tek("SELECT COUNT(*) FROM Bildirimler WHERE Anahtar LIKE 'SifreDegisti:%' AND KullaniciId = " + id) == 1);
        Bak("Yeni şifre geçer, eskisi geçmez", ki.GirisYap("ilk" + Ek, S1) == null && ki.GirisYap("ilk" + Ek, S2) != null && !hi.EksikBilgiler(id).Var);
        Hata<InvalidOperationException>("Bayrak 0 iken eski şifresiz değiştirilemez", () => hi.EksikleriTamamla(id, null, null, S3), "şu anki");
        Bak("Şifre aynı kaldı", ki.GirisYap("ilk" + Ek, S2) != null);

        Oturum.Ac(yon);
        ky.SifreSifirla(id, S1);
        Bak("Yönetici sıfırlayınca bayrak yeniden 1", Bayrak(id));
        ki.GirisYap("ilk" + Ek, S1);
        hi.SifreDegistir(id, S1, S3);
        Bak("Hesap ayarlarından değiştirince de 0", !Bayrak(id));
        Oturum.Kapat();
        Hata<UnauthorizedAccessException>("Oturumsuz çağrılamaz", () => hi.EksikleriTamamla(baska, null, null, S2), "giriş");
    }

    static void EksikSoyad()
    {
        int id = Personel("soyad");
        Sql("UPDATE Kullanicilar SET Ad = N'Hasan', Soyad = N'', SifreDegismeli = 0 WHERE KullaniciId = " + id);
        ki.OturumuBaslat(id, "GirisQr");
        EksikBilgi e = hi.EksikBilgiler(id);
        Bak("QR girişinde de yalnız ad soyad istenir", e.AdGerekli && !e.SifreGerekli && e.Ad == "Hasan");
        Hata<ArgumentException>("Soyad boş geçilemez", () => hi.EksikleriTamamla(id, "Hasan", " ", null), "Soyadınızı");
        Hata<InvalidOperationException>("Bu yolla şifre değişmez", () => hi.EksikleriTamamla(id, "Hasan", "Ak", S2), "şu anki");
        hi.EksikleriTamamla(id, " Hasan  Ali ", "Ak", null);
        Bak("Ad ve soyad yazıldı, oturum yenilendi", (string)Alan(id, "Soyad") == "Ak" && Oturum.Aktif.AdSoyad == "Hasan Ali Ak" && !hi.EksikBilgiler(id).Var);
        Bak("Logda ad yok", (int)Tek("SELECT COUNT(*) FROM Loglar WHERE Islem = N'AdTamamlandi' AND Aciklama LIKE N'%Hasan%'") == 0 && LogSay(id, "AdTamamlandi") == 1);
    }

    static void IkisiBirden()
    {
        int id = Personel("iki");
        Sql("UPDATE Kullanicilar SET Soyad = N'' WHERE KullaniciId = " + id);
        ki.GirisYap("iki" + Ek, S1);
        Hata<ArgumentException>("Şifre uygun değilse ad da yazılmaz", () => hi.EksikleriTamamla(id, "Ayşe", "Er", S1), "aynı");
        Bak("Soyad hâlâ boş", (string)Alan(id, "Soyad") == "");
        hi.EksikleriTamamla(id, "Ayşe", "Er", S2);
        Bak("İkisi birlikte yazıldı", (string)Alan(id, "AdSoyad") == "Ayşe Er" && !Bayrak(id));
    }

    static void UnuttumSifre()
    {
        if (EpostaGonderici.Ayarli) { Console.WriteLine("       e-posta ayarlı: bu bölüm atlandı (e-posta gönderilmez)"); return; }
        string p = "unut" + Ek + "@ornek.com";
        int id = new KayitIslemleri().KayitOl("Mert", "Can", p, "unut" + Ek, S1, true, true);
        Bak("Kendi açtığı hesapta bayrak 0", !Bayrak(id));
        Oturum.Ac(yon);
        ky.SifreSifirla(id, S2);
        Oturum.Kapat();
        string kod = ki.SifirlamaKoduIste(p);
        Bak("Yöneticinin şifresi yeniden yazılırsa bayrak kalır", ki.SifreSifirla(p, kod, S2) && Bayrak(id));
        Sql("UPDATE DogrulamaKodlari SET OlusturmaTarihi = DATEADD(SECOND, -61, OlusturmaTarihi) WHERE KullaniciId = " + id);
        kod = ki.SifirlamaKoduIste(p);
        Bak("Kendi şifresini belirleyince bayrak 0", ki.SifreSifirla(p, kod, S3) && !Bayrak(id));
    }

    static void AdDuzenleme()
    {
        int id = Personel("ad"), baska = Personel("adb");
        ki.GirisYap("ad" + Ek, S1);
        int olay = 0;
        Action say = () => olay++;
        Oturum.AdYenilendi += say;
        hi.AdDegistir(id, "Zeynep ", " Su Er");
        Oturum.AdYenilendi -= say;
        Bak("Ad değişti, oturum ve olay yenilendi", (string)Alan(id, "Ad") == "Zeynep" && (string)Alan(id, "Soyad") == "Su Er"
            && Oturum.Aktif.AdSoyad == "Zeynep Su Er" && olay == 1);
        Bak("Log var, içinde ad yok", LogSay(id, "AdDegisti") == 1 && (int)Tek("SELECT COUNT(*) FROM Loglar WHERE Islem = N'AdDegisti' AND Aciklama LIKE N'%Zeynep%'") == 0);
        Hata<ArgumentException>("Soyad zorunlu", () => hi.AdDegistir(id, "Zeynep", ""), "Soyadınızı");
        Hata<ArgumentException>("Rakam olmaz", () => hi.AdDegistir(id, "Zeynep1", "Er"), "harf");
        Hata<UnauthorizedAccessException>("Başkasının adı değişmez", () => hi.AdDegistir(baska, "Kötü", "Niyet"), "kendi");

        int mid = (int)Tek("SELECT MIN(MusteriId) FROM Musteriler m WHERE NOT EXISTS (SELECT 1 FROM Kullanicilar k WHERE k.MusteriId = m.MusteriId)");
        string once = Tek("SELECT Ad + N'|' + Soyad FROM Musteriler WHERE MusteriId = " + mid).ToString();
        int m = new KayitIslemleri().KayitOl("Mert", "Can", "adm" + Ek + "@ornek.com", "adm" + Ek, S1, true, true);
        Sql("UPDATE Kullanicilar SET EpostaDogrulandi = 1, MusteriId = " + mid + " WHERE KullaniciId = " + m);
        ki.GirisYap("adm" + Ek, S1);
        hi.AdDegistir(m, "Merih", "Tan");
        Bak("Müşteride yalnız hesap adı değişir", (string)Alan(m, "AdSoyad") == "Merih Tan"
            && Tek("SELECT Ad + N'|' + Soyad FROM Musteriler WHERE MusteriId = " + mid).ToString() == once && Oturum.Aktif.MusteriId == mid);
    }

    static void KilitAcma()
    {
        int id = Personel("kilit");
        Hata<GirisReddedildiException>("Oturum yoksa açılmaz", () => ki.EkranKilidiniAc(S1), "yeniden giriş");
        ki.GirisYap("kilit" + Ek, S1);
        Kullanici oturum = Oturum.Aktif;
        DateTime? onceki = hi.OncekiGiris(id);
        ki.EkranKilidiLogla(false);
        Hata<ArgumentException>("Boş şifre", () => ki.EkranKilidiniAc(""), "yazın");
        Bak("Yanlış şifre açmaz ve sayılır", !ki.EkranKilidiniAc("yanlis1") && (int)Alan(id, "HataliGirisSayisi") == 1);
        Bak("Doğru şifre açar, sayaç sıfırlanır", ki.EkranKilidiniAc(S1) && (int)Alan(id, "HataliGirisSayisi") == 0);
        Bak("Oturum aynı kaldı, giriş kaydı eklenmedi", ReferenceEquals(oturum, Oturum.Aktif) && LogSay(id, "Giris") == 1 && hi.OncekiGiris(id) == onceki);
        Bak("Kilit logları ayrı", LogSay(id, "EkranKilitlendi") == 1 && LogSay(id, "EkranKilidiAcildi") == 1 && LogSay(id, "EkranKilidiHatali") == 1);
        DataTable g = hi.GirisGecmisi(id, 50);
        Bak("Giriş geçmişinde görünür", g.Select("[Yöntem] = 'Ekran kilidi'").Length == 2);
        Bak("Logda şifre yok", (int)Tek("SELECT COUNT(*) FROM Loglar WHERE Aciklama LIKE N'%" + S1 + "%' OR Aciklama LIKE N'%yanlis1%'") == 0);

        for (int i = 0; i < 4; i++) ki.EkranKilidiniAc("yanlis1");
        Hata<GirisReddedildiException>("5. yanlış şifre hesabı kilitler", () => ki.EkranKilidiniAc("yanlis1"), "çok fazla");
        Hata<GirisReddedildiException>("Kilitliyken doğru şifre de açmaz", () => ki.EkranKilidiniAc(S1), "çok fazla");
        Hata<GirisReddedildiException>("Giriş ekranı da kilitli", () => ki.GirisYap("kilit" + Ek, S1), "çok fazla");
        Bak("Kilit loglandı", LogSay(id, "HesapKilitlendi") == 1);
        Sql("UPDATE Kullanicilar SET KilitBitis = NULL, Aktif = 0 WHERE KullaniciId = " + id);
        Hata<GirisReddedildiException>("Kapatılmış hesapla devam edilmez", () => ki.EkranKilidiniAc(S1), "kapatılmış");
        Sql("UPDATE Kullanicilar SET Aktif = 1, SilmeIstegiTarihi = GETDATE() WHERE KullaniciId = " + id);
        Bak("Kilit açmak silme isteğini iptal etmez", ki.EkranKilidiniAc(S1) && Alan(id, "SilmeIstegiTarihi") != DBNull.Value);
    }

    static void KilitSuresi()
    {
        int id = Personel("sure"), baska = Personel("sureb");
        ki.GirisYap("sure" + Ek, S1);
        Bak("Varsayılan 30 dakika", hi.BostaKilitDakika(id) == 30);
        foreach (int dk in new[] { 0, 5, 15, 30, 60, 120 }) { hi.BostaKilitAyarla(id, dk); if (hi.BostaKilitDakika(id) != dk) Bak("Süre yazılmadı", false, dk.ToString()); }
        Bak("Altı süre de seçilebilir", hi.BostaKilitDakika(id) == 120 && LogSay(id, "BostaKilitAyari") == 6);
        using (HesapAyarlariPaneli p = new HesapAyarlariPaneli())
        {
            Cagir(p, "DurumlariYenile");
            ComboBox c = (ComboBox)p.Controls.Find("cmbKilit", true)[0];
            Bak("Hesap ayarlarında kayıtlı süre seçili gelir", c.Enabled && c.Text == "120 dakika" && c.Items.Count == 6, c.Text);
        }
        Hata<ArgumentException>("Listede olmayan süre", () => hi.BostaKilitAyarla(id, 7), "listeden");
        Hata<UnauthorizedAccessException>("Başkasının süresi değişmez", () => hi.BostaKilitAyarla(baska, 0), "kendi");
        Hata<UnauthorizedAccessException>("Başkasının süresi okunmaz", () => hi.BostaKilitDakika(baska), "kendi");
    }

    // Pencere gösterilmez: yalnız tutamacı oluşturulmuş pencerede gizleme ve sorusuz kapatma denenir.
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr p, int ozellik, out int deger, int boyut);
    [DllImport("user32.dll")] static extern int GetClassLong(IntPtr p, int alan);

    static void PencereGizleme()
    {
        Type t = typeof(BostaKilit).Assembly.GetType("SigortaPoliceYonetimi.Forms.OturumKilidi");
        MethodInfo gizlet = t.GetNestedType("NativeMethods", BindingFlags.NonPublic).GetMethod("Gizlet");
        using (Form f = new Form())
        {
            int gizli;
            bool tamam = (bool)gizlet.Invoke(null, new object[] { f.Handle, true });
            DwmGetWindowAttribute(f.Handle, 14, out gizli, 4);
            Bak("Windows pencereyi gizlemeyi kabul eder", tamam && (gizli & 1) == 1, "durum=" + gizli);
            gizlet.Invoke(null, new object[] { f.Handle, false });
            DwmGetWindowAttribute(f.Handle, 14, out gizli, 4);
            Bak("Gizleme geri alınır", (gizli & 1) == 0, "durum=" + gizli);
        }
        using (Form f = new Form())
        {
            CloseReason neden = CloseReason.None;
            f.FormClosing += (s, e) => neden = e.CloseReason;
            IntPtr h = f.Handle;
            typeof(Control).GetMethod("SetState", Gizli).Invoke(f, new object[] { 0x20, true });   // ShowDialog ile açılmış gibi
            t.GetMethod("ModaliKapat", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { f });
            Bak("Oturum kapanırken açık pencere soru sormadan, 'Vazgeç' sonucuyla kapanır", neden == CloseReason.WindowsShutDown && f.DialogResult == DialogResult.Cancel,
                neden + ", " + f.DialogResult);
            typeof(Control).GetMethod("SetState", Gizli).Invoke(f, new object[] { 0x20, false });
        }
        Oturum.Ac(yon);
        BostaKilit k = new BostaKilit();
        Bak("Kilit penceresinde kapatma düğmesi yok (Alt+F4)", (GetClassLong(k.Handle, -26) & 0x200) != 0);
        FormClosingEventArgs kapanis = new FormClosingEventArgs(CloseReason.UserClosing, false);
        typeof(BostaKilit).GetMethod("OnFormClosing", Gizli).Invoke(k, new object[] { kapanis });
        Bak("Kişi kapatmaya çalışırsa reddedilir", kapanis.Cancel);
        kapanis = new FormClosingEventArgs(CloseReason.WindowsShutDown, false);
        typeof(BostaKilit).GetMethod("OnFormClosing", Gizli).Invoke(k, new object[] { kapanis });
        Bak("Windows kapanırken engel olmaz", !kapanis.Cancel);
        object[] esc = { new Message(), Keys.Escape };
        Bak("Esc yutulur", (bool)typeof(BostaKilit).GetMethod("ProcessCmdKey", Gizli).Invoke(k, esc) && k.DialogResult == DialogResult.None);
        typeof(BostaKilit).GetMethod("KilitBitti", Gizli).Invoke(k, null);
        Bak("Kilit bitince pencere kapanır", k.IsDisposed);
    }

    // ---------------- Resim ----------------

    static void GorunurSay(Control c) { IntPtr h = c.Handle; typeof(Control).GetMethod("SetState", Gizli).Invoke(c, new object[] { 2, true }); }
    static void Gorunur(Control c) { foreach (Control k in c.Controls) { IntPtr h = k.Handle; Gorunur(k); } }
    static void Cagir(object o, string ad, params object[] p) { o.GetType().GetMethod(ad, Gizli).Invoke(o, p); }
    static void Ciz(Control c, string dosya)
    {
        GorunurSay(c); Gorunur(c); c.PerformLayout();
        using (Bitmap b = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new Rectangle(Point.Empty, c.Size)); b.Save(dosya); }
    }
    static void Panel(string dosya)
    {
        HesapAyarlariPaneli p = new HesapAyarlariPaneli { Dock = DockStyle.None, Size = new Size(1100, 1060) };
        GorunurSay(p); Gorunur(p); Cagir(p, "DurumlariYenile"); Cagir(p, "Yerlestir");
        Ciz(p, dosya);
    }

    static void Resim(string klasor)
    {
        Directory.CreateDirectory(klasor);
        Application.EnableVisualStyles();
        Func<string, string> yol = ad => Path.Combine(klasor, ad + ".png");
        int id = Personel("resim");
        ki.GirisYap("resim" + Ek, S1);
        Ciz(new EksikBilgiForm(hi.EksikBilgiler(id)), yol("eksik_sifre"));
        Sql("UPDATE Kullanicilar SET Soyad = N'' WHERE KullaniciId = " + id);
        EksikBilgiForm iki = new EksikBilgiForm(hi.EksikBilgiler(id));
        GorunurSay(iki); Gorunur(iki); Cagir(iki, "Kaydet_Click", null, EventArgs.Empty);
        Ciz(iki, yol("eksik_ikisi_hatali"));
        Sql("UPDATE Kullanicilar SET SifreDegismeli = 0 WHERE KullaniciId = " + id);
        Ciz(new EksikBilgiForm(hi.EksikBilgiler(id)), yol("eksik_ad"));

        Oturum.Ac(yon);
        Ciz(new AdDegistirForm(), yol("ad_personel"));
        Panel(yol("panel_yonetici"));
        BostaKilit k = new BostaKilit();
        k.Controls.Find("lblHata", true)[0].Text = "Çok fazla hatalı deneme. 15 dakika sonra tekrar deneyin.";
        Ciz(k, yol("kilit"));
        k = new BostaKilit();
        GorunurSay(k); Gorunur(k); Cagir(k, "CikisiSor", true);
        Ciz(k, yol("kilit_cikis"));
        int m = new KayitIslemleri().KayitOl("Mert", "Can", "r" + Ek + "@ornek.com", "r" + Ek, S1, true, true);
        Oturum.Ac(new Kullanici(m, "r" + Ek, "Mert Can", "Musteri"));
        Ciz(new AdDegistirForm(), yol("ad_musteri"));
        Panel(yol("panel_musteri"));
    }
}
