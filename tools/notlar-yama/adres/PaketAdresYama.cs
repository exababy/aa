using System;
using System.Collections;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

// Sipariş panelinde ALARM düğmesinin yanına, yalnızca paket bölümlerinde görünen "ADRES" düğmesini ekler.
// Açılan pencerede telefon ve adres yazılır ya da bugünün arayanlarından seçilir; kayıt müşteri olarak saklanır
// ve seçili paket masasına atanır (paket fişi ad, telefon ve adresi bu kayıttan basar).
public static class PaketAdresYama
{
    static Timer zaman;
    static Form ana;
    static Button dugme;
    static Form pencere;
    static TextBox tTel;
    static TextBox tAd;
    static TextBox tAdres;
    static TextBox tIban;
    static string ibanIlk = "";
    static ListView liste;
    static Label durum;
    static int seciliCid;
    static int masaNo;
    static string bolumId = "0";
    static bool dolduruluyor;
    static Timer yenileZaman;
    static int yenileKalan;
    static DateTime sonNetgsm = DateTime.MinValue;

    public static void Kur()
    {
        try
        {
            if (zaman != null) return;
            zaman = new Timer();
            zaman.Interval = 400;
            zaman.Tick += new EventHandler(Tik);
            zaman.Start();
        }
        catch (Exception) { }
    }

    // Düğmeyi bir kez oluşturur; sonra yalnızca paket bölümü seçiliyken görünür tutar
    static void Tik(object s, EventArgs e)
    {
        try
        {
            if (ana == null || ana.IsDisposed)
            {
                ana = Application.OpenForms["MAINFORM"];
                dugme = null;
                if (ana == null) return;
            }
            if (dugme == null)
            {
                Control[] alarm = ana.Controls.Find("Button42", true);
                if (alarm.Length == 0 || alarm[0].Parent == null) return;
                Control a = alarm[0];
                Button b = new Button();
                b.Name = "btnPaketAdres";
                b.Text = "ADRES";
                b.Font = a.Font;
                b.BackColor = Color.FromArgb(150, 200, 250);
                b.ForeColor = Color.Black;
                b.UseVisualStyleBackColor = false;
                b.TabStop = false;
                b.Visible = false;
                b.SetBounds(a.Right + 3, a.Top, a.Width, a.Height);
                b.Click += new EventHandler(Tikla);
                a.Parent.Controls.Add(b);
                b.BringToFront();
                dugme = b;
            }
            bool paket = PaketBolumu();
            if (dugme.Visible != paket) dugme.Visible = paket;
        }
        catch (Exception) { }
    }

    static Control Bul(string ad)
    {
        Control[] c = ana.Controls.Find(ad, true);
        return c.Length > 0 ? c[0] : null;
    }

    static bool PaketBolumu()
    {
        Control sekme = Bul("tab_left_masa");
        Label[] bolumler = ana.GetType().GetField("lblMasaCat").GetValue(ana) as Label[];
        if (sekme == null || bolumler == null) return false;
        int i = Convert.ToInt32(sekme.Tag, CultureInfo.InvariantCulture);
        if (i < 0 || i >= bolumler.Length || bolumler[i] == null) return false;
        string ad = bolumler[i].Text ?? "";
        bolumId = bolumler[i].ImageKey ?? "0";
        return ad.StartsWith("Paket Servis") || ad == "Yemeksepeti" || ad == "Paket Geliyor" || ad == "PAKET" || ad == "Z Paket";
    }

    static string Temiz(string s, int uzunluk)
    {
        s = (s ?? "").Replace("'", " ").Replace("\\", " ").Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length > uzunluk ? s.Substring(0, uzunluk) : s;
    }

    // 05xxxxxxxxx biçimi (müşteri kayıtlarındaki telefon biçimi)
    static string Numara(string ham)
    {
        StringBuilder sb = new StringBuilder();
        ham = ham ?? "";
        for (int i = 0; i < ham.Length; i++) if (ham[i] >= '0' && ham[i] <= '9') sb.Append(ham[i]);
        string n = sb.ToString();
        if (n.Length == 12 && n.StartsWith("90")) n = n.Substring(1);
        else if (n.Length == 10 && !n.StartsWith("0")) n = "0" + n;
        return n.Length > 11 ? n.Substring(0, 11) : n;
    }

