// Yapay zeka ön analizi testleri. Gerçek Gemini'ye HİÇ bağlanmaz; yanıtlar sahtedir. Yalnız SigortaDB_TestD.
//   test_yz.exe → kurallar ;  test_yz.exe resim KLASÖR → pencereleri göstermeden resme çizer
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using SigortaPoliceYonetimi.Data;
using SigortaPoliceYonetimi.Forms;
using SigortaPoliceYonetimi.Models;

static class YzTesti
{
    static int gecti, kaldi;
    static VeriTabani vt;
    const string Anahtar = "TEST-anahtari-gercek-degil-0123456789";

    static void Bak(string ad, bool tamam, string ayrinti = "")
    {
        if (tamam) gecti++; else kaldi++;
        Console.WriteLine((tamam ? "geçti  " : "KALDI  ") + ad + (tamam ? "" : "  → " + ayrinti));
    }

    static T Hata<T>(string ad, Action is_, string icersin = "") where T : Exception
    {
        try { is_(); Bak(ad, false, "hata vermedi"); }
        catch (T ex) { Bak(ad, ex.Message.IndexOf(icersin, StringComparison.OrdinalIgnoreCase) >= 0, ex.Message); return ex; }
        catch (Exception ex) { Bak(ad, false, ex.GetType().Name + ": " + ex.Message); }
        return null;
    }

