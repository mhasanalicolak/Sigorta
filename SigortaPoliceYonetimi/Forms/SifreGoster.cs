using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SigortaPoliceYonetimi.Forms
{
    /// <summary>
    /// Şifre kutusunun sağındaki göz simgesi: tıklanınca yazılanı gösterir, yeniden tıklanınca gizler. Kutu boşalınca, pencere
    /// arka plana geçince ya da kapanınca kendiliğinden gizler; şifre ekranda açık unutulmaz.
    /// </summary>
    internal sealed class SifreGoster : Control
    {
        private const char Goz = '\uE7B3', GozKapali = '\uED1A';
        private const int Gen = 24, EM_SETMARGINS = 0xD3, EC_RIGHTMARGIN = 2;
        private readonly TextBox kutu;
        private readonly ToolTip ipucu = new ToolTip();
        private Form pencere;
        private bool uzerinde;

        /// <summary>Kutuyu gizli yazan şifre kutusu yapar ve göz simgesini ekler.</summary>
        public static void Ekle(params TextBox[] kutular)
        {
            foreach (TextBox k in kutular) new SifreGoster(k);
        }

        private SifreGoster(TextBox kutu)
        {
            this.kutu = kutu;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.Selectable, false);   // tıklanınca odak şifre kutusunda kalsın
            TabStop = false;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            kutu.UseSystemPasswordChar = true;
            kutu.Controls.Add(this);
            Yerles(null, null);
            Yaz();
            kutu.SizeChanged += Yerles;
            kutu.HandleCreated += PayBirak;
            kutu.BackColorChanged += (s, e) => Invalidate();
            kutu.TextChanged += (s, e) => { if (kutu.TextLength == 0) Goster(false); Visible = kutu.TextLength > 0; };
            kutu.VisibleChanged += (s, e) => { if (!kutu.Visible) Goster(false); else PencereyiIzle(); };
            Visible = kutu.TextLength > 0;
            if (kutu.IsHandleCreated) PayBirak(null, null);
        }

        private void PencereyiIzle()
        {
            Form f = kutu.FindForm();
            if (f == pencere) return;
            if (pencere != null) pencere.Deactivate -= Gizle;
            pencere = f;
            if (pencere != null) pencere.Deactivate += Gizle;
        }

        private void Gizle(object sender, EventArgs e) { Goster(false); }

        private void Goster(bool acik)
        {
            if (kutu.IsDisposed || kutu.UseSystemPasswordChar == !acik) return;
            int bas = kutu.SelectionStart, uzunluk = kutu.SelectionLength;
            kutu.UseSystemPasswordChar = !acik;
            kutu.Select(bas, uzunluk);
            Yaz();
            Invalidate();
        }

        private void Yaz()
        {
            AccessibleName = kutu.UseSystemPasswordChar ? "Şifreyi göster" : "Şifreyi gizle";
            ipucu.SetToolTip(this, AccessibleName);
        }

        private void Yerles(object sender, EventArgs e) { Bounds = new Rectangle(kutu.ClientSize.Width - Gen, 0, Gen, kutu.ClientSize.Height); }

        /// <summary>Uzun şifre simgenin altına girmesin.</summary>
        private void PayBirak(object sender, EventArgs e)
        {
            SendMessage(kutu.Handle, EM_SETMARGINS, (IntPtr)EC_RIGHTMARGIN, (IntPtr)((Gen + 2) << 16));
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr pencere, int mesaj, IntPtr w, IntPtr l);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Goster(kutu.UseSystemPasswordChar);
            kutu.Focus();
        }

        protected override void OnMouseEnter(EventArgs e) { uzerinde = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { uzerinde = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(kutu.BackColor);
            int boy = Math.Min(20, Height);
            using (Bitmap b = Tema.IkonResmi(kutu.UseSystemPasswordChar ? Goz : GozKapali, uzerinde ? Tema.Ana : Tema.IkincilMetin, 20))
                e.Graphics.DrawImage(b, Width - 20, (Height - boy) / 2, boy, boy);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (pencere != null) pencere.Deactivate -= Gizle;
                ipucu.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