    static ADODB.Connection Baglanti()
    {
        Type modul = Assembly.GetExecutingAssembly().GetType("NetCHIEF_Smart.MODULE01");
        return (ADODB.Connection)modul.GetField("CONN", BindingFlags.Public | BindingFlags.Static).GetValue(null);
    }

    static ArrayList Sorgu(string sql)
    {
        object etkilenen;
        ADODB.Recordset rs = Baglanti().Execute(sql, out etkilenen, -1);
        ArrayList satirlar = new ArrayList();
        while (!rs.EOF)
        {
            int n = rs.Fields.Count;
            string[] satir = new string[n];
            for (int i = 0; i < n; i++) satir[i] = Convert.ToString(rs.Fields[(object)i].Value, CultureInfo.InvariantCulture) ?? "";
            satirlar.Add(satir);
            rs.MoveNext();
        }
        rs.Close();
        return satirlar;
    }

    static void Calistir(string sql)
    {
        object etkilenen;
        Baglanti().Execute(sql, out etkilenen, -1);
    }

    static void Tikla(object s, EventArgs e)
    {
        try
        {
            Control alt = Bul("tab_bottom");
            masaNo = 0;
            if (alt != null && alt.Tag != null) int.TryParse(Convert.ToString(alt.Tag, CultureInfo.InvariantCulture), out masaNo);
            if (masaNo < 1) { MessageBox.Show(ana, "Önce paket masasını seçin.", "NetCHIEF Smart", MessageBoxButtons.OK, MessageBoxIcon.Exclamation); return; }
            Form f = PencereKur();
            try { Doldur(); } catch (Exception) { }
            f.ShowDialog(ana);
            if (yenileZaman != null) yenileZaman.Stop();
            f.Dispose();
            pencere = null;
        }
        catch (Exception ex) { MessageBox.Show("Adres penceresi açılamadı: " + ex.Message, "NetCHIEF Smart"); }
    }

    static Label Etiket(string metin, int x, int y, int w)
    {
        Label l = new Label();
        l.Text = metin;
        l.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        l.SetBounds(x, y, w, 24);
        return l;
    }

    public static Form PencereKur()
    {
        Form f = new Form();
        f.Text = "NetCHIEF Smart - Paket Adres / Telefon";
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.MaximizeBox = false;
        f.MinimizeBox = false;
        f.ShowInTaskbar = false;
        f.StartPosition = FormStartPosition.CenterParent;
        f.AutoScaleMode = AutoScaleMode.None;
        f.ClientSize = new Size(770, 512);
        f.Font = new Font("Segoe UI", 11f);
        f.BackColor = Color.FromArgb(240, 240, 240);

        f.Controls.Add(Etiket("Son Arayanlar (bugün)", 12, 10, 230));
        Button yenile = new Button();
        yenile.Text = "YENİLE";
        yenile.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        yenile.BackColor = Color.LightGray;
        yenile.UseVisualStyleBackColor = false;
        yenile.SetBounds(254, 4, 110, 31);
        yenile.Click += new EventHandler(YenileTikla);
        f.Controls.Add(yenile);
        liste = new ListView();
        liste.View = View.Details;
        liste.FullRowSelect = true;
        liste.HideSelection = false;
        liste.MultiSelect = false;
        liste.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        liste.Font = new Font("Segoe UI", 12f);
        liste.Columns.Add("Saat", 78);
        liste.Columns.Add("Telefon", 128);
        liste.Columns.Add("Müşteri", 140);
        liste.SetBounds(12, 38, 352, 462);
        liste.SelectedIndexChanged += new EventHandler(ListeSecildi);
        f.Controls.Add(liste);

        f.Controls.Add(Etiket("Telefon", 380, 10, 200));
        tTel = new TextBox();
        tTel.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
        tTel.MaxLength = 14;
        tTel.SetBounds(380, 38, 262, 36);
        tTel.TextChanged += new EventHandler(TelDegisti);
        tTel.GotFocus += new EventHandler(Klavye);
        f.Controls.Add(tTel);
        Button bul = new Button();
        bul.Text = "BUL";
        bul.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        bul.BackColor = Color.LightGray;
        bul.UseVisualStyleBackColor = false;
        bul.SetBounds(648, 37, 110, 38);
        bul.Click += new EventHandler(BulTikla);
        f.Controls.Add(bul);

        f.Controls.Add(Etiket("Ad Soyad", 380, 86, 200));
        tAd = new TextBox();
        tAd.Font = new Font("Segoe UI", 14f);
        tAd.MaxLength = 100;
        tAd.SetBounds(380, 114, 378, 33);
        tAd.GotFocus += new EventHandler(Klavye);
        f.Controls.Add(tAd);

        f.Controls.Add(Etiket("Adres", 380, 158, 200));
        tAdres = new TextBox();
        tAdres.Font = new Font("Segoe UI", 13f);
        tAdres.Multiline = true;
        tAdres.MaxLength = 180;
        tAdres.SetBounds(380, 186, 378, 96);
        tAdres.GotFocus += new EventHandler(Klavye);
        f.Controls.Add(tAdres);

        // Paket fişinin altına basılan şirket IBAN bilgileri (programın klasöründeki iban.txt)
        f.Controls.Add(Etiket("Şirket IBAN Bilgileri (paket fişine basılır)", 380, 292, 378));
        tIban = new TextBox();
        tIban.Font = new Font("Segoe UI", 12f);
        tIban.Multiline = true;
        tIban.MaxLength = 180;
        tIban.SetBounds(380, 320, 378, 70);
        tIban.GotFocus += new EventHandler(Klavye);
        f.Controls.Add(tIban);
        ibanIlk = IbanOku();
        tIban.Text = ibanIlk;

        durum = new Label();
        durum.Font = new Font("Segoe UI", 10f, FontStyle.Italic);
        durum.ForeColor = Color.FromArgb(0, 90, 160);
        durum.SetBounds(380, 398, 378, 22);
        f.Controls.Add(durum);

        Button vazgec = new Button();
        vazgec.Text = "X  Vazgeç";
        vazgec.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        vazgec.BackColor = Color.FromArgb(255, 72, 72);
        vazgec.ForeColor = Color.White;
        vazgec.UseVisualStyleBackColor = false;
        vazgec.DialogResult = DialogResult.Cancel;
        vazgec.SetBounds(380, 438, 150, 62);
        f.Controls.Add(vazgec);
        f.CancelButton = vazgec;
        Button tamam = new Button();
        tamam.Text = "✓  Kaydet";
        tamam.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        tamam.BackColor = Color.Green;
        tamam.ForeColor = Color.White;
        tamam.UseVisualStyleBackColor = false;
        tamam.SetBounds(536, 438, 222, 62);
        tamam.Click += new EventHandler(Kaydet);
        f.Controls.Add(tamam);

        seciliCid = 0;
        pencere = f;
        return f;
    }

