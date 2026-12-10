using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

// Netgsm Netsantral görüşme kayıtlarını (CDR) düzenli aralıkla çekip gelen aramaları lmv_calls tablosuna yazar;
// böylece programın kendi "Çağrı Merkezi" ekranı bu aramaları (cihazdan gelmiş gibi) listeler.
// Ayarlar exe'nin yanındaki netgsm.ini dosyasındadır; dosya yoksa yama hiçbir şey yapmaz.
// Son durum netgsm-durum.txt dosyasına yazılır.
public static class NetgsmYama
{
    static bool basladi;
    static bool mesgul;
    static System.Threading.Timer zamanlayici;
    static string adres = "https://api.netgsm.com.tr/netsantral/report";
    static string kullanici = "";
    static string sifre = "";
    static bool cevapsizlar = true;
    static int aralik = 45;
    static Hashtable gorulen = new Hashtable();
    static ArrayList bekleyen = new ArrayList();
    static Hashtable sonArama = new Hashtable();
    static int toplamArama;
    static string sonDurum = "";
    static string durumCdr = "";
    static string durumPanel = "";
    // Canlı (çalarken) bildirim: rezervasyon panelinin Netgsm bildirimlerini yazdığı netgsm_calls.json adresi
    static string panelAdres = "";
    static bool pencere = false; // çalan aramada "arayan" penceresi: varsayılan kapalı, netgsm.ini içinde pencere=1 ile açılır
    static bool panelMesgul;
    static bool panelIlk = true;
    static System.Threading.Timer panelZamanlayici;
    static Hashtable panelGorulen = new Hashtable();
    static ArrayList canli = new ArrayList();

    public static void Baslat()
    {
        try
        {
            if (basladi) return;
            basladi = true;
            string yol = Path.Combine(Application.StartupPath, "netgsm.ini");
            if (!File.Exists(yol)) return;
            string[] satirlar = File.ReadAllLines(yol, Encoding.UTF8);
            for (int i = 0; i < satirlar.Length; i++)
            {
                string s = satirlar[i].Trim().Trim('﻿');
                int p = s.IndexOf('=');
                if (p < 1 || s.StartsWith("#") || s.StartsWith(";")) continue;
                string ad = s.Substring(0, p).Trim().ToLowerInvariant();
                string deger = s.Substring(p + 1).Trim();
                if (ad == "usercode" || ad == "santral") kullanici = deger;
                else if (ad == "password" || ad == "sifre") sifre = deger;
                else if (ad == "adres" && deger.Length > 0) adres = deger;
                else if (ad == "cevapsiz") cevapsizlar = deger != "0";
                else if (ad == "panel") panelAdres = deger;
                else if (ad == "pencere") pencere = deger == "1";
                else if (ad == "aralik") { int n; if (int.TryParse(deger, out n)) aralik = n; }
            }
            if (kullanici.Length == 0 || sifre.Length == 0) { Durum("netgsm.ini içinde usercode ve password gerekli."); return; }
            if (aralik < 40) aralik = 40; // Netgsm sınırı: dakikada en çok 2 sorgu
            // Netgsm TLS 1.2 ister; eski .NET sürümlerinde varsayılan olarak kapalıdır
            ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol | (SecurityProtocolType)3072;
            zamanlayici = new System.Threading.Timer(new System.Threading.TimerCallback(Yokla), null, 4000, aralik * 1000);
            Durum("Başladı; " + aralik.ToString() + " saniyede bir sorgulanacak.");
            if (panelAdres.Length > 0)
                panelZamanlayici = new System.Threading.Timer(new System.Threading.TimerCallback(PanelYokla), null, 2000, 3000);
        }
        catch (Exception e) { Durum("Başlatılamadı: " + e.Message); }
    }

    static void Durum(string mesaj) { DurumYaz(mesaj, null); }
    static void PanelDurum(string mesaj) { DurumYaz(null, mesaj); }
    static void DurumYaz(string cdr, string panel)
    {
        try
        {
            if (cdr != null) durumCdr = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + "  " + cdr;
            if (panel != null) durumPanel = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + "  Canlı: " + panel;
            string anahtar = (cdr ?? "") + "|" + (panel ?? "") + "|" + (cdr == null ? "p" : "c");
            if (anahtar == sonDurum) return;
            sonDurum = anahtar;
            File.WriteAllText(Path.Combine(Application.StartupPath, "netgsm-durum.txt"),
                durumCdr + "\r\n" + (durumPanel.Length > 0 ? durumPanel + "\r\n" : ""), Encoding.UTF8);
        }
        catch (Exception) { }
    }