    /// <summary>İnternete çıkmayan bağlantı: isteği saklar, verilen yanıtı döndürür.</summary>
    class SahteBaglanti : HttpMessageHandler
    {
        public string Govde, Adres, Baslik; public int Kod = 200; public string Yanit = ""; public Exception Firlat; public int Sayi; public Queue<int> Kodlar = new Queue<int>(); public List<string> Modeller = new List<string>();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m, CancellationToken c)
        {
            Sayi++;
            Adres = m.RequestUri.ToString(); Govde = await m.Content.ReadAsStringAsync(); Baslik = string.Join(",", m.Headers.GetValues("x-goog-api-key"));
            Modeller.Add(m.RequestUri.Segments.Last().Split(':')[0]);
            if (Firlat != null) throw Firlat;
            if (Kodlar.Count > 0) { int k = Kodlar.Dequeue(); if (k == 0) await Task.Delay(Timeout.Infinite, c); if (k != 200) return new HttpResponseMessage((HttpStatusCode)k) { Content = new StringContent("{}") }; }
            return new HttpResponseMessage((HttpStatusCode)Kod) { Content = new StringContent(Yanit) };
        }
    }

    class SahteAnalizci : IHasarAnalizci
    {
        public HasarAnalizIstegi Istek; public HasarAnalizi Sonuc; public Action Arada;
        public string Ad { get { return "Sahte"; } }
        public bool DisariGonderir { get { return false; } }
        public Task<HasarAnalizi> AnalizEtAsync(HasarAnalizIstegi i, CancellationToken c) { Istek = i; if (Arada != null) Arada(); return Task.FromResult(Sonuc); }
    }

    static string Zarf(string ic, string bitis = "STOP")
    {
        return "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"düşünce\",\"thought\":true},{\"text\":" + new JavaScriptSerializer().Serialize(ic) + "}],\"role\":\"model\"},\"finishReason\":\"" + bitis + "\"}]}";
    }

    static string Ic(string gorunuyor, string tur, string siddet, string tutar, string ozet, string uyari)
    {
        return "{\"hasarGorunuyor\":" + gorunuyor + ",\"hasarTuru\":\"" + tur + "\",\"siddet\":\"" + siddet + "\",\"tahminiTutarTL\":" + tutar + ",\"ozet\":\"" + ozet + "\",\"uyari\":\"" + uyari + "\"}";
    }

    static byte[] Foto(int gen, int boy, bool exif)
    {
        using (Bitmap b = new Bitmap(gen, boy))
        using (Graphics g = Graphics.FromImage(b))
        using (MemoryStream m = new MemoryStream())
        {
            g.Clear(Color.SteelBlue); g.FillRectangle(Brushes.DarkRed, 0, 0, gen / 4, boy / 4);
            b.Save(m, ImageFormat.Jpeg);
            byte[] v = m.ToArray();
            if (!exif) return v;
            // Elle EXIF: yön = 6 ve "GPSGIZLI" yazısı (0x010E açıklama alanı)
            byte[] yazi = System.Text.Encoding.ASCII.GetBytes("GPSGIZLI41.01,28.97\0");
            List<byte> t = new List<byte>(new byte[] { 0x49, 0x49, 0x2A, 0, 8, 0, 0, 0, 2, 0 });
            t.AddRange(new byte[] { 0x0E, 0x01, 2, 0, (byte)yazi.Length, 0, 0, 0, 38, 0, 0, 0 });
            t.AddRange(new byte[] { 0x12, 0x01, 3, 0, 1, 0, 0, 0, 6, 0, 0, 0 });
            t.AddRange(new byte[] { 0, 0, 0, 0 }); t.AddRange(yazi);
            List<byte> blok = new List<byte>(System.Text.Encoding.ASCII.GetBytes("Exif\0\0")); blok.AddRange(t);
            int n = blok.Count + 2;
            List<byte> s = new List<byte>(new byte[] { 0xFF, 0xD8, 0xFF, 0xE1, (byte)(n >> 8), (byte)n }); s.AddRange(blok); s.AddRange(v.Skip(2));
            return s.ToArray();
        }
    }

    static HasarAnalizi Calistir(YzIslemleri y, int id) { return Task.Run(() => y.AnalizEtAsync(id, CancellationToken.None)).GetAwaiter().GetResult(); }
    static HasarAnalizi Gemini(SahteBaglanti b) { HasarAnalizIstegi i = new HasarAnalizIstegi("Kasko", "tampon", new[] { new byte[] { 1, 2, 3 } }); return Task.Run(() => new GeminiAnalizci(b, () => Anahtar, 1, 300).AnalizEtAsync(i, CancellationToken.None)).GetAwaiter().GetResult(); }
    static object Tek(string sql) { return vt.ExecuteScalar(sql); }
    static bool Var(byte[] v, string s) { return System.Text.Encoding.GetEncoding(28591).GetString(v).Contains(s); }

    static int YeniHasar(string aciklama, params byte[][] fotolar)
    {
        int id = Convert.ToInt32(vt.ExecuteScalar("INSERT INTO Hasarlar(PoliceId,HasarTarihi,Aciklama,TalepTutari) OUTPUT inserted.HasarId VALUES(1,GETDATE(),@a,5000)", VeriTabani.Parametre("@a", aciklama)));
        foreach (byte[] f in fotolar)
        {
            vt.ExecuteNonQuery("INSERT INTO HasarFotograflari(HasarId,DosyaYolu,Kaynak,Veri) VALUES(@h,N'test.jpg',N'Masaustu',@v)", VeriTabani.Parametre("@h", id), VeriTabani.Parametre("@v", f));
            Thread.Sleep(5);
        }
        return id;
    }

    [STAThread]
    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        vt = new VeriTabani();
        if (!vt.BaglantiDizesi.Contains("SigortaDB_TestD")) { Console.WriteLine("Yalnız SigortaDB_TestD"); return 2; }
        Tarife.Yukleyici = () => new TarifeIslemleri().Hepsi(); TcIslemleri.Hazirla();
        if (a.Length == 2 && a[0] == "resim") { Resim(a[1]); return 0; }
        try { Model(); Gizlilik(); Servis(); Islem(); AnahtarDosyasi(); }
        catch (Exception ex) { Bak("beklenmeyen hata", false, ex.ToString()); }
        Console.WriteLine("\nÖZET: " + gecti + " geçti, " + kaldi + " kaldı");
        return kaldi == 0 ? 0 : 1;
    }

    static void Model()
    {
        Hata<ArgumentException>("geçersiz şiddet reddedilir", () => new HasarAnalizi("Tampon", "Çok ağır", 1, "", ""), "şiddet");
        Hata<ArgumentException>("tür boş olamaz", () => new HasarAnalizi(" ", "Orta", 1, "", ""), "tür");
        HasarAnalizi h = new HasarAnalizi(new string('x', 200), "Orta", 12345.6m, new string('o', 900), "satır\r\n1\0son");
        Bak("uzun metin kırpılır, denetim karakteri temizlenir", h.HasarTuru.Length == 50 && h.Ozet.Length == 500 && h.Uyari == "satır 1 son", h.Uyari);
        Bak("eksi ve aşırı tutar yok sayılır", new HasarAnalizi("a", "Orta", -5, "", "").TahminiTutar == null && new HasarAnalizi("a", "Orta", 9999999999m, "", "").TahminiTutar == null && new HasarAnalizi("a", "Orta", 0, "", "").TahminiTutar == null);
    }

    static void Gizlilik()
    {
        string g = YzIslemleri.KisiselBilgiGizle("34 ABC 123 plakalı, 06xyz45 ile. Tel 0532 111 22 33, 0532.111.22.33, +90 (532) 111-22-33. TC 12345678950, ali@ornek.com, KSK-2026-0001, TR12 0001 0002 0003 0004 0005 06");
        Bak("plaka, telefon, TC, e-posta, poliçe no, IBAN gizlenir", !g.Any(char.IsDigit) && !g.Contains("@"), g);
        string d = "15.12.2026 günü 3 araç, 25.000 TL, 2020 model; arka tampon";
        Bak("tarih, tutar ve model yılı kalır", YzIslemleri.KisiselBilgiGizle(d) == d, YzIslemleri.KisiselBilgiGizle(d));
        byte[] ham = Foto(2000, 1000, true), temiz = YzIslemleri.FotografHazirla(ham);
        Bak("deneme fotoğrafında ek bilgi var", Var(ham, "GPSGIZLI"));
        using (Image i = Image.FromStream(new MemoryStream(temiz)))
            Bak("küçültülür, yönü düzelir, ek bilgi silinir", i.Height == 1280 && i.Width == 640 && i.PropertyIdList.All(p => p != 0x010E && p != 0x0112) && !Var(temiz, "GPSGIZLI") && !Var(temiz, "Exif"), i.Width + "x" + i.Height);
        Bak("bozuk dosya null", YzIslemleri.FotografHazirla(new byte[] { 1, 2, 3 }) == null && YzIslemleri.FotografHazirla(new byte[0]) == null);
    }

    static void Servis()
    {
        SahteBaglanti b = new SahteBaglanti { Yanit = Zarf(Ic("true", "Ön tampon", "Agir", "45000", "Tampon kırık.", "")) };
        HasarAnalizi h = Gemini(b);
        Bak("yanıt okunur, düşünce bölümü atlanır", h.HasarGorunuyor && h.HasarTuru == "Ön tampon" && h.Siddet == "Agir" && h.TahminiTutar == 45000 && h.Uyari == null);
        Bak("anahtar başlıkta, adreste ve gövdede yok", b.Baslik == Anahtar && !b.Adres.Contains(Anahtar) && !b.Govde.Contains(Anahtar) && b.Adres.StartsWith("https://generativelanguage.googleapis.com/"), b.Adres);
        Dictionary<string, object> istek = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(b.Govde);
        Bak("istek geçerli JSON; görev, fotoğraf ve şema var", istek.ContainsKey("systemInstruction") && istek.ContainsKey("generationConfig") && b.Govde.Contains("AQID") && b.Govde.Contains("\"Agir\""));
        b.Yanit = Zarf(Ic("false", "", "Hafif", "0", "Boş yol.", ""));
        h = Gemini(b); Bak("hasar yoksa tür ve şiddet boş, uyarı var", !h.HasarGorunuyor && h.Siddet == null && h.Uyari != null);
        b.Yanit = Zarf(Ic("true", "Cam", "Orta", "0", "x", "Fotoğraf açıklamayla uyuşmuyor"));
        h = Gemini(b); Bak("tutar 0 ise tahmin yok, uyarı gelir", h.TahminiTutar == null && h.Uyari.Contains("uyuşmuyor"));
        foreach (string y in new[] { "", "<html>", "[]", "{}", "null", Zarf("bu json değil"), Zarf(Ic("true", "Cam", "Felaket", "1", "", "")), Zarf(Ic("true", "", "Orta", "1", "", "")), Zarf("{}", "MAX_TOKENS") })
        {
            b.Yanit = y;
            Hata<AnalizException>("bozuk yanıt sade hata: " + (y.Length > 18 ? y.Substring(0, 18) : y), () => { HasarAnalizi z = Gemini(b); if (z.HasarGorunuyor) throw new Exception("kabul edildi"); });
        }
        b.Yanit = "{\"promptFeedback\":{\"blockReason\":\"SAFETY\"}}"; Hata<AnalizException>("engellenen istek", () => Gemini(b), "kabul etmedi");
        b.Yanit = Zarf("{}", "SAFETY"); Hata<AnalizException>("engellenen yanıt", () => Gemini(b), "kabul etmedi");
        object[][] kodlar = { new object[] { 400, "{\"error\":{\"details\":[{\"reason\":\"API_KEY_INVALID\"}]}}", "anahtarı geçersiz", true }, new object[] { 403, "gizli-ic-bilgi", "anahtarı geçersiz", true },
            new object[] { 400, "{\"error\":{\"status\":\"FAILED_PRECONDITION\"}}", "ücretsiz", true }, new object[] { 429, "gizli-ic-bilgi", "sınırı doldu", false }, new object[] { 404, "x", "modeli bulunamadı", true },
            new object[] { 503, "gizli-ic-bilgi", "yoğun", false }, new object[] { 302, "x", "kabul etmedi", false }, new object[] { 400, "gizli-ic-bilgi", "kabul etmedi", false } };
        foreach (object[] k in kodlar)
        {
            b.Kod = (int)k[0]; b.Yanit = (string)k[1];
            AnalizException ex = Hata<AnalizException>("hata kodu " + k[0] + " → " + k[2], () => Gemini(b), (string)k[2]);
            Bak("  iç bilgi ve anahtar sızmaz", ex != null && ex.AnahtarSorunu == (bool)k[3] && !ex.ToString().Contains("gizli-ic-bilgi") && !ex.ToString().Contains(Anahtar));
        }
        const string asil = "gemini-3.8-flash", yedek = "gemini-3.5-flash-lite";
        Action<string, int[], string[]> sira = (ad, gelen, beklenen) =>
        {
            SahteBaglanti s = new SahteBaglanti { Yanit = Zarf(Ic("true", "Cam", "Orta", "1", "x", "")), Kodlar = new Queue<int>(gelen) };
            string sonuc; try { sonuc = Gemini(s).HasarTuru; } catch (AnalizException ex) { sonuc = ex.Message; }
            Bak(ad, sonuc == "Cam" && s.Modeller.SequenceEqual(beklenen), sonuc + " / " + string.Join(",", s.Modeller));
        };
        sira("yoğunsa aynı model yeniden denenir", new[] { 503, 200 }, new[] { asil, asil });
        sira("yoğunluk sürerse yedek modele geçilir", new[] { 503, 503, 200 }, new[] { asil, asil, yedek });
        sira("sınır dolduysa beklemeden yedek model", new[] { 429, 200 }, new[] { asil, yedek });
        sira("yanıt gelmezse yedek modele geçilir", new[] { 0, 200 }, new[] { asil, yedek });
        SahteBaglanti h0 = new SahteBaglanti { Kodlar = new Queue<int>(new[] { 0, 0 }) };
        Hata<AnalizException>("ikisi de yanıt vermezse", () => Gemini(h0), "zamanında"); Bak("  en çok 2 istek", h0.Sayi == 2); Bak("  düşünme düzeyi düşük", h0.Govde.Contains("\"thinkingLevel\":\"low\""));
        using (CancellationTokenSource vazgec = new CancellationTokenSource(50))
        {
            SahteBaglanti hv = new SahteBaglanti { Kodlar = new Queue<int>(new[] { 0, 200 }) }; bool iptalOldu = false;
            try { Task.Run(() => new GeminiAnalizci(hv, () => Anahtar, 1, 5000).AnalizEtAsync(new HasarAnalizIstegi("Kasko", "", new[] { new byte[1] }), vazgec.Token)).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { iptalOldu = true; }
            Bak("Vazgeç hemen durdurur, yedek model denenmez", iptalOldu && hv.Sayi == 1);
        }
        SahteBaglanti h1 = new SahteBaglanti { Kodlar = new Queue<int>(new[] { 503, 503, 503, 503 }) };
        Hata<AnalizException>("ikisi de yoğunsa durur", () => Gemini(h1), "yoğun"); Bak("  en çok 4 istek", h1.Sayi == 4, h1.Sayi.ToString());
        SahteBaglanti h2 = new SahteBaglanti { Kodlar = new Queue<int>(new[] { 429, 404 }) };
        Hata<AnalizException>("yedek de olmazsa ilk hata söylenir", () => Gemini(h2), "sınırı doldu");
        SahteBaglanti h3 = new SahteBaglanti { Kodlar = new Queue<int>(new[] { 403 }) };
        Hata<AnalizException>("anahtar hatasında yeniden denenmez", () => Gemini(h3), "geçersiz"); Bak("  tek istek", h3.Sayi == 1);
        b.Kod = 200; b.Firlat = new HttpRequestException("x"); Hata<AnalizException>("internet yok", () => Gemini(b), "İnternet");
        b.Firlat = new TaskCanceledException(); Hata<AnalizException>("zaman aşımı", () => Gemini(b), "zamanında");
    }

    static void Islem()
    {
        SahteAnalizci s = new SahteAnalizci { Sonuc = new HasarAnalizi("Arka tampon", "Orta", 12000, "Göçük.", "Bulanık") };
        YzIslemleri y = new YzIslemleri(s);
        int id = YeniHasar("34 ABC 123 arka tampon, tel 05321112233", Foto(100, 100, true), Foto(200, 100, false), Foto(300, 100, false), Foto(400, 100, false));
        Hata<UnauthorizedAccessException>("oturumsuz analiz olmaz", () => Calistir(y, id));
        KullaniciIslemleri ki = new KullaniciIslemleri();
        ki.GirisYap("acente", "1234"); Hata<UnauthorizedAccessException>("acente analiz edemez", () => Calistir(y, id), "yetkiniz yok"); Bak("yetkisiz denemede servis çağrılmadı", s.Istek == null);
        Hata<UnauthorizedAccessException>("acente anahtar giremez", () => GeminiAnahtari.Kaydet(Anahtar)); ki.CikisYap();
        ki.GirisYap("uzman", "1234");
        string once = Tek("SELECT CONCAT(Durum,'|',OnaylananTutar,'|',UzmanId,'|',KararNotu,'|',TalepTutari) FROM Hasarlar WHERE HasarId=" + id).ToString();
        Calistir(y, id);
        Bak("en yeni 3 fotoğraf gider", s.Istek.Fotograflar.Count == 3);
        Bak("açıklama kişisel bilgisiz gider", s.Istek.SigortaTuru == "Kasko" && !s.Istek.Aciklama.Any(char.IsDigit) && s.Istek.Aciklama.Contains("arka tampon"), s.Istek.Aciklama);
        DataRow r = new HasarIslemleri().YzAnalizi(id);
        Bak("sonuç kaydedildi", (string)r["YzHasarTuru"] == "Arka tampon" && (string)r["YzSiddet"] == "Orta" && (decimal)r["YzTahminiTutar"] == 12000 && (string)r["YzUyari"] == "Bulanık" && (string)r["YzKaynak"] == "Sahte" && r["YzTarih"] != DBNull.Value);
        Bak("karar, tutar ve talep değişmedi", once == Tek("SELECT CONCAT(Durum,'|',OnaylananTutar,'|',UzmanId,'|',KararNotu,'|',TalepTutari) FROM Hasarlar WHERE HasarId=" + id).ToString(), once);
        Bak("log yazıldı, içinde kişisel bilgi yok", (int)Tek("SELECT COUNT(*) FROM Loglar WHERE Islem=N'YzAnaliz' AND Aciklama NOT LIKE N'%ABC%' AND Aciklama NOT LIKE N'%0532%'") == 1);
        s.Sonuc = new HasarAnalizi("Boş yol", null); Calistir(y, id); r = new HasarIslemleri().YzAnalizi(id);
        Bak("yeniden analiz eskisini tamamen değiştirir", r["YzHasarTuru"] == DBNull.Value && r["YzSiddet"] == DBNull.Value && r["YzTahminiTutar"] == DBNull.Value && (string)r["YzOzet"] == "Boş yol");
        Hata<InvalidOperationException>("fotoğrafsız hasar", () => Calistir(y, YeniHasar("fotoğraf yok")), "fotoğraf");
        Hata<InvalidOperationException>("okunamayan fotoğraf", () => Calistir(y, YeniHasar("bozuk", new byte[] { 0xFF, 0xD8, 0xFF, 1 })), "fotoğraf");
        Hata<InvalidOperationException>("karara bağlanmış hasar", () => Calistir(y, 1), "Karara bağlanmış");
        int id2 = YeniHasar("yarış", Foto(100, 100, false)); s.Sonuc = new HasarAnalizi("Kapı", "Hafif", 1, "", "");
        s.Arada = () => vt.ExecuteNonQuery("UPDATE Hasarlar SET Durum=N'Reddedildi' WHERE HasarId=" + id2);
        Hata<InvalidOperationException>("bu sırada karar verilirse yazılmaz", () => Calistir(y, id2), "karara bağlandı"); s.Arada = null;
        Bak("  kayıt boş kaldı", Tek("SELECT YzTarih FROM Hasarlar WHERE HasarId=" + id2) == DBNull.Value);
        ki.CikisYap();
    }

    static void AnahtarDosyasi()
    {
        string yol = System.Configuration.ConfigurationManager.AppSettings["GeminiAnahtarYolu"];
        if (string.IsNullOrEmpty(yol)) { Bak("test anahtarı ayrı dosyada", false, "GeminiAnahtarYolu ayarı yok"); return; }
        if (File.Exists(yol)) File.Delete(yol);
        new KullaniciIslemleri().GirisYap("yonetici", "1234");
        AnalizException ex = Hata<AnalizException>("anahtar yoksa sade mesaj", () => Task.Run(() => new GeminiAnalizci().AnalizEtAsync(new HasarAnalizIstegi("Kasko", "", new[] { new byte[1] }), CancellationToken.None)).GetAwaiter().GetResult(), "ayarlanmamış");
        Bak("  yöneticiye yönlendirir", ex != null && ex.AnahtarSorunu);
        Hata<ArgumentException>("kısa anahtar", () => GeminiAnahtari.Kaydet("abc")); Hata<ArgumentException>("satır sonlu anahtar", () => GeminiAnahtari.Kaydet(Anahtar + "\r\nX: 1"));
        GeminiAnahtari.Kaydet(" " + Anahtar + " ");
        Bak("dosyada açık yazılmaz", GeminiAnahtari.Var && !Var(File.ReadAllBytes(yol), "gercek-degil"));
        Bak("logda anahtar yok", (int)Tek("SELECT COUNT(*) FROM Loglar WHERE Aciklama LIKE N'%gercek-degil%'") == 0);
        GeminiAnahtari.Sil(); Bak("silinir", !GeminiAnahtari.Var);
    }

    // ---------------- Resim ----------------

    static void Ciz(Form f, string dosya)
    {
        f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-4000, -4000); f.ShowInTaskbar = false; f.Show(); Application.DoEvents(); Application.DoEvents();
        using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(dosya); }
        f.Dispose();
    }

    static void Resim(string k)
    {
        Directory.CreateDirectory(k); Application.EnableVisualStyles();
        KullaniciIslemleri ki = new KullaniciIslemleri(); ki.GirisYap("uzman", "1234");
        int id = YeniHasar("Kavşakta önden çarpma; ön tampon ve far hasarlı", Foto(800, 600, false));
        Ciz(new HasarDetayForm(id), Path.Combine(k, "hasar_bos.png"));
        SahteAnalizci s = new SahteAnalizci { Sonuc = new HasarAnalizi("Ön tampon ve sağ far hasarı", "Orta", 28500, "Ön tampon sağ köşesinde kırık ve sağ farda çatlak görünüyor. Kaput düzgün duruyor.", "Açıklamada yalnız çarpma yazıyor; fotoğrafta eski çizikler de var.") };
        Calistir(new YzIslemleri(s), id);
        Ciz(new HasarDetayForm(id), Path.Combine(k, "hasar_dolu.png"));
        DataRow r = new HasarIslemleri().YzAnalizi(id);
        Ciz(new YzSonucForm(r, true), Path.Combine(k, "sonuc.png"));
        Ciz(new YzSonucForm(new HasarIslemleri().YzAnalizi(1), false), Path.Combine(k, "sonuc_ornek.png"));
        ki.CikisYap(); ki.GirisYap("yonetici", "1234"); Ciz(new YzAnahtarForm(), Path.Combine(k, "anahtar.png"));
    }
}