    // Pencere açılırken: bugünün arayanları ve masaya daha önce atanmış müşteri
    static void Doldur()
    {
        AramalariYukle();
        Control musteriNo = Bul("Button5");
        int cid = 0;
        if (musteriNo != null && musteriNo.Tag != null) int.TryParse(Convert.ToString(musteriNo.Tag, CultureInfo.InvariantCulture), out cid);
        if (cid <= 2)
        {
            ArrayList acik = Sorgu("select paket_id from lmv_sales where inuse=1 and fieldid=" + SayiYap(bolumId) + " and tableid=" + masaNo.ToString() + " limit 1");
            if (acik.Count > 0) int.TryParse(((string[])acik[0])[0], out cid);
        }
        if (cid > 2)
        {
            ArrayList m = Sorgu("select cid, cname, caddress, cphone from lmv_customer where cid=" + cid.ToString() + " limit 1");
            if (m.Count > 0) Yukle((string[])m[0]);
        }
    }

    // Bugünün arayanlarını veritabanından yeniden okur
    static int AramalariYukle()
    {
        string bugun = DateTime.Today.ToString("yyyy-MM-dd");
        ArrayList aramalar = Sorgu("select call_time, callerid, IFNULL(customer,'') from lmv_calls where call_date>='" + bugun + " 00:00:00' order by cid desc limit 40");
        liste.BeginUpdate();
        liste.Items.Clear();
        for (int i = 0; i < aramalar.Count; i++)
        {
            string[] r = (string[])aramalar[i];
            ListViewItem it = new ListViewItem(r[0].Length > 5 ? r[0].Substring(0, 5) : r[0]);
            it.SubItems.Add(r[1]);
            it.SubItems.Add(r[2]);
            liste.Items.Add(it);
        }
        liste.EndUpdate();
        return aramalar.Count;
    }

