// İşlem kayıtları sayfası ve veritabanı yedeği denemesi (S1, S2). Yalnız SigortaDB_TestB veritabanında çalışır.
//   bash testdb.sh B && bash derle.sh B ; sonra csc /r:SigortaPoliceYonetimi.exe test_yonetim.cs  (C# 5 sözdizimi)
//   test_yonetim.exe → kurallar ;  test_yonetim.exe resim KLASÖR → pencereleri göstermeden resme çizer
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;
using SigortaPoliceYonetimi.Forms;
using SigortaPoliceYonetimi.Models;

class TestYonetim
{
    const BindingFlags Gizli = BindingFlags.NonPublic | BindingFlags.Instance;
    static int gecti, kaldi;
    static VeriTabani vt;
    static IslemKayitlari ik;
    static YedekIslemleri yi;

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
            if (ex is TargetInvocationException) ex = ex.InnerException;
            string m = ex.Message.Split('\r', '\n')[0];
            Bak(ad, ex is T && m.IndexOf(parca, StringComparison.CurrentCultureIgnoreCase) >= 0, ex.GetType().Name + ": " + m);
        }
    }
    static object Tek(string sql, params object[] p) { return vt.ExecuteScalar(sql, P(p)); }
    static int Sql(string sql, params object[] p) { return vt.ExecuteNonQuery(sql, P(p)); }
    static System.Data.SqlClient.SqlParameter[] P(object[] p) { return p.Select((d, i) => VeriTabani.Parametre("@" + i, d)).ToArray(); }

    static void Log(string islem, string aciklama, object kisi, DateTime tarih)
    {
        Sql("INSERT INTO Loglar (Tarih, KullaniciId, Islem, Aciklama) VALUES (@0, @1, @2, @3)", tarih, kisi, islem, aciklama);
    }
    static IslemKaydiSuzgeci S(string ara, string grup = "", DateTime? ilk = null, DateTime? son = null)
    {
        IslemKaydiSuzgeci s = new IslemKaydiSuzgeci { Arama = ara, Grup = grup };
        if (ilk.HasValue) s.Ilk = ilk.Value;
        if (son.HasValue) s.Son = son.Value;
        return s;
    }

    [STAThread]
    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        vt = new VeriTabani();
        string db = Tek("SELECT DB_NAME()").ToString();
        if (db != "SigortaDB_TestB") { Console.WriteLine("DURDURULDU: test veritabanı değil (" + db + ")"); return 2; }
        Tarife.Yukleyici = () => new TarifeIslemleri().Hepsi(); TcIslemleri.Hazirla();
        ik = new IslemKayitlari(); yi = new YedekIslemleri();
        Kullanici yon = new Kullanici(3, "yonetici", "Test Yönetici", "Yonetici");
        if (a.Length == 2 && a[0] == "resim") { Resim(a[1], yon); return 0; }
        Oturum.Ac(yon);
        Kayitlar();
        Hiz();
        Yedek();
        Yetki(yon);
        Console.WriteLine("\nÖZET: " + gecti + " geçti, " + kaldi + " kaldı");
        return kaldi == 0 ? 0 : 1;
    }

    static void Kayitlar()
    {
        Console.WriteLine("--- İşlem kayıtları");
        DateTime bugun = DateTime.Today;
        Sql("DELETE FROM Loglar WHERE Aciklama LIKE N'%zz[1-4]%'");   // önceki denemeden kalanlar
        string yoneticiAdi = (string)Tek("SELECT AdSoyad FROM Kullanicilar WHERE KullaniciId = 3");
        Log("Giris", "zz1 giriş", 3, bugun.AddHours(1));
        Log("GirisBasarisiz", "zz1 deneme", null, bugun.AddHours(2));
        Log("PoliceKapandi", "zz1 süre", null, bugun.AddHours(3));
        Log("YeniTanimsizKod", "zz1 tanımsız", 3, bugun.AddHours(4));
        Log("HasarKarar", "Hasar #9 Reddedildi zz1", 2, bugun.AddHours(5));
        Log("HasarKarar", "Hasar #9 Onaylandı, tutar 5 TL zz1", 2, bugun.AddHours(6));
        DataTable t = ik.Listele(S("zz1"));
        Bak("Sütunlar", string.Join(",", t.Columns.Cast<DataColumn>().Select(c => c.ColumnName)) == "LogId,Tarih,Kişi,İşlem,Açıklama,Olumsuz");
        Bak("Yeniden eskiye", t.Rows.Count == 6 && t.Rows.Cast<DataRow>().Select(r => (DateTime)r["Tarih"]).SequenceEqual(
            t.Rows.Cast<DataRow>().Select(r => (DateTime)r["Tarih"]).OrderByDescending(x => x)));
        Func<string, DataRow> bul = ac => t.Select("[Açıklama] = '" + ac + "'")[0];
        Bak("Türkçe ad ve kişi", (string)bul("zz1 giriş")["İşlem"] == "Giriş yapıldı" && (string)bul("zz1 giriş")["Kişi"] == yoneticiAdi);
        Bak("Kişisiz hatalı deneme: Bilinmiyor, kırmızı", (string)bul("zz1 deneme")["Kişi"] == "Bilinmiyor" && (bool)bul("zz1 deneme")["Olumsuz"]);
        Bak("Kişisiz otomatik kayıt: Sistem", (string)bul("zz1 süre")["Kişi"] == "Sistem" && !(bool)bul("zz1 süre")["Olumsuz"]);
        Bak("Tanınmayan kod olduğu gibi", (string)bul("zz1 tanımsız")["İşlem"] == "YeniTanimsizKod");
        Bak("Yalnız reddedilen hasar kararı kırmızı", (bool)bul("Hasar #9 Reddedildi zz1")["Olumsuz"] && !(bool)bul("Hasar #9 Onaylandı, tutar 5 TL zz1")["Olumsuz"]);

        Bak("Grup: Hasar", ik.Say(S("zz1", "Hasar")) == 2 && ik.Listele(S("zz1", "Hasar")).Rows.Count == 2);
        Bak("Grup: Diğer tanınmayanı da alır", ik.Listele(S("zz1", "Diğer")).Rows.Count == 1);
        Bak("Grupların toplamı hepsine eşit", IslemKayitlari.Gruplar.Sum(g => ik.Say(S("", g))) == ik.Say(S("")), ik.Say(S("")) + " kayıt");
        Hata<ArgumentException>("Geçersiz grup", () => ik.Listele(S("", "x' OR 1=1--")), "geçersiz");
        Bak("Kişi adıyla arama", ik.Listele(S(yoneticiAdi)).Rows.Count > 0 && ik.Say(S("bilinmiyor")) >= 1);

        Log("Giris", "zz2 %100_[a]'; DROP TABLE Loglar--", 3, bugun);
        Log("Giris", "zz2 düz", 3, bugun);
        foreach (string s in new[] { "zz2 %", "%100_", "_[", "'; DROP TABLE Loglar--" })
            Bak("Özel karakter yalnız metindir: " + s, ik.Listele(S(s)).Rows.Count == 1);
        Bak("Tek başına % her şeyi getirmez", ik.Listele(S("%")).Rows.Count == 1);

        DateTime g1 = new DateTime(2020, 5, 10);
        Log("Giris", "zz3 önceki gün", 3, g1.AddMilliseconds(-10));
        Log("Giris", "zz3 ilk an", 3, g1);
        Log("Giris", "zz3 son an", 3, g1.AddDays(1).AddMilliseconds(-10));
        Log("Giris", "zz3 sonraki gün", 3, g1.AddDays(1));
        Bak("Tarih aralığında iki gün de dahil", ik.Say(S("zz3", "", g1, g1)) == 2);
        Bak("Varsayılan aralık son 30 gün", ik.Say(S("zz3")) == 0 && new IslemKaydiSuzgeci().Ilk == bugun.AddDays(-30));
        Hata<ArgumentException>("Ters aralık", () => ik.Listele(S("", "", g1, g1.AddDays(-1))), "başlangıç");

        Console.WriteLine("--- Sayfalama");
        // Aynı saniyede çok kayıt: sıra LogId ile belli olmalı
        Sql("INSERT INTO Loglar (Tarih, KullaniciId, Islem, Aciklama) SELECT TOP 250 DATEADD(SECOND, (ROW_NUMBER() OVER (ORDER BY (SELECT 1)) % 3), @0), 3, N'Giris', N'zz4' FROM sys.all_columns", g1);
        IslemKaydiSuzgeci su = S("zz4", "", g1, g1);
        List<int> idler = new List<int>();
        DataTable sayfa = ik.Listele(su);
        string boylar = "";
        while (true)
        {
            boylar += sayfa.Rows.Count + " ";
            idler.AddRange(sayfa.Rows.Cast<DataRow>().Select(r => (int)r["LogId"]));
            if (sayfa.Rows.Count < IslemKayitlari.SayfaBoyu) break;
            Log("Giris", "zz4", 3, g1.AddHours(5));   // arada yeni kayıt yazılır
            sayfa = ik.Listele(su, sayfa.Rows[sayfa.Rows.Count - 1]);
        }
        Bak("Arada kayıt yazılsa da tekrar ve atlama yok", boylar == "100 100 50 " && idler.Distinct().Count() == 250, boylar);
        Bak("Toplam sayı", ik.Say(su) == 252);

        // Uygulamanın yazdığı bütün kodların Türkçe karşılığı olmalı: kaynak dosyalardaki kodlar tablodan geçirilir
        System.Collections.IDictionary turler = (System.Collections.IDictionary)typeof(IslemKayitlari).GetField("Turler", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        string kok = @"C:\Users\ASUS\Desktop\sigortam\Sigorta";
        SortedSet<string> kodlar = new SortedSet<string>();
        foreach (string kl in new[] { @"SigortaPoliceYonetimi\Data", @"SigortaPoliceYonetimi\Forms", "SigortaPoliceYonetimi.Mobil" })
            foreach (string d in Directory.GetFiles(Path.Combine(kok, kl), "*.cs"))
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(d),
                    @"(?:Logla|LogEkle|LogAsync|\.Yaz|OturumuBaslat|OturumAc|EpostaDogrulatVeGir)\((?:[^""()]|\.Value)*?""([A-Za-z]+)""(?:\s*:\s*""([A-Za-z]+)"")?"))
                    for (int i = 1; i <= 2; i++) if (m.Groups[i].Success) kodlar.Add(m.Groups[i].Value);
        // Adı sabitte duran kodlar
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(kok, @"SigortaPoliceYonetimi\Data\KullaniciIslemleri.cs")), @"\bEkranKili\w+\s*=\s*""(\w+)"""))
            kodlar.Add(m.Groups[1].Value);
        foreach (string k in new[] { "AdDegisti", "AdTamamlandi", "PoliceBaglaBasarisiz", "VeritabaniYedegi" }) kodlar.Add(k);
        string eksik = string.Join(", ", kodlar.Where(k => !turler.Contains(k)));
        Bak("Koddaki her işlemin Türkçe adı var", kodlar.Count > 35 && eksik == "", kodlar.Count + " kod; eksik: " + eksik);
    }

    static void Hiz()
    {
        Console.WriteLine("--- Hız (200.000 kayıt)");
        // Yarıda kalmış önceki denemeden kalanlar
        Sql("DROP INDEX IF EXISTS IX_Loglar_Tarih ON dbo.Loglar; DELETE FROM Loglar WHERE Aciklama = N'hız denemesi'");
        Sql("INSERT INTO Loglar (Tarih, KullaniciId, Islem, Aciklama) SELECT TOP 200000 DATEADD(MINUTE, -(ROW_NUMBER() OVER (ORDER BY (SELECT 1)) % 500000), GETDATE()), 1, N'PoliceEkle', N'hız denemesi' FROM sys.all_columns a CROSS JOIN sys.all_columns b");
        foreach (string durum in new[] { "indekssiz", "indeksli" })
        {
            if (durum == "indeksli") Sql("CREATE INDEX IX_Loglar_Tarih ON dbo.Loglar(Tarih DESC, LogId DESC) INCLUDE (KullaniciId, Islem)");
            foreach (string ara in new[] { "", "bulunmaz" })
            {
                Stopwatch s = Stopwatch.StartNew();
                ik.Listele(S(ara)); ik.Say(S(ara));
                Bak(durum + ", arama '" + ara + "' 2 saniyeden kısa", s.ElapsedMilliseconds < 2000, s.ElapsedMilliseconds + " ms");
            }
        }
        Sql("DROP INDEX IX_Loglar_Tarih ON dbo.Loglar; DELETE FROM Loglar WHERE Aciklama = N'hız denemesi'");
    }

    static bool DosyaVar(string yol) { return Convert.ToInt32(Tek("SELECT file_exists FROM sys.dm_os_file_exists(@0)", yol)) == 1; }

    /// <summary>Yalnız bu testin oluşturduğu dosyayı siler; ad kalıbı uymuyorsa hiçbir şey yapmaz.</summary>
    static void YedekSil(string yol)
    {
        if (yol == null || !System.Text.RegularExpressions.Regex.IsMatch(yol, @"^[^*?]+\\SigortaDB_TestB_\d{8}_\d{6}\.bak$")) return;
        Sql("EXEC master.sys.xp_delete_files @0", yol);
    }

    static void Yedek()
    {
        Console.WriteLine("--- Yedek");
        DateTime once = Convert.ToDateTime(Tek("SELECT GETDATE()")).AddSeconds(-1);
        string yol = null;
        try
        {
            Task<string> ilk = Task.Run(() => yi.YedekAl());
            string ikinci = null, engel = "";
            while (!ilk.IsCompleted && engel == "")   // ilki sürerken ikincisi başlamamalı
            {
                FieldInfo f = typeof(YedekIslemleri).GetField("suruyor", BindingFlags.NonPublic | BindingFlags.Static);
                if ((int)f.GetValue(null) == 0) continue;
                try { ikinci = new YedekIslemleri().YedekAl(); } catch (InvalidOperationException ex) { engel = ex.Message; }
            }
            yol = ilk.Result;
            YedekSil(ikinci);
            Bak("İki kez başlatılamaz", ikinci == null && engel.Contains("bir yedek alınıyor"), engel);
            string klasor = (string)Tek("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(4000))");
            Bak("Varsayılan klasörde, doğru adla", yol.StartsWith(klasor) && System.Text.RegularExpressions.Regex.IsMatch(yol, @"\\SigortaDB_TestB_\d{8}_\d{6}\.bak$"), yol);
            Bak("Dosya oluştu", DosyaVar(yol));
            DataRow b = vt.ExecuteQuery("SELECT TOP 1 is_copy_only, has_backup_checksums, type, database_name FROM msdb.dbo.backupset WHERE database_name = DB_NAME() ORDER BY backup_set_id DESC").Rows[0];
            Bak("Tam, COPY_ONLY ve CHECKSUM'lı", (bool)b[0] && (bool)b[1] && (string)b[2] == "D");
            DateTime? son = yi.SonYedek();
            Bak("Son yedek tarihi okunur", son.HasValue && son.Value >= once && yi.GecmisOkundu, son.ToString());
            string log = (string)Tek("SELECT TOP 1 Aciklama FROM Loglar WHERE Islem = N'VeritabaniYedegi' AND KullaniciId = 3 ORDER BY LogId DESC");
            Bak("Log yalnız dosya adını içerir", log != null && log.EndsWith(yol.Substring(yol.LastIndexOf('\\') + 1)) && !log.Contains("\\"), log);

            MethodInfo klasorlu = typeof(YedekIslemleri).GetMethod("YedekAl", Gizli, null, new[] { typeof(string) }, null);
            int logSay = (int)Tek("SELECT COUNT(*) FROM Loglar WHERE Islem = N'VeritabaniYedegi'");
            Hata<InvalidOperationException>("Olmayan klasör anlaşılır söylenir", () => klasorlu.Invoke(yi, new object[] { klasor + @"\olmayan_klasor_testb" }), "klasörü bulunamadı");
            Bak("Başarısız yedek loglanmaz", (int)Tek("SELECT COUNT(*) FROM Loglar WHERE Islem = N'VeritabaniYedegi'") == logSay);
            Hata<InvalidOperationException>("Hatadan sonra yeniden denenebilir", () => klasorlu.Invoke(yi, new object[] { klasor + @"\olmayan_klasor_testb" }), "klasörü bulunamadı");
        }
        finally { YedekSil(yol); }
        Bak("Test dosyası silindi", yol != null && !DosyaVar(yol));
    }

    static void Yetki(Kullanici yon)
    {
        Console.WriteLine("--- Yetki");
        DataTable t = ik.Listele(S(""));
        Action[] isler = { () => ik.Listele(S("")), () => ik.Listele(S(""), t.Rows[0]), () => ik.Say(S("")), () => yi.YedekAl(), () => yi.SonYedek() };
        foreach (Kullanici k in new[] { new Kullanici(1, "acente", "A", "Acente"), new Kullanici(2, "uzman", "U", "HasarUzmani"), new Kullanici(9, "m", "M", "Musteri") })
        {
            Oturum.Ac(k);
            for (int i = 0; i < isler.Length; i++) Hata<UnauthorizedAccessException>(k.RolAdi + " reddedilir (" + (i + 1) + ")", isler[i], "yetkiniz yok");
        }
        Oturum.Kapat();
        for (int i = 0; i < isler.Length; i++) Hata<UnauthorizedAccessException>("Oturumsuz reddedilir (" + (i + 1) + ")", isler[i], "giriş yapmanız");
        Oturum.Ac(yon);
    }

    // ---------------- Resim (kural denemesinden sonra, onun verileriyle) ----------------

    static void GorunurSay(Control c) { IntPtr h = c.Handle; typeof(Control).GetMethod("SetState", Gizli).Invoke(c, new object[] { 2, true }); }
    static void Gorunur(Control c) { foreach (Control k in c.Controls) { IntPtr h = k.Handle; Gorunur(k); } }
    static void Cagir(object o, string ad, params object[] p) { o.GetType().GetMethod(ad, Gizli).Invoke(o, p.Length == 0 ? null : p); }
    static void Ciz(Control c, string dosya)
    {
        GorunurSay(c); Gorunur(c); c.PerformLayout();
        using (Bitmap b = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new Rectangle(Point.Empty, c.Size)); b.Save(dosya); }
    }

    static void Resim(string klasor, Kullanici yon)
    {
        Directory.CreateDirectory(klasor);
        Application.EnableVisualStyles();
        Oturum.Ac(yon);
        Sql("INSERT INTO Loglar (Tarih, KullaniciId, Islem, Aciklama) SELECT TOP 150 DATEADD(HOUR, -ROW_NUMBER() OVER (ORDER BY (SELECT 1)), GETDATE()), 1, N'PoliceEkle', N'KSK-2026-0099 (Kasko) düzenlendi, prim 12.500,00 TL.' FROM sys.all_columns");
        Log("GirisBasarisiz", "Kayıtlı olmayan bir kullanıcı adıyla giriş denemesi.", null, DateTime.Now);
        Log("HasarKarar", "Hasar #9 Reddedildi", 2, DateTime.Now);
        Log("PoliceIptal", "KSK-2026-0098 iptal edildi. Neden: " + new string('x', 40) + " uzun açıklama satıra sığmayınca kısalır, tamamı ipucunda görünür ve tablo yatay kaymaz.", 1, DateTime.Now);
        IslemKayitlariForm f = new IslemKayitlariForm();
        f.FormBorderStyle = FormBorderStyle.None;
        f.ClientSize = new Size(1080, 600);   // 1366 pencerede menüden kalan alan
        GorunurSay(f); f.CreateControl(); Gorunur(f);
        typeof(IslemKayitlariForm).GetField("yuklendi", Gizli).SetValue(f, true);
        Cagir(f, "Listele");
        DataGridView g = (DataGridView)f.Controls.Find("dgvIslemKayitlari", true)[0];
        Control ara = f.Controls.Find("txtAra", true)[0];
        Console.WriteLine("satır=" + g.Rows.Count + " sütun toplamı=" + g.Columns.GetColumnsWidth(DataGridViewElementStates.Visible) + " tablo=" + g.ClientSize.Width + " süzgeç sonu=" + ara.Right);
        Ciz(f, Path.Combine(klasor, "kayitlar.png"));
        Cagir(f, "DahaFazla");
        Console.WriteLine("daha fazla: satır=" + g.Rows.Count + " " + f.Controls.Find("lblKayitSayisi", true)[0].Text);
        DisariAktarma.ExcelYaz(Path.Combine(klasor, "kayitlar.xlsx"), new[] { new AktarilacakTablo("İşlem kayıtları", g) });
        DisariAktarma.PdfYaz(Path.Combine(klasor, "kayitlar.pdf"), new[] { new AktarilacakTablo("İşlem kayıtları", g) });
        DateTimePicker ilk = (DateTimePicker)f.Controls.Find("dtpIlk", true)[0], son = (DateTimePicker)f.Controls.Find("dtpSon", true)[0];
        DateTime eskiIlk = ilk.Value, ileri = DateTime.Today.AddDays(5);
        ilk.Value = ileri;
        Cagir(f, "TarihUygula");
        Console.WriteLine("ters aralık düzeldi: " + (son.Value.Date == ileri) + ", satır=" + g.Rows.Count);
        ilk.Value = eskiIlk;
        ara.Text = "böyle bir kayıt yok";
        Cagir(f, "Listele");
        Ciz(f, Path.Combine(klasor, "bos.png"));

        YedekForm y = new YedekForm();
        GorunurSay(y); Cagir(y, "SonYedegiYaz");
        Ciz(y, Path.Combine(klasor, "yedek.png"));
        Cagir(y, "Basarili", @"C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup\SigortaDB_20261224_153000.bak");
        Ciz(y, Path.Combine(klasor, "yedek_tamam.png"));
    }
}
