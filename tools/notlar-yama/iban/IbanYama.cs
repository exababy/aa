using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

// Paket servis fişinde müşteri / adres bilgilerinin altına "Şirket IBAN Bilgileri" başlığıyla exe'nin yanındaki
// iban.txt içeriğini basar. Dosya yoksa ya da boşsa fiş eskisi gibi basılır. Dosya her yazdırmada yeniden okunur.
public static class IbanYama
{
    static string[] Oku()
    {
        try
        {
            string yol = Path.Combine(Application.StartupPath, "iban.txt");
            if (!File.Exists(yol)) return new string[0];
            byte[] ham = File.ReadAllBytes(yol);
            string metin;
            try { metin = new UTF8Encoding(false, true).GetString(ham); }
            catch (Exception)
            {
                try { metin = Encoding.GetEncoding(1254).GetString(ham); }
                catch (Exception) { metin = Encoding.Default.GetString(ham); }
            }
            string[] satirlar = metin.Split('\n');
            string[] sonuc = new string[4];
            int adet = 0;
            for (int i = 0; i < satirlar.Length && adet < 4; i++)
            {
                string s = satirlar[i].Trim().Trim('﻿').Trim();
                if (s.Length == 0) continue;
                if (s.Length > 44) s = s.Substring(0, 44);
                sonuc[adet] = s;
                adet++;
            }
            string[] kisa = new string[adet];
            for (int i = 0; i < adet; i++) kisa[i] = sonuc[i];
            return kisa;
        }
        catch (Exception) { return new string[0]; }
    }

    // Başlığı ve IBAN satırlarını y konumundan başlayarak çizer; sonraki satırın konumunu döndürür
    public static int Ciz(Graphics g, int y)
    {
        try
        {
            string[] satirlar = Oku();
            if (satirlar.Length == 0) return y;
            Brush kalem = new SolidBrush(Color.Black);
            g.DrawString("Şirket IBAN Bilgileri", new Font("arial", 10f, FontStyle.Bold), kalem, 0f, (float)y);
            y += 17;
            for (int i = 0; i < satirlar.Length; i++)
            {
                g.DrawString(satirlar[i], new Font("arial", 9f, FontStyle.Bold), kalem, 0f, (float)y);
                y += 15;
            }
            return y + 12;
        }
        catch (Exception) { return y; }
    }

    // Kâğıt boyuna, IBAN bölümünün kaplayacağı yükseklik eklenir
    public static int KagitBoyu(int yukseklik)
    {
        int n = Oku().Length;
        return n == 0 ? yukseklik : yukseklik + 29 + n * 15;
    }
}
