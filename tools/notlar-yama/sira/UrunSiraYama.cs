using System;
using System.Collections;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

// Yalnızca "root" kullanıcısı için: satış ekranındaki ürün kutuları basılı tutup sürüklenerek yeniden sıralanır.
// Bırakılan kutu, üzerine bırakıldığı kutunun yerine geçer; aradakiler kayar. Yeni sıra, o gruptaki ürünlerin
// pdasort değerlerine yazılır (program ve el terminali ürünleri pdasort'a göre büyükten küçüğe dizer).
public static class UrunSiraYama
{
    static Timer zaman;
    static Form ana;
    static Label[] kutular;
    static int kaynak = -1;
    static int sonHedef = -1;
    static bool tasiniyor;
    static Point basla;
    static Color normalRenk = Color.FromArgb(215, 225, 235);

    public static void Kur()
    {
        try
        {
            if (zaman != null) return;
            zaman = new Timer();
            zaman.Interval = 700;
            zaman.Tick += new EventHandler(Tik);
            zaman.Start();
        }
        catch (Exception) { }
    }

    // Ürün kutuları program açıldıktan sonra oluşturulur; hazır olduklarında fare olayları bir kez bağlanır
    static void Tik(object s, EventArgs e)
    {
        try
        {
            if (ana == null || ana.IsDisposed)
            {
                ana = Application.OpenForms["MAINFORM"];
                kutular = null;
                if (ana == null) return;
            }
            if (kutular != null) return;
            Label[] l = ana.GetType().GetField("lblMenu").GetValue(ana) as Label[];
            if (l == null || l.Length == 0) return;
            for (int i = 0; i < l.Length; i++) if (l[i] == null) return;
            for (int i = 0; i < l.Length; i++)
            {
                Bagla(l[i]);
                for (int j = 0; j < l[i].Controls.Count; j++) Bagla(l[i].Controls[j]); // fiyat etiketi kutunun içindedir
            }
            kutular = l;
        }
        catch (Exception) { }
    }

    static void Bagla(Control c)
    {
        c.MouseDown += new MouseEventHandler(Bas);
        c.MouseMove += new MouseEventHandler(Surukle);
        c.MouseUp += new MouseEventHandler(Birak);
    }

    static bool Root()
    {
        Type modul = Assembly.GetExecutingAssembly().GetType("NetCHIEF_Smart.MODULE01");
        return Convert.ToString(modul.GetField("lmv_username", BindingFlags.Public | BindingFlags.Static).GetValue(null)) == "root";
    }

    static int Sira(object gonderen)
    {
        for (int i = 0; i < kutular.Length; i++)
            if (gonderen == kutular[i] || ((Control)gonderen).Parent == kutular[i]) return i;
        return -1;
    }

    static int UrunNo(int i)
    {
        int n;
        return kutular[i].Tag != null && int.TryParse(Convert.ToString(kutular[i].Tag, CultureInfo.InvariantCulture), out n) ? n : 0;
    }

    static void Bas(object s, MouseEventArgs e)
    {
        try
        {
            kaynak = -1;
            tasiniyor = false;
            if (kutular == null || e.Button != MouseButtons.Left || !Root()) return;
            int i = Sira(s);
            if (i < 0 || UrunNo(i) == 0) return;
            kaynak = i;
            basla = Cursor.Position;
        }
        catch (Exception) { kaynak = -1; }
    }

    static int Hedef()
    {
        Point p = Cursor.Position;
        for (int i = 0; i < kutular.Length; i++)
            if (kutular[i].Visible && kutular[i].RectangleToScreen(kutular[i].ClientRectangle).Contains(p)) return i;
        return -1;
    }