    // YENİLE: listeyi hemen yeniden okur; Netgsm bağlantısı kuruluysa beklemeden yeni bir sorgu da başlatır ve
    // gelen kayıtlar listeye düşsün diye birkaç saniye boyunca listeyi tekrar okur.
    static void YenileTikla(object s, EventArgs e)
    {
        try
        {
            int adet = AramalariYukle();
            durum.Text = "Liste yenilendi (" + adet.ToString() + " arama).";
            if ((DateTime.Now - sonNetgsm).TotalSeconds >= 30)
            {
                Type netgsm = Assembly.GetExecutingAssembly().GetType("NetCHIEF_Smart.NetgsmYama");
                if (netgsm != null && netgsm.GetMethod("Yokla", BindingFlags.NonPublic | BindingFlags.Static) != null)
                {
                    sonNetgsm = DateTime.Now;
                    System.Threading.ThreadPool.QueueUserWorkItem(new System.Threading.WaitCallback(NetgsmCek));
                    durum.Text = "Liste yenilendi; Netgsm'den yeni aramalar soruluyor...";
                }
            }
            if (yenileZaman == null)
            {
                yenileZaman = new Timer();
                yenileZaman.Interval = 2500;
                yenileZaman.Tick += new EventHandler(YenileTik);
            }
            yenileKalan = 3;
            yenileZaman.Start();
        }
        catch (Exception ex) { durum.Text = "Yenilenemedi: " + ex.Message; }
    }

    static void NetgsmCek(object durumNesnesi)
    {
        try
        {
            Type netgsm = Assembly.GetExecutingAssembly().GetType("NetCHIEF_Smart.NetgsmYama");
            netgsm.GetMethod("Yokla", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { null });
        }
        catch (Exception) { }
    }

    static void YenileTik(object s, EventArgs e)
    {
        try
        {
            yenileKalan--;
            if (yenileKalan <= 0 || pencere == null || pencere.IsDisposed) { yenileZaman.Stop(); if (yenileKalan > 0) return; }
            if (pencere == null || pencere.IsDisposed) return;
            string seciliTel = liste.SelectedItems.Count > 0 ? liste.SelectedItems[0].SubItems[1].Text : "";
            int adet = AramalariYukle();
            if (yenileKalan <= 0) durum.Text = "Liste güncel (" + adet.ToString() + " arama).";
            if (seciliTel.Length == 0) return;
            dolduruluyor = true;
            for (int i = 0; i < liste.Items.Count; i++)
                if (liste.Items[i].SubItems[1].Text == seciliTel) { liste.Items[i].Selected = true; break; }
            dolduruluyor = false;
        }
        catch (Exception) { dolduruluyor = false; }
    }

    static string SayiYap(string s)
    {
        int n;
        return int.TryParse(s, out n) ? n.ToString() : "0";
    }

    static void Yukle(string[] m)
    {
        dolduruluyor = true;
        try
        {
            int.TryParse(m[0], out seciliCid);
            tAd.Text = m[1];
            tAdres.Text = m[2];
            tTel.Text = m[3];
            durum.Text = "Kayıtlı müşteri: " + m[1];
        }
        finally { dolduruluyor = false; }
    }

    static void TelefonaGoreBul()
    {
        string tel = Numara(tTel.Text);
        if (tel.Length < 7) return;
        ArrayList m = Sorgu("select cid, cname, caddress, cphone from lmv_customer where cphone='" + tel + "' and inuse=1 order by cid desc limit 1");
        if (m.Count > 0) Yukle((string[])m[0]);
        else { seciliCid = 0; durum.Text = "Yeni müşteri: adı ve adresi yazın."; }
    }

    static void ListeSecildi(object s, EventArgs e)
    {
        try
        {
            if (liste.SelectedItems.Count == 0 || dolduruluyor) return;
            dolduruluyor = true;
            tTel.Text = Numara(liste.SelectedItems[0].SubItems[1].Text);
            tAd.Text = "";
            tAdres.Text = "";
            dolduruluyor = false;
            TelefonaGoreBul();
        }
        catch (Exception ex) { dolduruluyor = false; durum.Text = ex.Message; }
    }

    static void TelDegisti(object s, EventArgs e)
    {
        try
        {
            if (dolduruluyor) return;
            seciliCid = 0;
            if (Numara(tTel.Text).Length == 11) TelefonaGoreBul();
        }
        catch (Exception ex) { durum.Text = ex.Message; }
    }

    static void BulTikla(object s, EventArgs e)
    {
        try { TelefonaGoreBul(); } catch (Exception ex) { durum.Text = ex.Message; }
    }

