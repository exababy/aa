using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

// Paket servis fişinin en altındaki "SAS Smart Suite" satırının yerine exe'nin yanındaki iban.txt içeriğini yazar.
// Dosya yoksa ya da boşsa fiş eskisi gibi basılır. Dosya her yazdırmada yeniden okunur.
public static class IbanYama
{
    static string Oku()
    {
        try
        {
            string yol = Path.Combine(Application.StartupPath, "iban.txt");
            if (!File.Exists(yol)) return "";
            byte[] ham = File.ReadAllBytes(yol);
            string metin;
            try { metin = new UTF8Encoding(false, true).GetString(ham); }
            catch (Exception)
            {
                try { metin = Encoding.GetEncoding(1254).GetString(ham); }
                catch (Exception) { metin = Encoding.Default.GetString(ham); }
            }
            string[] satirlar = metin.Split('\n');
            StringBuilder sb = new StringBuilder();
            int adet = 0;
            for (int i = 0; i < satirlar.Length && adet < 4; i++)
            {
                string s = satirlar[i].Trim().Trim('﻿').Trim();
                if (s.Length == 0) continue;
                if (s.Length > 44) s = s.Substring(0, 44);
                if (adet > 0) sb.Append("\n");
                sb.Append(s);
                adet++;
            }
            return sb.ToString();
        }
        catch (Exception) { return ""; }
    }

    public static string Metin(string varsayilan) { string s = Oku(); return s.Length > 0 ? s : varsayilan; }
    public static float Punto(float varsayilan) { return Oku().Length > 0 ? 9f : varsayilan; }
    public static int Stil(int varsayilan) { return Oku().Length > 0 ? 1 : varsayilan; }
    public static float Sol(float varsayilan) { return Oku().Length > 0 ? 8f : varsayilan; }
}