    static void Surukle(object s, MouseEventArgs e)
    {
        try
        {
            if (kaynak < 0 || (Control.MouseButtons & MouseButtons.Left) == 0) return;
            Point p = Cursor.Position;
            if (!tasiniyor)
            {
                // Dokunma ile yanlışlıkla başlamasın diye kutu belirgin biçimde çekilince taşıma başlar
                if (Math.Abs(p.X - basla.X) < 18 && Math.Abs(p.Y - basla.Y) < 18) return;
                tasiniyor = true;
                sonHedef = -1;
                Cursor.Current = Cursors.SizeAll;
            }
            kutular[kaynak].BackColor = Color.FromArgb(255, 160, 70);
            int h = Hedef();
            if (h == sonHedef) return;
            if (sonHedef >= 0 && sonHedef != kaynak) kutular[sonHedef].BackColor = normalRenk;
            if (h >= 0 && h != kaynak) kutular[h].BackColor = Color.FromArgb(150, 200, 250);
            sonHedef = h;
        }
        catch (Exception) { }
    }

    static void Birak(object s, MouseEventArgs e)
    {
        int k = kaynak;
        bool t = tasiniyor;
        kaynak = -1;
        tasiniyor = false;
        try
        {
            if (k < 0 || !t) return;
            Cursor.Current = Cursors.Default;
            if (sonHedef >= 0) kutular[sonHedef].BackColor = normalRenk;
            kutular[k].BackColor = normalRenk;
            int h = Hedef();
            if (h < 0 || h == k) return;
            Tasi(k, h);
        }
        catch (Exception ex) { MessageBox.Show("Ürün taşınamadı: " + ex.Message, "NetCHIEF Smart"); }
    }

    static ADODB.Connection Baglanti()
    {
        Type modul = Assembly.GetExecutingAssembly().GetType("NetCHIEF_Smart.MODULE01");
        return (ADODB.Connection)modul.GetField("CONN", BindingFlags.Public | BindingFlags.Static).GetValue(null);
    }

    // Yeni sıradaki ürün numaralarını hesaplar (yalnızca hesap; veritabanına dokunmaz)
    public static int[] YeniSira(int[] urunler, int kaynakSira, int hedefSira)
    {
        int n = urunler.Length;
        if (hedefSira > n - 1) hedefSira = n - 1; // boş bir yere bırakılırsa sona gider
        ArrayList liste = new ArrayList();
        for (int i = 0; i < n; i++) if (i != kaynakSira) liste.Add(urunler[i]);
        liste.Insert(hedefSira, urunler[kaynakSira]);
        int[] sonuc = new int[n];
        for (int i = 0; i < n; i++) sonuc[i] = (int)liste[i];
        return sonuc;
    }

    static void Tasi(int k, int h)
    {
        int n = 0;
        while (n < kutular.Length && UrunNo(n) != 0) n++;
        if (k >= n) return;
        int[] urunler = new int[n];
        for (int i = 0; i < n; i++) urunler[i] = UrunNo(i);
        int[] yeni = YeniSira(urunler, k, h);
        ADODB.Connection c = Baglanti();
        object etkilenen;
        for (int i = 0; i < n; i++)
            c.Execute("update lmv_product set pdasort=" + (n - i).ToString() + " where prid=" + yeni[i].ToString(), out etkilenen, -1);

        // Grubu programın kendi koduyla yeniden yükle: taşınan ürünün grubunu bul, o grup düğmesine "bas"
        ADODB.Recordset rs = c.Execute("select catid from lmv_product where prid=" + urunler[k].ToString(), out etkilenen, -1);
        string grup = rs.EOF ? "" : Convert.ToString(rs.Fields[(object)0].Value, CultureInfo.InvariantCulture);
        rs.Close();
        Label dugme = GrupDugmesi("lblMenuCat", grup);
        if (dugme == null) dugme = GrupDugmesi("lblMenuCatEx", grup);
        if (dugme == null) return;
        ana.GetType().GetMethod("lblMenuCat_Click").Invoke(ana, new object[] { dugme, EventArgs.Empty });
    }

    static Label GrupDugmesi(string alan, string grup)
    {
        FieldInfo f = ana.GetType().GetField(alan);
        Label[] l = f == null ? null : f.GetValue(ana) as Label[];
        if (l == null) return null;
        for (int i = 0; i < l.Length; i++) if (l[i] != null && l[i].ImageKey == grup) return l[i];
        return null;
    }
}
