// Güvenlik testleri (GT1-GT4, GT6, GT7). Yalnız SigortaDB_TestA veritabanında çalışır; e-posta ayarlıysa durur.
//   bash testdb.sh A && bash derle.sh A ; sonra csc /r:SigortaPoliceYonetimi.exe test_guvenlik.cs  (C# 5 sözdizimi)
// GT1 yansımayla çalışır: tanıdığı sınıflara eklenen korumasız bir metot ya da tanımadığı yeni bir sınıf testi KALDIRIR.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;
using SigortaPoliceYonetimi.Forms;
using SigortaPoliceYonetimi.Models;

class GuvenlikTesti
{
    static int gecti, kaldi, sayac;
    static VeriTabani vt;
    static readonly DateTime Bugun = DateTime.Today;
    static readonly string Ek = DateTime.Now.ToString("HHmmssfff");
    /// <summary>GT7'de aranacak gizli değerler (değerin kendisi ekrana yazılmaz).</summary>
    static readonly List<KeyValuePair<string, string>> Gizliler = new List<KeyValuePair<string, string>>();
    static readonly string LogKlasoru = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sigorta360");

    static void Bak(string ad, bool kosul, string ayrinti = "")
    {
        if (kosul) gecti++; else kaldi++;
        Console.WriteLine((kosul ? "GEÇTİ  " : "KALDI  ") + ad + (ayrinti == "" ? "" : "  → " + ayrinti));
    }
    static void Bilgi(string metin) { Console.WriteLine("BİLGİ  " + metin); }
    static string Kisa(Exception ex) { return ex.GetType().Name + ": " + ex.Message.Split('\r', '\n')[0]; }
    static void Hata<T>(string ad, Action isi, string parca) where T : Exception
    {
        try { isi(); Bak(ad, false, "hata bekleniyordu"); }
        catch (Exception ex) { Bak(ad, ex is T && ex.Message.IndexOf(parca, StringComparison.CurrentCultureIgnoreCase) >= 0, Kisa(ex)); }
    }
    static object Tek(string sql, params object[] p) { return vt.ExecuteScalar(sql, p.Select((d, i) => VeriTabani.Parametre("@" + i, d)).ToArray()); }
    static int Say(string sql, params object[] p) { return Convert.ToInt32(Tek(sql, p)); }
    static void Sql(string sql, params object[] p) { vt.ExecuteNonQuery(sql, p.Select((d, i) => VeriTabani.Parametre("@" + i, d)).ToArray()); }
    static string Gizli(string ne, string deger) { Gizliler.Add(new KeyValuePair<string, string>(ne, deger)); return deger; }
    static string Tc(int m) { return TcSifreleme.Coz((byte[])Tek("SELECT TcSifreli FROM Musteriler WHERE MusteriId = @0", m)); }
    static Kullanici Rol(string rol) { return new Kullanici(rol == "Yonetici" ? 3 : rol == "HasarUzmani" ? 2 : 1, "deneme", "Deneme Kişi", rol); }

    class Hesap { public int Id; public string Ad, Posta, Sifre; }

    /// <summary>Kayıt ol + e-posta doğrulama; müşteri numarası verilirse poliçeyle bağlar. Oturum kapalı döner.</summary>
    static Hesap YeniHesap(int? musteriId)
    {
        string ek = "g_" + Ek + "_" + (++sayac);
        Hesap h = new Hesap { Ad = ek, Posta = ek + "@ornek.com", Sifre = Gizli("şifre", "Gz" + ek + "Parola7") };
        h.Id = new KayitIslemleri().KayitOl("Deneme", "Müşteri", h.Posta, h.Ad, h.Sifre, true, true);
        DogrulamaIslemleri d = new DogrulamaIslemleri();
        if (!d.Dogrula(h.Id, DogrulamaIslemleri.Kayit, Gizli("kod", d.KodUret(h.Id, DogrulamaIslemleri.Kayit)))) throw new Exception("Doğrulama olmadı");
        if (musteriId != null)
        {
            Gir(h);
            new MusteriPanelIslemleri().Bagla(Tc(musteriId.Value), (string)Tek("SELECT TOP 1 PoliceNo FROM Policeler WHERE MusteriId = @0 ORDER BY PoliceId", musteriId));
        }
        Oturum.Kapat();
        return h;
    }
    static void Gir(Hesap h) { new KullaniciIslemleri().OturumuBaslat(h.Id, "Giris"); }

    /// <summary>Kurala uyan uydurma TC (9 haneden üretilir).</summary>
    static string UydurmaTc(string dokuz)
    {
        int[] d = dokuz.Select(c => c - '0').ToArray();
        int on = ((d.Where((x, i) => i % 2 == 0).Sum() * 7 - d.Where((x, i) => i % 2 == 1).Sum()) % 10 + 10) % 10;
        return dokuz + on + (d.Sum() + on) % 10;
    }

    [STAThread]
    static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        vt = new VeriTabani();
        string db = Tek("SELECT DB_NAME()").ToString();
        if (db != "SigortaDB_TestA") { Console.WriteLine("DURDURULDU: test veritabanı değil (" + db + ")"); return 2; }
        if (EpostaGonderici.Ayarli) { Console.WriteLine("DURDURULDU: e-posta ayarlı, deneme test modunda çalışır."); return 2; }
        if (string.IsNullOrEmpty(System.Configuration.ConfigurationManager.AppSettings["TcAnahtarYolu"])) { Console.WriteLine("DURDURULDU: ayrı TC anahtarı verilmemiş."); return 2; }

        Dictionary<string, long> logBoyu = new Dictionary<string, long>();
        foreach (string f in new[] { "hata_log.txt", "islem_log.txt" })
        {
            string yol = Path.Combine(LogKlasoru, f);
            logBoyu[yol] = File.Exists(yol) ? new FileInfo(yol).Length : 0;
        }
        Tarife.Yukleyici = () => new TarifeIslemleri().Hepsi();
        TcIslemleri.Hazirla();
        foreach (DataRow r in vt.ExecuteQuery("SELECT MusteriId FROM Musteriler").Rows) Gizli("TC", Tc((int)r[0]));

