using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

public static class NotlarYama
{
    // Açıklama penceresindeki hazır not düğmelerini exe'nin yanındaki notlar.txt dosyasından doldurur.
    // Her satır bir düğme (en çok 32). Dosya yoksa ya da boşsa pencere eski haliyle kalır.
    public static void Uygula(Control form)
    {
        try
        {
            string path = Path.Combine(Application.StartupPath, "notlar.txt");
            if (!File.Exists(path)) return;
            byte[] raw = File.ReadAllBytes(path);
            string text;
            try { text = new UTF8Encoding(false, true).GetString(raw); }
            catch (Exception)
            {
                // UTF-8 değilse Not Defteri'nin eski "ANSI" kaydı sayılır (Türkçe: Windows-1254)
                try { text = Encoding.GetEncoding(1254).GetString(raw); }
                catch (Exception) { text = Encoding.Default.GetString(raw); }
            }
            string[] lines = text.Split('\n');

            Control[] btns = new Control[32];
            int count = 0;
            for (int i = 1; i <= 32; i++)
            {
                Control c = form.Controls["Button" + i.ToString()];
                if (c != null) { btns[count] = c; count++; }
            }
            string[] notes = new string[32];
            int n = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim().Trim('﻿').Trim();
                if (t.Length == 0) continue;
                if (n < count) { notes[n] = t; n++; }
            }
            if (n == 0) return;

            // Izgara, pencerenin gerçek ölçülerinden hesaplanır (ekran ölçeklemesi farklı olsa da taşmaz)
            Control tb = form.Controls["TextBox1"];
            Control lb = form.Controls["tab_notify_lbl"];
            int left = tb != null ? tb.Left : 12;
            int width = tb != null ? tb.Width : 350;
            int top = 12;
            int bottom = lb != null ? lb.Top - 5 : 324;
            int cols = n <= 16 ? 2 : 3;
            int rows = (n + cols - 1) / cols;
            int pitch = (bottom - top) / (rows < 8 ? 8 : rows);
            int w = (width - (cols - 1) * 4) / cols;
            Font f = new Font("Segoe UI Semibold", cols == 2 ? 12f : 9f, FontStyle.Bold);
            for (int k = 0; k < count; k++)
            {
                Control b = btns[k];
                if (k < n)
                {
                    b.Text = notes[k];
                    b.Font = f;
                    b.SetBounds(left + (k % cols) * (w + 4), top + (k / cols) * pitch, w, pitch - 3);
                    b.Visible = true;
                }
                else
                {
                    b.Visible = false;
                }
            }
        }
        catch (Exception) { }
    }
}