    // 05xxxxxxxxx biçimine çevirir (müşteri kayıtlarındaki telefon biçimi)
    static string Numara(string ham)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < ham.Length; i++) if (ham[i] >= '0' && ham[i] <= '9') sb.Append(ham[i]);
        string n = sb.ToString();
        if (n.Length == 12 && n.StartsWith("90")) n = n.Substring(1);
        else if (n.Length == 10 && !n.StartsWith("0")) n = "0" + n;
        return n;
    }

    // Arka planda: Netgsm'den bugünün görüşme kayıtlarını çeker, yeni gelen aramaları kuyruğa alır
    static void Yokla(object durum)
    {
        if (mesgul) return;
        mesgul = true;
        try
        {
            DateTime simdi = DateTime.Now;
            string url = adres + (adres.IndexOf('?') >= 0 ? "&" : "?")
                + "usercode=" + Uri.EscapeDataString(kullanici) + "&password=" + Uri.EscapeDataString(sifre)
                + "&startdate=" + simdi.ToString("ddMMyyyy") + "0000"
                + "&stopdate=" + simdi.AddMinutes(1).ToString("ddMMyyyyHHmm") + "&output=json";
            HttpWebRequest istek = (HttpWebRequest)WebRequest.Create(url);
            istek.Timeout = 20000;
            istek.ReadWriteTimeout = 20000;
            string metin;
            using (WebResponse yanit = istek.GetResponse())
            using (StreamReader okuyucu = new StreamReader(yanit.GetResponseStream(), Encoding.UTF8))
                metin = okuyucu.ReadToEnd();
            metin = metin.Trim();
            if (!metin.StartsWith("["))
            {
                // { "code": "40", ... } = kayıt yok; diğer kodlar hata
                if (metin.IndexOf("\"40\"") >= 0) Durum("Bağlantı tamam; bugün için görüşme kaydı yok.");
                else Durum("Netgsm yanıtı: " + (metin.Length > 200 ? metin.Substring(0, 200) : metin));
                return;
            }
            JArray dizi = JArray.Parse(metin);
            // Bir arama santralde birkaç kayıt üretir (karşılama, kuyruk, dahili). Önce tüm gelen kayıtlar toplanır,
            // saat sırasına dizilir; aynı numaranın 3 dakika içindeki kayıtları tek arama sayılır.
            ArrayList ham = new ArrayList();
            for (int i = 0; i < dizi.Count; i++)
            {
                JToken kayit = dizi[i];
                string kimlik = Convert.ToString(kayit["uniqueid"], CultureInfo.InvariantCulture);
                JArray degerler = kayit["values"] as JArray;
                if (degerler == null) continue;
                for (int j = 0; j < degerler.Count; j++)
                {
                    JToken v = degerler[j];
                    string zaman = Convert.ToString(v["date"], CultureInfo.InvariantCulture);
                    string anahtar = kimlik + "|" + zaman;
                    if (gorulen.ContainsKey(anahtar)) continue;
                    gorulen[anahtar] = 1;
                    int yon = -1;
                    int.TryParse(Convert.ToString(v["direction"], CultureInfo.InvariantCulture), out yon);
                    if (yon != 1 && !(yon == 2 && cevapsizlar)) continue; // yalnızca gelen aramalar
                    string no = Numara(Convert.ToString(v["source"], CultureInfo.InvariantCulture) ?? "");
                    DateTime tarih;
                    if (no.Length < 7 || !DateTime.TryParseExact(zaman, "dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out tarih)) continue;
                    ham.Add(new object[] { no, tarih, yon });
                }
            }
            object[] sirali = ham.ToArray();
            for (int a = 1; a < sirali.Length; a++)
            {
                object anahtar = sirali[a];
                int b = a - 1;
                while (b >= 0 && ((DateTime)((object[])sirali[b])[1]) > ((DateTime)((object[])anahtar)[1])) { sirali[b + 1] = sirali[b]; b--; }
                sirali[b + 1] = anahtar;
            }
            int yeni = 0;
            lock (bekleyen)
            {
                for (int i = 0; i < sirali.Length; i++)
                {
                    object[] k = (object[])sirali[i];
                    string no = (string)k[0];
                    DateTime tarih = (DateTime)k[1];
                    bool ayniArama = sonArama.ContainsKey(no) && Math.Abs((tarih - (DateTime)sonArama[no]).TotalSeconds) <= 180;
                    sonArama[no] = tarih;
                    if (ayniArama) continue;
                    bekleyen.Add(k);
                    yeni++;
                }
            }
            toplamArama += yeni;
            Durum("Bağlantı tamam; bugün " + toplamArama.ToString() + " gelen arama bulundu (" + dizi.Count.ToString() + " santral kaydı).");
            if (yeni > 0 && Application.OpenForms.Count > 0)
            {
                Form f = Application.OpenForms[0];
                if (f != null && f.IsHandleCreated) f.BeginInvoke(new MethodInvoker(Kaydet));
            }
        }
        catch (Exception e) { Durum("Sorgu başarısız: " + e.Message); }
        finally { mesgul = false; }
    }

    // Çağrı kaydının SQL'i: aynı numaranın 3 dakika içinde kaydı varsa (ör. çalarken eklendiyse) yeniden eklenmez
    public static string Sql(string no, DateTime tarih)
    {
        string saat = tarih.ToString("HH:mm:ss");
        return "INSERT INTO lmv_calls(callerid,call_chan,call_time,call_date,customer_id,customer) "
            + "SELECT '" + no + "','N','" + saat + "','" + tarih.ToString("yyyy-MM-dd HH:mm:ss") + "',"
            + "(SELECT cid FROM lmv_customer WHERE cphone='" + no + "' AND inuse=1 LIMIT 1),"
            + "(SELECT cname FROM lmv_customer WHERE cphone='" + no + "' AND inuse=1 LIMIT 1) FROM DUAL "
            + "WHERE NOT EXISTS (SELECT 1 FROM lmv_calls WHERE callerid='" + no + "' "
            + "AND call_date BETWEEN '" + tarih.AddSeconds(-180).ToString("yyyy-MM-dd HH:mm:ss") + "' AND '" + tarih.AddSeconds(180).ToString("yyyy-MM-dd HH:mm:ss") + "')";
    }

    // Arka planda: panelin çağrı dosyasını okur; ilk okumada var olanlar "görüldü" sayılır, sonradan beliren her
    // kayıt o anda çalan bir aramadır.
    static void PanelYokla(object durum)
    {
        if (panelMesgul) return;
        panelMesgul = true;
        try
        {
            string url = panelAdres + (panelAdres.IndexOf('?') >= 0 ? "&" : "?") + "t=" + DateTime.Now.Ticks.ToString();
            HttpWebRequest istek = (HttpWebRequest)WebRequest.Create(url);
            istek.Timeout = 8000;
            istek.ReadWriteTimeout = 8000;
            string metin;
            using (WebResponse yanit = istek.GetResponse())
            using (StreamReader okuyucu = new StreamReader(yanit.GetResponseStream(), Encoding.UTF8))
                metin = okuyucu.ReadToEnd();
            metin = metin.Trim();
            if (!metin.StartsWith("[")) { PanelDurum("panel adresi çağrı listesi döndürmüyor."); return; }
            JArray dizi = JArray.Parse(metin);
            int yeni = 0;
            lock (bekleyen)
            {
                for (int i = dizi.Count - 1; i >= 0; i--)
                {
                    JToken c = dizi[i];
                    string kimlik = Convert.ToString(c["unique_id"], CultureInfo.InvariantCulture) + "|" + Convert.ToString(c["timestamp"], CultureInfo.InvariantCulture);
                    if (panelGorulen.ContainsKey(kimlik)) continue;
                    panelGorulen[kimlik] = 1;
                    if (panelIlk) continue;
                    string no = Numara(Convert.ToString(c["phone"], CultureInfo.InvariantCulture) ?? "");
                    if (no.Length < 7) continue;
                    DateTime simdi = DateTime.Now;
                    bool ayniArama = sonArama.ContainsKey(no) && Math.Abs((simdi - (DateTime)sonArama[no]).TotalSeconds) <= 180;
                    sonArama[no] = simdi;
                    if (ayniArama) continue;
                    canli.Add(no);
                    yeni++;
                }
            }
            if (panelIlk) { panelIlk = false; PanelDurum("panel bağlantısı tamam; çalan aramalar bekleniyor."); }
            if (yeni > 0)
            {
                PanelDurum("çalan arama alındı.");
                if (Application.OpenForms.Count > 0)
                {
                    Form f = Application.OpenForms[0];
                    if (f != null && f.IsHandleCreated) f.BeginInvoke(new MethodInvoker(Canli));
                }
            }
        }
        catch (Exception e) { PanelDurum("panel okunamadı: " + e.Message); }
        finally { panelMesgul = false; }
    }

    // Arayüz iş parçacığında: çalan aramayı programın kendi gelen arama akışına verir (kayıt + "arayan" penceresi)
    static void Canli()
    {
        try
        {
            object[] isler;
            lock (bekleyen)
            {
                isler = canli.ToArray();
                canli.Clear();
            }
            Form ana = Application.OpenForms["MAINFORM"];
            for (int i = 0; i < isler.Length; i++)
            {
                string no = (string)isler[i];
                MethodInfo arama = (ana != null && pencere) ? ana.GetType().GetMethod("IPCall", new Type[] { typeof(string) }) : null;
                if (arama != null) arama.Invoke(ana, new object[] { no });
                else lock (bekleyen) { bekleyen.Add(new object[] { no, DateTime.Now, 1 }); }
            }
            Kaydet();
        }
        catch (Exception e) { PanelDurum("çalan arama işlenemedi: " + (e.InnerException != null ? e.InnerException.Message : e.Message)); }
    }

    // Arayüz iş parçacığında: bekleyen aramaları programın kendi veritabanı bağlantısıyla yazar, liste açıksa yeniler
    static void Kaydet()
    {
        try
        {
            object[] isler;
            lock (bekleyen)
            {
                isler = bekleyen.ToArray();
                bekleyen.Clear();
            }
            if (isler.Length == 0) return;
            // Saat sırasına diz: en yeni arama en son eklenir, listede en üstte görünür
            for (int a = 1; a < isler.Length; a++)
            {
                object anahtar = isler[a];
                int b = a - 1;
                while (b >= 0 && ((DateTime)((object[])isler[b])[1]) > ((DateTime)((object[])anahtar)[1])) { isler[b + 1] = isler[b]; b--; }
                isler[b + 1] = anahtar;
            }
            Type modul = Assembly.GetExecutingAssembly().GetType("NetCHIEF_Smart.MODULE01");
            ADODB.Connection baglanti = (ADODB.Connection)modul.GetField("CONN", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            int eklenen = 0;
            for (int i = 0; i < isler.Length; i++)
            {
                object[] k = (object[])isler[i];
                object etkilenen;
                baglanti.Execute(Sql((string)k[0], (DateTime)k[1]), out etkilenen, -1);
                if (Convert.ToInt32(etkilenen, CultureInfo.InvariantCulture) > 0) eklenen++;
            }
            if (eklenen == 0) return;
            // Çağrı Merkezi açık ve bugünü gösteriyorsa listeyi programın kendi yenileme koduyla tazele
            Form ana = Application.OpenForms["MAINFORM"];
            if (ana == null) return;
            Control[] panel = ana.Controls.Find("Panel2", true);
            Control[] tarihKutusu = ana.Controls.Find("DateTimePicker1", true);
            if (panel.Length == 0 || tarihKutusu.Length == 0 || !panel[0].Visible) return;
            DateTimePicker dp = tarihKutusu[0] as DateTimePicker;
            if (dp != null && dp.Value.Date == DateTime.Today) dp.Value = dp.Value.AddSeconds(dp.Value.Second < 59 ? 1 : -1);
        }
        catch (Exception e) { Durum("Kayıt başarısız: " + e.Message); }
    }
}

