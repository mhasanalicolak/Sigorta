using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SigortaPoliceYonetimi.Models;

namespace SigortaPoliceYonetimi.Data
{
    /// <summary>
    /// Fotoğraftan hasar analizi yapan yöntem. Bugün Gemini (<see cref="GeminiAnalizci"/>); ileride bilgisayarda çalışan
    /// kendi modelimiz de bu arayüzü uygulayarak ekranlara dokunmadan takılabilir.
    /// </summary>
    public interface IHasarAnalizci
    {
        /// <summary>Kayda ve ekrana yazılan kısa ad (ör. "Gemini").</summary>
        string Ad { get; }
        /// <summary>Fotoğraflar bilgisayardan dışarı gönderiliyor mu? (Evetse önce onay istenir.)</summary>
        bool DisariGonderir { get; }
        Task<HasarAnalizi> AnalizEtAsync(HasarAnalizIstegi istek, CancellationToken iptal);
    }

    /// <summary>Analiz için gereken en az bilgi. Ad, TC, telefon, poliçe no ve plaka alanları bilerek yoktur.</summary>
    public class HasarAnalizIstegi
    {
        public string SigortaTuru { get; private set; }
        public string Aciklama { get; private set; }
        /// <summary>Küçültülmüş ve ek bilgileri (konum, cihaz) silinmiş JPEG fotoğraflar.</summary>
        public IList<byte[]> Fotograflar { get; private set; }

        public HasarAnalizIstegi(string sigortaTuru, string aciklama, IList<byte[]> fotograflar)
        {
            if (fotograflar == null || fotograflar.Count == 0) throw new ArgumentException("Analiz için en az bir fotoğraf gerekir.", nameof(fotograflar));
            SigortaTuru = sigortaTuru;
            Aciklama = aciklama ?? "";
            Fotograflar = fotograflar;
        }
    }

    /// <summary>Analiz yapılamadı; mesaj kullanıcıya olduğu gibi gösterilir.</summary>
    public class AnalizException : Exception
    {
        /// <summary>Anahtar eksik ya da geçersiz (yöneticinin işlem yapması gerekir).</summary>
        public bool AnahtarSorunu { get; private set; }
        public AnalizException(string mesaj, bool anahtarSorunu = false, Exception ic = null) : base(mesaj, ic) { AnahtarSorunu = anahtarSorunu; }
    }
}