        Action[] bolumler = { GT3_Arama, GT2_Sahiplik, GT4_Excel, GT6_Kilit, GT6_Kodlar, GT1_Yetki, GT1_HesapEleGecirme, GT7_HataMesajlari };
        foreach (Action b in bolumler)
        {
            Console.WriteLine("\n--- " + b.Method.Name);
            Oturum.Kapat();
            try { b(); } catch (Exception ex) { Bak(b.Method.Name + " yarıda kaldı", false, ex.ToString()); }
        }
        Oturum.Kapat();
        Console.WriteLine("\n--- GT7_Izler");
        try { GT7_Izler(logBoyu); } catch (Exception ex) { Bak("GT7_Izler yarıda kaldı", false, ex.ToString()); }
        Console.WriteLine("\nÖZET: " + gecti + " geçti, " + kaldi + " kaldı");
        return kaldi == 0 ? 0 : 1;
    }

    // ================= GT3: SQL injection ve özel karakterler =================

    static readonly string[] Metinler = { "'", "\"", "%", "_", "[", "]", "[]", "--", ";", "/*", "*/", "%%", "[a-z]", "' OR 1=1 --", "' OR '1'='1",
        "x'; DROP TABLE Loglar; --", "%' OR '%'='", "') OR (1=1", "\\", "%_[a]'" };

    static bool Icerir(object v, string p) { return v is string && ((string)v).IndexOf(p, StringComparison.CurrentCultureIgnoreCase) >= 0; }

    /// <summary>Aramanın sonucu, bütün listede metni düz yazı olarak içeren satırlarla aynı sayıda olmalı.</summary>
    static void Ara(string ad, Func<string, DataTable> ara)
    {
        List<DataRow> hepsi = ara("").Rows.Cast<DataRow>().ToList();
        List<string> hatalar = new List<string>();
        int bulunan = 0;
        foreach (string p in Metinler)
        {
            try
            {
                int beklenen = hepsi.Count(r => r.ItemArray.Any(v => Icerir(v, p))), gelen = ara(p).Rows.Count;
                bulunan += gelen;
                if (gelen != beklenen) hatalar.Add("[" + p + "] beklenen " + beklenen + ", gelen " + gelen);
                if (gelen >= hepsi.Count) hatalar.Add("[" + p + "] bütün liste geldi");
            }
            catch (Exception ex) { hatalar.Add("[" + p + "] " + Kisa(ex)); }
        }
        Bak(ad + ": " + Metinler.Length + " metin yalnız düz yazı olarak aranır", hepsi.Count > 1 && bulunan > 0 && hatalar.Count == 0,
            hatalar.Count > 0 ? string.Join(" | ", hatalar) : hepsi.Count + " satırlık listede toplam " + bulunan + " eşleşme");
    }

    /// <summary>Seçim listesinden gelen süzgeçlere aynı metinler verilince satır gelmemeli.</summary>
    static void Suzgec(string ad, Func<string, int> say)
    {
        List<string> hatalar = new List<string>();
        foreach (string p in Metinler)
            try { int n = say(p); if (n != 0) hatalar.Add("[" + p + "] " + n + " satır"); }
            catch (ArgumentException) { }   // tanınmayan süzgeç reddedildi
            catch (Exception ex) { hatalar.Add("[" + p + "] " + Kisa(ex)); }
        Bak(ad + " süzgeci satır sızdırmaz", hatalar.Count == 0, string.Join(" | ", hatalar));
    }

    static void GT3_Arama()
    {
        Oturum.Ac(Rol("Yonetici"));
        // Özel karakterli bir müşteri, poliçe, hasar ve kullanıcı: arama bunları bulmalı, başkasını bulmamalı
        int m = new MusteriIslemleri().Ekle(new Musteri("%_[a]' \"", "; -- /* */ \\ %%", Gizli("TC", UydurmaTc("100000001"))));
        Police p = new KaskoPolice("YENI", m, Bugun, Bugun.AddYears(1), "34 GVN 101", "Deneme", 2022, 500000m, 1);
        new PoliceIslemleri().Ekle(p);
        new HasarIslemleri().Ekle(new Hasar(p, new Prim(1000m), "Özel karakter % _ [ ] [] ' \" -- ; denemesi"));
        Hesap h = YeniHesap(null);
        Sql("UPDATE Kullanicilar SET Ad = N'%_[a]'' \" ;' WHERE KullaniciId = @0", h.Id);
        Oturum.Ac(Rol("Yonetici"));
        int tablo = Say("SELECT COUNT(*) FROM sys.tables"), musteri = Say("SELECT COUNT(*) FROM Musteriler");

        MusteriIslemleri mi = new MusteriIslemleri();
        PoliceIslemleri pi = new PoliceIslemleri();
        HasarIslemleri hi = new HasarIslemleri();
        OdemeIslemleri oi = new OdemeIslemleri();
        KullaniciYonetimi ky = new KullaniciYonetimi();
        IslemKayitlari ik = new IslemKayitlari();
        Ara("Müşteri listesi", x => mi.Listele(x));
        Ara("Poliçe listesi", x => pi.Listele("", x));
        Ara("Hasar listesi", x => hi.Listele("", x));
        Ara("Ödeme listesi", x => oi.Listele("", x));
        Ara("Müşteri prim raporu", x => new RaporIslemleri().MusteriPrimRaporu(x));
        Ara("Kullanıcı listesi", x => ky.Listele(x, ""));
        // Kayıtlar 100'erlik sayfalarla gelir; kaynak küçük tutulmazsa karşılaştırma şaşar
        Bak("İşlem kayıtları tek sayfaya sığıyor (karşılaştırma için)", ik.Say(new IslemKaydiSuzgeci { Ilk = Bugun }) <= IslemKayitlari.SayfaBoyu);
        Ara("İşlem kayıtları", x => ik.Listele(new IslemKaydiSuzgeci { Ilk = Bugun, Arama = x }));
        Suzgec("Poliçe türü", x => pi.Listele(x, "").Rows.Count);
        Suzgec("Hasar durumu", x => hi.Listele(x, "").Rows.Count);
        Suzgec("Ödeme durumu", x => oi.Listele(x, "").Rows.Count);
        Suzgec("Kullanıcı rolü", x => ky.Listele("", x).Rows.Count);
        Suzgec("İşlem grubu", x => ik.Say(new IslemKaydiSuzgeci { Grup = x }));
        Suzgec("Tarife türü", x => new TarifeIslemleri().Listele(x).Rows.Count);
        Suzgec("TC kayıtlı mı", x => mi.TcKayitliMi(x, 0) ? 1 : 0);

        // Giriş yolları
        Oturum.Kapat();
        KullaniciIslemleri ki = new KullaniciIslemleri();
        QrIslemleri qr = new QrIslemleri();
        List<string> giren = new List<string>();
        foreach (string x in Metinler.Where((s, i) => i % 3 == 1))   // şifre özeti bilerek yavaştır; hepsi dakikalar sürer
        {
            try { if (ki.GirisYap(x, x) != null) giren.Add("şifre " + x); } catch (GirisReddedildiException) { }
            if (ki.GoogleIleGiris(x) != null) giren.Add("google " + x);
            if (qr.Durum(x) != "Iptal") giren.Add("qr " + x);
            try { qr.GirisiTamamla(x); giren.Add("qr giriş " + x); } catch (GirisReddedildiException) { }
            if (ki.SifirlamaKoduDogru(x, x)) giren.Add("sıfırlama " + x);
            if (Oturum.Aktif != null) { giren.Add("oturum " + x); Oturum.Kapat(); }
        }
        Bak("Giriş, Google, QR ve şifre sıfırlama bu metinlerle açılmaz", giren.Count == 0, string.Join(" | ", giren));
        Bak("Tablolar ve müşteriler yerinde", Say("SELECT COUNT(*) FROM sys.tables") == tablo && Say("SELECT COUNT(*) FROM Musteriler") == musteri);
    }

    // ================= GT2: başkasının kayıtları =================

    static Hesap A, B;
    static int hasarB, fotoB;

    static void Kapali(string ad, Action isi)
    {
        try { isi(); Bak(ad, false, "çalıştı!"); }
        catch (UnauthorizedAccessException) { Bak(ad, true); }
        catch (Exception ex) { Bak(ad, false, Kisa(ex)); }
    }

    static void GT2_Sahiplik()
    {
        A = YeniHesap(1); B = YeniHesap(2);
        hasarB = Say("SELECT TOP 1 h.HasarId FROM Hasarlar h JOIN Policeler p ON p.PoliceId = h.PoliceId WHERE p.MusteriId = 2 AND h.Durum = N'Beklemede'");
        Sql("INSERT INTO HasarFotograflari (HasarId, DosyaYolu, Kaynak, Veri) VALUES (@0, N'Telefon\\gt2.jpg', N'Telefon', 0xFFD8FFE0000000000000000000)", hasarB);
        fotoB = Say("SELECT MAX(FotografId) FROM HasarFotograflari WHERE HasarId = @0", hasarB);
        Gir(A);
        MusteriPanelIslemleri mp = new MusteriPanelIslemleri();

        int acilan = 0, yazilan = 0, denenen = 0, once = Say("SELECT COUNT(*) FROM Hasarlar");
        foreach (DataRow r in vt.ExecuteQuery("SELECT PoliceId FROM Policeler WHERE MusteriId <> 1").Rows)
        {
            int id = (int)r[0];
            denenen++;
            try { mp.PoliceBilgisi(id); acilan++; } catch (InvalidOperationException) { }
            try { mp.HasarBildir(id, Bugun, 1000m, "Başkasının poliçesine deneme", null); yazilan++; } catch (InvalidOperationException) { }
        }
        Bak("Başkasının poliçesi (PDF kaynağı) açılmaz", denenen > 5 && acilan == 0, denenen + " poliçe denendi");
        Bak("Başkasının poliçesine hasar yazılmaz", yazilan == 0 && Say("SELECT COUNT(*) FROM Hasarlar") == once);

        HashSet<string> benim = new HashSet<string>(vt.ExecuteQuery("SELECT PoliceNo FROM Policeler WHERE MusteriId = 1").Rows.Cast<DataRow>().Select(r => (string)r[0]));
        Bak("Listelerde yalnız kendi poliçeleri", new[] { mp.Policelerim(), mp.Hasarlarim(), mp.Odemelerim() }
            .All(t => t.Rows.Count > 0 && t.Rows.Cast<DataRow>().All(r => benim.Contains((string)r["Poliçe No"]))));
        Oturum.Ac(new Kullanici(A.Id, A.Ad, "Deneme", "Musteri", 2));   // bellekteki müşteri numarası değiştirilmiş
        Bak("Oturumdaki müşteri numarasını değiştirmek işe yaramaz", new[] { mp.Policelerim(), mp.Hasarlarim(), mp.Odemelerim() }
            .All(t => t.Rows.Cast<DataRow>().All(r => benim.Contains((string)r["Poliçe No"]))) && mp.Bilgilerim().MusteriId == 1);

        Gir(A);
        HasarIslemleri hi = new HasarIslemleri();
        Kapali("Başkasının hasarı", () => hi.Getir(hasarB));
        Kapali("Başkasının fotoğraf listesi", () => hi.Fotograflar(hasarB));
        Kapali("Başkasının fotoğraf içeriği", () => hi.FotografVerisi(fotoB));
        Kapali("Başkasının fotoğraf baytları (PDF)", () => hi.FotografBaytlari(hasarB));
        Kapali("Başkasının hasar belgesi", () => hi.BelgeBilgisi(hasarB));
        Kapali("Başkasının ödemeleri", () => new OdemeIslemleri().MusteriOdemeleri(2));
        Kapali("Başkasının müşteri kaydı", () => new MusteriIslemleri().Getir(2));
        Kapali("Başkasının giriş geçmişi", () => new HesapIslemleri().GirisGecmisi(B.Id, 10));
        Kapali("Başkasının bildirimleri", () => new BildirimIslemleri().Tumu(B.Id, BildirimIslemleri.SekmeTumu));
        Kapali("Başkasının hasarına fotoğraf QR'ı", () => new QrIslemleri().Olustur(QrIslemleri.Fotograf, hasarB, TimeSpan.FromMinutes(5)));
        Kapali("Başkasının fotoğraf sayısı", () => new QrIslemleri().FotografSayisi(hasarB));
    }

    // ================= GT4: Excel formül enjeksiyonu =================

    static string ZipOku(dynamic girdi)
    {
        using (Stream s = girdi.Open()) using (StreamReader o = new StreamReader(s, Encoding.UTF8)) return o.ReadToEnd();
    }

    static void GT4_Excel()
    {
        string[] tehlikeli = { "=HYPERLINK(\"http://ornek.invalid\",\"tikla\")", "+1+1 deneme metni", "-1+1 deneme metni", "@SUM(1,1) deneme", "\t=1+1 deneme metni", "=1+1", "=cmd|'/c calc'!A0" };
        Oturum.Ac(Rol("Yonetici"));
        int police = Say("SELECT TOP 1 PoliceId FROM Policeler WHERE MusteriId = 1");
        foreach (string t in tehlikeli)
            Sql("INSERT INTO Hasarlar (PoliceId, HasarTarihi, Aciklama, TalepTutari, Durum) VALUES (@0, @1, @2, 1000, N'Beklemede')", police, Bugun, t);
        Sql("UPDATE Musteriler SET Ad = N'=1+1', Soyad = N'@SUM(1)' WHERE MusteriId = 7");

        string yol = Path.Combine(Path.GetTempPath(), "gt4_" + Ek + ".xlsx");
        try
        {
            using (DataGridView g1 = Tablo(new HasarIslemleri().Listele("", "")))
            using (DataGridView g2 = Tablo(new PoliceIslemleri().Listele("", "")))
            using (DataGridView g3 = Tablo(new MusteriIslemleri().Listele("")))
                DisariAktarma.ExcelYaz(yol, new List<AktarilacakTablo> { new AktarilacakTablo("=1+1 Hasarlar", g1), new AktarilacakTablo("Poliçeler", g2), new AktarilacakTablo("Müşteriler", g3) });

            Dictionary<string, string> dosyalar = new Dictionary<string, string>();
            Assembly zip = Assembly.Load("System.IO.Compression, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            using (FileStream f = File.OpenRead(yol))
            using (IDisposable arsiv = (IDisposable)Activator.CreateInstance(zip.GetType("System.IO.Compression.ZipArchive"), f))
                foreach (dynamic girdi in ((dynamic)arsiv).Entries)
                    if (((string)girdi.FullName).EndsWith(".xml")) dosyalar[(string)girdi.FullName] = ZipOku(girdi);

            List<string> sayfalar = dosyalar.Where(d => d.Key.StartsWith("xl/worksheets/sheet")).Select(d => d.Value).ToList();
            Bak("3 sayfa yazıldı", sayfalar.Count == 3, sayfalar.Count + "");
            int formul = sayfalar.Sum(s => Regex.Matches(s, @"<(\w+:)?f[ >/]").Count);
            Bak("Hiçbir hücrede formül yok", sayfalar.Count > 0 && formul == 0, formul + " formül");
            Bak("Kitapta dış bağlantı ya da tanımlı DDE yok", !dosyalar.Keys.Any(k => k.Contains("externalLink")));

            System.Xml.Linq.XNamespace n = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            List<string> ortak = System.Xml.Linq.XDocument.Parse(dosyalar["xl/sharedStrings.xml"]).Root.Elements(n + "si")
                .Select(si => string.Concat(si.Descendants(n + "t").Select(t => t.Value))).ToList();
            List<string> metinHucreleri = sayfalar.SelectMany(s => System.Xml.Linq.XDocument.Parse(s).Descendants(n + "c"))
                .Where(c => (string)c.Attribute("t") == "s").Select(c => ortak[int.Parse(c.Element(n + "v").Value)]).ToList();
            foreach (string t in tehlikeli.Concat(new[] { "=1+1 @SUM(1)" }))
                Bak("Metin hücresi olarak durur: " + t.Trim().Substring(0, Math.Min(12, t.Trim().Length)), metinHucreleri.Any(x => x.Trim() == t.Trim()));
        }
        finally
        {
            if (File.Exists(yol)) File.Delete(yol);
            Sql("UPDATE Musteriler SET Ad = N'Kerem', Soyad = N'Aydın' WHERE MusteriId = 7");
        }
    }

    static DataGridView Tablo(DataTable t)
    {
        DataGridView g = new DataGridView { BindingContext = new BindingContext(), AllowUserToAddRows = false, AutoGenerateColumns = true };
        g.DataSource = t;
        if (g.Rows.Count != t.Rows.Count) throw new Exception("Deneme tablosu dolmadı: " + g.Rows.Count + "/" + t.Rows.Count);
        return g;
    }

    // ================= GT6: hesap kilidi =================

    static bool Girer(string ad, string sifre)
    {
        try { return new KullaniciIslemleri().GirisYap(ad, sifre) != null; }
        catch (GirisReddedildiException) { return false; }
        finally { Oturum.Kapat(); }
    }
    static bool KilitliMi(int id) { return Say("SELECT COUNT(*) FROM Kullanicilar WHERE KullaniciId = @0 AND KilitBitis > GETDATE()", id) == 1; }

    static void GT6_Kilit()
    {
        KullaniciIslemleri ki = new KullaniciIslemleri();
        foreach (bool postayla in new[] { false, true })
        {
            Hesap h = YeniHesap(null);
            string ad = postayla ? h.Posta : h.Ad, yol = postayla ? "E-posta" : "Kullanıcı adı";
            for (int i = 0; i < 4; i++) Girer(ad, "yanlis" + i);
            Bak(yol + ": 4 hatada kilit yok", !KilitliMi(h.Id));
            Hata<GirisReddedildiException>(yol + ": 5. hatada kilit", () => ki.GirisYap(ad, "yanlis5"), "dakika sonra");
            Bak(yol + ": kilitliyken doğru şifre iki adla da girmez", KilitliMi(h.Id) && !Girer(h.Ad, h.Sifre) && !Girer(h.Posta, h.Sifre));
            Sql("UPDATE Kullanicilar SET KilitBitis = DATEADD(SECOND, -1, GETDATE()) WHERE KullaniciId = @0", h.Id);
            Bak(yol + ": süre dolunca doğru şifre girer", Girer(ad, h.Sifre));
        }

        // Aynı anda gelen denemeler sınırı aşamaz
        Hesap e = YeniHesap(null);
        Task.WaitAll(Enumerable.Range(0, 12).Select(i => Task.Factory.StartNew(() => Girer(e.Ad, "yanlis" + i), TaskCreationOptions.LongRunning)).ToArray());
        Bak("Aynı anda 12 hatalı deneme kilitler", KilitliMi(e.Id) && !Girer(e.Ad, e.Sifre));

        string yok = "yok_" + Ek;
        for (int i = 0; i < 4; i++) Girer(yok, "yanlis");
        Hata<GirisReddedildiException>("Kayıtlı olmayan ad da 5. denemede aynı yazıyı alır", () => ki.GirisYap(yok, "yanlis"), "dakika sonra");

        // Google yolu
        Kullanici k = null;
        try { k = ki.GoogleIleGiris(e.Posta); } catch (GirisReddedildiException) { }
        Bilgi("Google, şifre kilidi varken " + (k != null ? "GİRER" : "girmez") + "; kilit sonra " + (KilitliMi(e.Id) ? "sürüyor" : "KALKMIŞ"));
        Oturum.Kapat();
        Sql("UPDATE Kullanicilar SET Aktif = 0 WHERE KullaniciId = @0", e.Id);
        Hata<GirisReddedildiException>("Kapalı hesap Google ile girmez", () => ki.GoogleIleGiris(e.Posta), "kapalı");
        Hata<GirisReddedildiException>("Kapalı hesap QR yolundan girmez", () => ki.OturumuBaslat(e.Id, "GirisQr"), "kapalı");
        Bak("Kapalı hesaba sıfırlama kodu verilmez", ki.SifirlamaKoduIste(e.Posta) == null);

        // QR anahtarı
        QrIslemleri qr = new QrIslemleri();
        Hesap q = YeniHesap(null);
        string t = Gizli("QR anahtarı", qr.Olustur(QrIslemleri.Giris, null, TimeSpan.FromMinutes(2)));
        Hata<GirisReddedildiException>("Onaylanmamış QR giriş vermez", () => qr.GirisiTamamla(t), "Yeni kod");
        Sql("UPDATE QrOturumlari SET Durum = N'Onaylandi', KullaniciId = @1 WHERE Token = @0", t, q.Id);
        Bak("Onaylı QR bir kez giriş verir", qr.GirisiTamamla(t) == q.Id);
        Hata<GirisReddedildiException>("Aynı QR ikinci kez giriş vermez", () => qr.GirisiTamamla(t), "Yeni kod");
        Sql("UPDATE QrOturumlari SET Durum = N'Onaylandi', SonGecerlilik = DATEADD(SECOND, -16, GETDATE()) WHERE Token = @0", t);
        Hata<GirisReddedildiException>("Süresi geçmiş onay giriş vermez", () => qr.GirisiTamamla(t), "Yeni kod");
    }

    static string Yanlis(string kod) { return kod == "111111" ? "222222" : "111111"; }
    static void BeklemeyiGec(int id) { Sql("UPDATE DogrulamaKodlari SET OlusturmaTarihi = DATEADD(SECOND, -61, OlusturmaTarihi) WHERE KullaniciId = @0", id); }

    static void GT6_Kodlar()
    {
        KullaniciIslemleri ki = new KullaniciIslemleri();
        Hesap h = YeniHesap(null);
        string yeni = Gizli("şifre", "Yn" + Ek + "Parola8");
        string kod = Gizli("kod", ki.SifirlamaKoduIste(h.Posta));
        // İki yol aynı sayacı kullanmalı: 3 denetleme + 2 sıfırlama denemesi
        for (int i = 0; i < 3; i++) ki.SifirlamaKoduDogru(h.Posta, Yanlis(kod));
        for (int i = 0; i < 2; i++) ki.SifreSifirla(h.Posta, Yanlis(kod), yeni);
        Bak("Sıfırlama: 5 hatadan sonra doğru kod da geçmez", !ki.SifirlamaKoduDogru(h.Posta, kod) && !ki.SifreSifirla(h.Posta, kod, yeni) && Girer(h.Ad, h.Sifre));
        BeklemeyiGec(h.Id);
        kod = Gizli("kod", ki.SifirlamaKoduIste(h.Posta));
        Sql("UPDATE DogrulamaKodlari SET SonGecerlilik = DATEADD(SECOND, -1, GETDATE()) WHERE KullaniciId = @0", h.Id);
        Bak("Sıfırlama: süresi dolan kod geçmez", !ki.SifreSifirla(h.Posta, kod, yeni));
        Hesap diger = YeniHesap(null);
        BeklemeyiGec(h.Id);
        kod = Gizli("kod", ki.SifirlamaKoduIste(h.Posta));
        Bak("Sıfırlama: bir hesabın kodu başka hesapta geçmez", !ki.SifreSifirla(diger.Posta, kod, yeni) && Girer(diger.Ad, diger.Sifre));

        // Toplam sınır: her 60 saniyede yeni kod ve 5 yeni hak alınabiliyor mu?
        int tur = 0;
        for (; tur < 4; tur++)
        {
            BeklemeyiGec(h.Id);
            string k = ki.SifirlamaKoduIste(h.Posta);
            if (k == null) break;
            Gizli("kod", k);
            for (int i = 0; i < 5; i++) ki.SifirlamaKoduDogru(h.Posta, Yanlis(k));
        }
        Bak("Art arda istenen sıfırlama kodları bir yerde durdurulur (günlük/toplam sınır)", tur < 4, tur + " tur, " + tur * 5 + " hatalı deneme engelsiz");
    }

    // ================= GT1: yetki =================

    /// <summary>Hiç çağrılmayan sınıflar ve gerekçeleri. Data'ya eklenen yeni bir sınıf burada ya da Denetlenen'de olmalıdır.</summary>
    static readonly Dictionary<string, string> MuafSinif = new Dictionary<string, string>
    {
        { "VeriTabani", "sorgu altyapısı" }, { "IslemBaglami", "sorgu altyapısı" }, { "LogYazici", "log altyapısı; giriş öncesi de yazar" },
        { "GoogleGiris", "giriş yolu; çağrılırsa tarayıcı açar" }, { "MobilBaglanti", "sunucu süreci; çağrılırsa ağa açılır" },
        { "EpostaGonderici", "giriş öncesi kod gönderir" }, { "BluetoothYakinlik", "giriş yolu; donanım" }, { "EslesmisCihaz", "veri sınıfı" },
        { "DogrulamaIslemleri", "giriş öncesi e-posta kodu" }, { "KayitIslemleri", "kayıt ol, giriş öncesi" },
        { "TcSifreleme", "şifreleme; telefon sunucusuyla ortak dosya olduğu için Oturum'u tanımaz" }, { "TcIslemleri", "açılışta girişten önce çalışır" },
        { "KullaniciBilgisi", "veri sınıfı" }, { "MusteriProfil", "veri sınıfı" }, { "Bildirim", "veri sınıfı" }, { "IslemKaydiSuzgeci", "veri sınıfı" }, { "EksikBilgi", "veri sınıfı" },
        { "IHasarAnalizci", "arayüz" }, { "HasarAnalizIstegi", "veri sınıfı" }, { "GeminiAnalizci", "ağ istemcisi; yetkiyi YzIslemleri denetler" },
        { "GeminiAnahtari", "gerçek anahtar dosyasına dokunabilir; koda bakılarak ayrıca denetlenir" }
    };

    /// <summary>Çağrılan sınıflar ve reddedilmesi gereken roller ("-": oturum yok).</summary>
    static readonly Dictionary<string, string> Denetlenen = new Dictionary<string, string>
    {
        { "MusteriIslemleri", "- Musteri" }, { "PoliceIslemleri", "- Musteri" }, { "HasarIslemleri", "- Musteri" }, { "OdemeIslemleri", "- Musteri" },
        { "RaporIslemleri", "- Musteri" }, { "TarifeIslemleri", "- Musteri Acente HasarUzmani" }, { "QrIslemleri", "- Musteri" }, { "YzIslemleri", "- Musteri Acente" },
        { "KullaniciYonetimi", "- Musteri Acente HasarUzmani" }, { "IslemKayitlari", "- Musteri Acente HasarUzmani" }, { "YedekIslemleri", "- Musteri Acente HasarUzmani" },
        { "MusteriPanelIslemleri", "- Acente HasarUzmani Yonetici" },
        // Kişisel işlemler: başkasının numarasıyla herkes reddedilmeli
        { "HesapIslemleri", "- Musteri Acente HasarUzmani Yonetici" }, { "BildirimIslemleri", "- Musteri Acente HasarUzmani Yonetici" },
        { "KullaniciIslemleri", "- Musteri Acente HasarUzmani" }
    };

    /// <summary>Bilerek herkese açık metotlar: kim için, neden.</summary>
    static readonly Dictionary<string, string> MuafMetot = new Dictionary<string, string>
    {
        { "KullaniciIslemleri.GirisYap", "giriş" }, { "KullaniciIslemleri.GoogleIleGiris", "giriş" }, { "KullaniciIslemleri.OturumuBaslat", "girişin son adımı" },
        { "KullaniciIslemleri.CikisYap", "çıkış" }, { "KullaniciIslemleri.SifirlamaKoduIste", "şifremi unuttum" }, { "KullaniciIslemleri.SifirlamaKoduDogru", "şifremi unuttum" },
        { "KullaniciIslemleri.SifreSifirla", "şifremi unuttum; kod ister" }, { "KullaniciIslemleri.BagliTelefon", "QR girişinde oturumdan önce okunur" },
        { "KullaniciIslemleri.BluetoothKontrolLogla", "QR girişinde oturumdan önce yazılır" },
        { "KullaniciIslemleri.EkranKilidiLogla", "yalnız oturumdaki kişi için yazar, oturum yoksa bir şey yapmaz" },
        { "KullaniciIslemleri.EkranKilidiniAc", "yalnız oturumdaki kişinin şifresini denetler; oturum yoksa GirisReddedildiException" },
        { "KullaniciIslemleri.SifreOzeti", "yalnız hesap" }, { "KullaniciIslemleri.SifreDogru", "yalnız hesap" }, { "KullaniciIslemleri.Sha256", "yalnız hesap" },
        { "HesapIslemleri.SifreKurali", "yalnız hesap; kayıt ekranı da kullanır" },
        { "KullaniciYonetimi.RolAdi", "yalnız yazı" }, { "KullaniciYonetimi.Denetle", "yalnız biçim denetimi" }, { "KullaniciYonetimi.BilgiDenetle", "yalnız biçim denetimi" },
        { "PoliceIslemleri.SuresiDolanlariIsle", "açılışta girişten önce; tarihten başka girdi almaz" },
        { "TarifeIslemleri.Hepsi", "prim hesabı; kişisel veri yok" }, { "TarifeIslemleri.Listele", "tarife okuma; kişisel veri yok" },
        { "TarifeIslemleri.SigortaTurleri", "tür adları" }, { "TarifeIslemleri.DegerOku", "yalnız hesap" }, { "TarifeIslemleri.AralikAciklamasi", "yalnız yazı" },
        { "RaporIslemleri.Oran", "yalnız hesap" }, { "MusteriPanelIslemleri.FotografHatasi", "kişinin kendi seçtiği dosya" },
        { "BildirimIslemleri.Ekle", "giriş öncesi şifre sıfırlama da bildirim yazar" },
        { "QrIslemleri.Durum", "giriş ekranı; anahtarı bilen sorar" }, { "QrIslemleri.GirisiTamamla", "giriş; onaylı anahtar ister" },
        { "QrIslemleri.Iptal", "giriş ekranı; anahtarı bilen iptal eder" }, { "QrIslemleri.EslesmeKodu", "yalnız hesap" },
        { "YzIslemleri.KisiselBilgiGizle", "yalnız metin" }, { "YzIslemleri.FotografHazirla", "yalnız resim" }
    };

    /// <summary>Yalnız acentenin ya da yalnız uzmanın yapabildiği işlerde reddedilecek ek rol.</summary>
    static readonly Dictionary<string, string> EkYasak = new Dictionary<string, string>
    {
        { "PoliceIslemleri.Ekle", "HasarUzmani" }, { "PoliceIslemleri.Guncelle", "HasarUzmani" }, { "PoliceIslemleri.IptalEt", "HasarUzmani" }, { "PoliceIslemleri.Sil", "HasarUzmani" },
        { "MusteriIslemleri.Ekle", "HasarUzmani" }, { "MusteriIslemleri.Guncelle", "HasarUzmani" }, { "MusteriIslemleri.Sil", "HasarUzmani" },
        { "HasarIslemleri.Ekle", "HasarUzmani" }, { "HasarIslemleri.KararKaydet", "Acente" },
        { "OdemeIslemleri.OdemeAl", "HasarUzmani" }, { "OdemeIslemleri.PlanOlustur", "HasarUzmani" }
    };

    static Police ornekPolice; static Hasar ornekHasar; static Musteri ornekMusteri; static Hesap kurban;

    static object Deger(ParameterInfo p)
    {
        Type t = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
        t = Nullable.GetUnderlyingType(t) ?? t;
        string ad = (p.Name ?? "").ToLowerInvariant();
        if (t == typeof(int)) return ad == "kullaniciid" ? kurban.Id : 999999;
        if (t == typeof(string)) return ad == "amac" ? QrIslemleri.Fotograf : ad == "eposta" ? "saldirgan@ornek.com" : ad == "sekme" ? BildirimIslemleri.SekmeTumu : ad.Contains("sifre") ? "Deneme123" : "deneme";
        if (t == typeof(bool)) return true;
        if (t == typeof(decimal)) return 1m;
        if (t == typeof(DateTime)) return Bugun;
        if (t == typeof(TimeSpan)) return TimeSpan.FromMinutes(1);
        if (t == typeof(Police)) return ornekPolice;
        if (t == typeof(Hasar)) return ornekHasar;
        if (t == typeof(Musteri)) return ornekMusteri;
        if (t == typeof(Kullanici)) return new Kullanici(kurban.Id, "kurban", "Kurban", "Acente");
        if (t == typeof(IslemKaydiSuzgeci)) return new IslemKaydiSuzgeci();
        return t.IsValueType ? Activator.CreateInstance(t) : null;
    }

    /// <summary>Metodu çağırır; yetki hatasıyla reddedildiyse null, yoksa ne olduğu.</summary>
    static string Cagir(object nesne, MethodInfo m, string rol)
    {
        if (rol == "-") Oturum.Kapat(); else Oturum.Ac(Rol(rol));
        try
        {
            object sonuc = m.Invoke(m.IsStatic ? null : nesne, m.GetParameters().Select(Deger).ToArray());
            Task gorev = sonuc as Task;
            if (gorev != null) gorev.GetAwaiter().GetResult();
            return "çalıştı";
        }
        catch (TargetInvocationException ex) { return ex.InnerException is UnauthorizedAccessException ? null : ex.InnerException.GetType().Name; }
        catch (UnauthorizedAccessException) { return null; }
        catch (Exception ex) { return ex.GetType().Name; }
    }

    static void GT1_Yetki()
    {
        kurban = YeniHesap(null);
        Oturum.Ac(Rol("Yonetici"));
        ornekPolice = new PoliceIslemleri().Getir(1); ornekMusteri = new MusteriIslemleri().Getir(1);
        ornekPolice.PoliceId = 999999; ornekMusteri.MusteriId = 999999;
        ornekHasar = new Hasar(ornekPolice, new Prim(1000m), "Yetki denemesi hasarı"); ornekHasar.Reddet("deneme");

        Type[] siniflar = typeof(VeriTabani).Assembly.GetTypes()
            .Where(t => t.IsPublic && t.Namespace == "SigortaPoliceYonetimi.Data" && !typeof(Exception).IsAssignableFrom(t)).OrderBy(t => t.Name).ToArray();
        string[] tanimsiz = siniflar.Select(t => t.Name).Where(a => !MuafSinif.ContainsKey(a) && !Denetlenen.ContainsKey(a)).ToArray();
        Bak("Data'daki her sınıf bu testte tanımlı", tanimsiz.Length == 0, string.Join(", ", tanimsiz));

        int metot = 0, cagri = 0;
        HashSet<string> gorulen = new HashSet<string>();
        foreach (Type t in siniflar.Where(x => Denetlenen.ContainsKey(x.Name)))
        {
            object nesne = t.IsAbstract ? null : Activator.CreateInstance(t);
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (m.IsSpecialName || m.GetBaseDefinition().DeclaringType == typeof(object)) continue;
                string ad = t.Name + "." + m.Name, ek;
                gorulen.Add(ad);
                if (MuafMetot.ContainsKey(ad)) continue;
                List<string> roller = Denetlenen[t.Name].Split(' ').ToList();
                if (EkYasak.TryGetValue(ad, out ek)) roller.Add(ek);
                // Kişisel sınıfta numara almayan metot oturumdaki kişinin kendisi içindir: yalnız oturumsuz reddedilir
                bool kisisel = t.Name == "HesapIslemleri" || t.Name == "BildirimIslemleri" || t.Name == "KullaniciIslemleri";
                if (kisisel && !m.GetParameters().Any(p => p.Name == "kullaniciId" || p.ParameterType == typeof(Kullanici))) roller = new List<string> { "-" };
                metot++;
                List<string> acik = new List<string>();
                foreach (string rol in roller)
                {
                    string s = Cagir(nesne, m, rol);
                    cagri++;
                    if (s != null) acik.Add((rol == "-" ? "oturumsuz" : rol) + ": " + s);
                }
                if (acik.Count > 0) Bak(ad + "(" + string.Join(", ", m.GetParameters().Select(p => p.Name)) + ") korunur", false, string.Join("; ", acik));
                else gecti++;
            }
        }
        Oturum.Kapat();
        Bilgi(metot + " metot, " + cagri + " çağrı denendi; " + MuafMetot.Count + " metot gerekçeyle açık");
        string[] eski = MuafMetot.Keys.Concat(EkYasak.Keys).Where(a => !gorulen.Contains(a)).ToArray();
        Bak("İzin listesinde artık olmayan metot yok", eski.Length == 0, string.Join(", ", eski));

        // Gerçek anahtar dosyasına dokunmamak için çağrılmaz; yetki denetiminin ilk iş olduğu derlenmiş koddan okunur
        Type gemini = siniflar.FirstOrDefault(t => t.Name == "GeminiAnahtari");
        if (gemini != null)
            foreach (MethodInfo m in gemini.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Where(x => !x.IsSpecialName))
                Bak("GeminiAnahtari." + m.Name + " önce yetki ister (koda bakıldı)", IlkIsYetki(m));
    }

    /// <summary>Metodun ilk çağrısı Oturum.YetkiIste mi? (Boş rol dizisi için eklenen Array.Empty sayılmaz.)</summary>
    static bool IlkIsYetki(MethodInfo m)
    {
        byte[] il = m.GetMethodBody().GetILAsByteArray();
        for (int i = 0; i + 4 < il.Length; i++)
        {
            if (il[i] != 0x28 && il[i] != 0x6F && il[i] != 0x73) continue;
            MethodBase hedef;
            try { hedef = m.Module.ResolveMethod(BitConverter.ToInt32(il, i + 1)); } catch (ArgumentException) { continue; }
            if (hedef.DeclaringType == typeof(Array)) continue;
            return hedef.DeclaringType == typeof(Oturum) && hedef.Name == "YetkiIste";
        }
        return false;
    }

    /// <summary>Bir müşteri, kendi Google adresini başkasının hesabına bağlayıp o hesaba girebiliyor mu?</summary>
    static void GT1_HesapEleGecirme()
    {
        KullaniciIslemleri ki = new KullaniciIslemleri();
        Hesap saldirgan = YeniHesap(null);
        string posta = "ele_" + Ek + "@ornek.com";
        Gir(saldirgan);
        try { ki.GoogleHesabiBagla(1, posta); } catch (UnauthorizedAccessException) { }
        Oturum.Kapat();
        Kullanici k = ki.GoogleIleGiris(posta);
        Bak("Müşteri, personel hesabına kendi Google adresini bağlayıp giremez", k == null, k == null ? "" : "açılan oturum: " + k.RolAdi);
        Oturum.Kapat();
        if (k != null) Sql("UPDATE Kullanicilar SET Eposta = NULL WHERE KullaniciId = 1");
        Gir(saldirgan);
        try { TcSifreleme.YedekOlustur("dogru-parola"); Bilgi("TcSifreleme.YedekOlustur müşteri oturumunda da çalışır (denetim yalnız ekranda)"); }
        catch (UnauthorizedAccessException) { }
        Oturum.Kapat();
    }

    // ================= GT7: hata mesajları ve izler =================

    static void GT7_HataMesajlari()
    {
        SqlConnectionStringBuilder c = new SqlConnectionStringBuilder(vt.BaglantiDizesi);
        c.InitialCatalog = "OlmayanDB_" + Ek;
        List<Exception> hatalar = new List<Exception>();
        try { new VeriTabani(c.ConnectionString).ExecuteScalar("SELECT 1"); } catch (SqlException ex) { hatalar.Add(ex); }
        try { vt.ExecuteScalar("SELECT GizliSutun FROM GizliTablo"); } catch (SqlException ex) { hatalar.Add(ex); }
        try { Sql("INSERT INTO Kullanicilar (KullaniciAdi, SifreHash, Ad, Soyad, Rol) VALUES (N'acente', '-', N'A', N'B', N'Acente')"); } catch (SqlException ex) { hatalar.Add(ex); }
        string[] parcalar = { c.InitialCatalog, Environment.UserName, "GizliTablo", "UQ_", "dbo.", "SQLEXPRESS" };
        MethodInfo metin = typeof(DisariAktarma).Assembly.GetType("SigortaPoliceYonetimi.Forms.PencereDuzeni").GetMethod("HataMetni");   // formların ortak hata yazısı
        foreach (string s in hatalar.Select(ex => (string)metin.Invoke(null, new object[] { ex })).ToArray())
            Bak("Ekrandaki hata metni veritabanı ayrıntısı vermez", !parcalar.Any(p => s.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0),
                "içinde: " + string.Join(", ", parcalar.Where(p => s.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0).Select(p => p == Environment.UserName ? "Windows kullanıcı adı" : p == c.InitialCatalog ? "veritabanı adı" : p)));
        Bak("Üç hata da denendi", hatalar.Count == 3);
    }

    static void GT7_Izler(Dictionary<string, long> logBoyu)
    {
        List<KeyValuePair<string, Regex>> ara = Gizliler.Where(g => !string.IsNullOrEmpty(g.Value))
            .Select(g => new KeyValuePair<string, Regex>(g.Key, new Regex(g.Key == "kod" ? "(?<!\\d)" + g.Value + "(?!\\d)" : Regex.Escape(g.Value)))).ToList();
        Bilgi("aranan: " + string.Join(", ", ara.GroupBy(g => g.Key).Select(g => g.Count() + " " + g.Key)));

        // Loglar ve DogrulamaKodlari dahil bütün tabloların bütün yazı sütunları
        List<string> bulunan = new List<string>();
        int hucre = 0, log = 0;
        foreach (DataRow s in vt.ExecuteQuery(@"SELECT c.TABLE_NAME t, c.COLUMN_NAME s FROM INFORMATION_SCHEMA.COLUMNS c
            JOIN INFORMATION_SCHEMA.TABLES x ON x.TABLE_NAME = c.TABLE_NAME AND x.TABLE_TYPE = 'BASE TABLE' WHERE c.DATA_TYPE LIKE '%char%'").Rows)
            foreach (DataRow r in vt.ExecuteQuery("SELECT [" + s["s"] + "] FROM [" + s["t"] + "] WHERE [" + s["s"] + "] IS NOT NULL").Rows)
            {
                hucre++;
                if ((string)s["t"] == "Loglar") log++;
                foreach (KeyValuePair<string, Regex> g in ara)
                    if (!(g.Key == "QR anahtarı" && (string)s["t"] == "QrOturumlari") && g.Value.IsMatch(r[0].ToString())) bulunan.Add(s["t"] + "." + s["s"] + ": " + g.Key);
            }
        Bak("Hiçbir tabloda açık TC, şifre, kod ya da QR anahtarı yok", log > 50 && bulunan.Count == 0, bulunan.Count == 0 ? hucre + " hücre, " + log + " tanesi Loglar" : string.Join(", ", bulunan.Distinct()));
        Bak("Kodlar yalnız özet olarak saklanır", Say("SELECT COUNT(*) FROM DogrulamaKodlari WHERE KodHash NOT LIKE 'pbkdf2$%'") == 0 && Say("SELECT COUNT(*) FROM DogrulamaKodlari") > 5);

        // Dosyanın tamamında (bu denemeden önce yazılanlar dahil) kurala uyan TC numarası; değer ya da satır ekrana yazılmaz
        string hataLog = Path.Combine(LogKlasoru, "hata_log.txt");
        if (File.Exists(hataLog))
            using (FileStream f = new FileStream(hataLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader o = new StreamReader(f, Encoding.UTF8))
            {
                string metin = o.ReadToEnd();
                int tc = Regex.Matches(metin, "(?<!\\d)[1-9]\\d{10}(?!\\d)").Cast<Match>().Count(m => Musteri.TcGecerliMi(m.Value));
                Bak("hata_log.txt'nin tamamında TC numarası yok", tc == 0, metin.Length + " karakter, " + tc + " eşleşme");
            }

        foreach (KeyValuePair<string, long> d in logBoyu)
        {
            string metin = "";
            if (File.Exists(d.Key))
                using (FileStream f = new FileStream(d.Key, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    f.Seek(Math.Min(d.Value, f.Length), SeekOrigin.Begin);
                    using (StreamReader o = new StreamReader(f, Encoding.UTF8)) metin = o.ReadToEnd();
                }
            string[] tur = ara.Where(g => g.Value.IsMatch(metin)).Select(g => g.Key).Distinct().ToArray();
            Bak(Path.GetFileName(d.Key) + "'ye bu denemede gizli değer yazılmadı", tur.Length == 0, tur.Length == 0 ? metin.Length + " yeni karakter" : string.Join(", ", tur));
        }
    }
}
