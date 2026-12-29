using System;

namespace SigortaPoliceYonetimi.Models
{
    /// <summary>
    /// Hasar fotoğrafının yapay zeka ön analizi. Yalnız öneridir; kararı hasar uzmanı verir. Servisten gelen metin
    /// olduğu gibi güvenilmez: uzunluklar kırpılır, geçersiz şiddet ya da tutar kabul edilmez.
    /// </summary>
    public class HasarAnalizi
    {
        public static readonly string[] Siddetler = { "Hafif", "Orta", "Agir" };

        /// <summary>Fotoğrafta hasar görünüyor mu? Görünmüyorsa tür ve şiddet boştur.</summary>
        public bool HasarGorunuyor { get; private set; }
        public string HasarTuru { get; private set; }
        /// <summary>Hafif, Orta ya da Agir (veritabanındaki yazım).</summary>
        public string Siddet { get; private set; }
        public decimal? TahminiTutar { get; private set; }
        public string Ozet { get; private set; }
        /// <summary>Uzmanın dikkat etmesi gereken durum (ör. fotoğraf açıklamayla uyuşmuyor); yoksa null.</summary>
        public string Uyari { get; private set; }

        /// <summary>Hasar görülmeyen fotoğraf.</summary>
        public HasarAnalizi(string ozet, string uyari)
        {
            Ozet = Kirp(ozet, 500);
            Uyari = Kirp(uyari, 300) ?? "Fotoğrafta hasar görülemedi.";
        }

        /// <summary>Hasar görülen fotoğraf (aşırı yüklenmiş kurucu).</summary>
        public HasarAnalizi(string hasarTuru, string siddet, decimal? tahminiTutar, string ozet, string uyari)
        {
            HasarTuru = Kirp(hasarTuru, 50);
            if (HasarTuru == null) throw new ArgumentException("Hasar türü boş olamaz.", nameof(hasarTuru));
            if (Array.IndexOf(Siddetler, siddet) < 0) throw new ArgumentException("Geçersiz şiddet: " + Kirp(siddet, 20), nameof(siddet));
            HasarGorunuyor = true;
            Siddet = siddet;
            // Anlamsız tutar analizi bozmaz, yalnız gösterilmez
            TahminiTutar = tahminiTutar > 0 && tahminiTutar <= Hasar.EnBuyukTalep ? decimal.Round(tahminiTutar.Value, 0) : (decimal?)null;
            Ozet = Kirp(ozet, 500);
            Uyari = Kirp(uyari, 300);
        }

        public static string SiddetAdi(string siddet) { return siddet == "Agir" ? "Ağır" : siddet; }

        /// <summary>Satır sonlarını ve denetim karakterlerini temizler, uzunu kırpar; boşsa null.</summary>
        private static string Kirp(string metin, int enCok)
        {
            if (string.IsNullOrWhiteSpace(metin)) return null;
            char[] c = metin.ToCharArray();
            for (int i = 0; i < c.Length; i++) if (char.IsControl(c[i])) c[i] = ' ';
            string t = string.Join(" ", new string(c).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return t.Length <= enCok ? t : t.Substring(0, enCok - 1).TrimEnd() + "…";
        }
    }
}