    // Dokunmatik ekranda yazı alanına girince Windows ekran klavyesini açar (programın diğer pencerelerindeki gibi)
    static void Klavye(object s, EventArgs e)
    {
        try
        {
            string yol = "C:\\Program Files\\Common Files\\Microsoft Shared\\ink\\TabTip.exe";
            if (File.Exists(yol)) Process.Start(yol);
        }
        catch (Exception) { }
    }

    static string IbanYolu() { return Path.Combine(Application.StartupPath, "iban.txt"); }

    static string IbanOku()
    {
        try
        {
            if (!File.Exists(IbanYolu())) return "";
            byte[] ham = File.ReadAllBytes(IbanYolu());
            string metin;
            try { metin = new UTF8Encoding(false, true).GetString(ham); }
            catch (Exception)
            {
                try { metin = Encoding.GetEncoding(1254).GetString(ham); }
                catch (Exception) { metin = Encoding.Default.GetString(ham); }
            }
            return metin.Trim().Trim('\uFEFF').Trim().Replace("\r\n", "\n").Replace("\n", "\r\n");
        }
        catch (Exception) { return ""; }
    }

    static void Kaydet(object s, EventArgs e)
    {
        try
        {
            // IBAN değiştiyse iban.txt güncellenir; kutu boşaltılırsa fişte IBAN basılmaz
            string iban = tIban.Text.Trim();
            if (iban != ibanIlk.Trim())
            {
                File.WriteAllText(IbanYolu(), iban.Length > 0 ? iban + "\r\n" : "", new UTF8Encoding(true));
                ibanIlk = iban;
            }
            // Yalnızca IBAN düzenlendiyse (telefon ve ad boş) müşteri kaydı yapılmadan kapanır
            if (tTel.Text.Trim().Length == 0 && tAd.Text.Trim().Length == 0 && tAdres.Text.Trim().Length == 0)
            {
                pencere.DialogResult = DialogResult.OK;
                pencere.Close();
                return;
            }
            string tel = Numara(tTel.Text);
            string ad = Temiz(tAd.Text, 100);
            string adres = Temiz(tAdres.Text, 180);
            if (tel.Length < 10) { durum.Text = "Telefon numarası geçerli değil !"; tTel.Focus(); return; }
            if (ad.Length == 0) ad = tel;
            if (seciliCid == 0)
            {
                ArrayList var = Sorgu("select cid from lmv_customer where cphone='" + tel + "' and inuse=1 order by cid desc limit 1");
                if (var.Count > 0) int.TryParse(((string[])var[0])[0], out seciliCid);
            }
            if (seciliCid == 0)
            {
                Calistir("insert into lmv_customer(cname,caddress,cphone,ccomment,inuse) values('" + ad + "','" + adres + "','" + tel + "','',1)");
                ArrayList yeni = Sorgu("select cid from lmv_customer where cphone='" + tel + "' and inuse=1 order by cid desc limit 1");
                if (yeni.Count > 0) int.TryParse(((string[])yeni[0])[0], out seciliCid);
            }
            else
            {
                Calistir("update lmv_customer set cname='" + ad + "', caddress='" + adres + "', cphone='" + tel + "' where cid=" + seciliCid.ToString());
            }
            if (seciliCid == 0) { durum.Text = "Müşteri kaydedilemedi."; return; }

            // Masaya ata: programın kendi "Müşteri Seç" penceresinin yaptığının aynısı
            Label[] masalar = ana.GetType().GetField("lblMasa").GetValue(ana) as Label[];
            if (masalar != null && masaNo >= 1 && masaNo <= masalar.Length && masalar[masaNo - 1] != null) masalar[masaNo - 1].Text = ad;
            Control paketAd = Bul("Button6");
            Control paketNo = Bul("Button5");
            if (paketAd != null) paketAd.Tag = ad;
            if (paketNo != null) paketNo.Tag = seciliCid.ToString();
            // Adisyon zaten açıksa kaydını da güncelle (paket fişi müşteriyi buradan okur)
            Calistir("update lmv_sales set paket='" + ad + "', paket_id=" + seciliCid.ToString() + " where inuse=1 and fieldid=" + SayiYap(bolumId) + " and tableid=" + masaNo.ToString());
            pencere.DialogResult = DialogResult.OK;
            pencere.Close();
        }
        catch (Exception ex) { durum.Text = "Kaydedilemedi: " + ex.Message; }
    }
}
