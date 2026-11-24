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

            // Yerleşim eski pencereyle aynı mantıkta: düğme genişliği yazıya göre, yazı tipi ve yükseklik özgün
            // düğmeninki; satır dolunca alta geçilir ve satır pencere genişliğine yayılır.
            Control tb = form.Controls["TextBox1"];
            Control lb = form.Controls["tab_notify_lbl"];
            int left = tb != null ? tb.Left : 12;
            int width = tb != null ? tb.Width : 350;
            int top = 12;
            int bottom = lb != null ? lb.Top - 4 : 325;
            int gap = 4;
            Font baseFont = btns[0].Font;
            int baseH = btns[0].Height;
            int[] ws = new int[32];
            int[] rs = new int[32];
            Font f = baseFont;
            int rows = 1;
            int h = baseH;
            int pitch = baseH + 6;
            float size = baseFont.Size;
            while (true)
            {
                f = size == baseFont.Size ? baseFont : new Font(baseFont.FontFamily, size, baseFont.Style);
                int cx = 0;
                int row = 0;
                for (int k = 0; k < n; k++)
                {
                    int tw = TextRenderer.MeasureText(notes[k], f).Width + 16;
                    if (tw > width) tw = width;
                    if (cx > 0 && cx + tw > width) { row++; cx = 0; }
                    ws[k] = tw;
                    rs[k] = row;
                    cx += tw + gap;
                }
                rows = row + 1;
                // Sığıyorsa özgün yükseklik ve satır aralığı; sığmıyorsa yazı bir punto küçültülüp yeniden dizilir
                if (rows * (baseH + 6) <= bottom - top + 6 || size <= 8f) break;
                size -= 1f;
            }
            pitch = (bottom - top + 6) / rows;
            if (pitch > baseH + 6) pitch = baseH + 6;
            h = pitch - 6;
            if (h > baseH) h = baseH;
            if (h < 18) { h = pitch - 2; }

            int start = 0;
            while (start < n)
            {
                int end = start;
                int used = 0;
                while (end < n && rs[end] == rs[start]) { used += ws[end]; end++; }
                int cnt = end - start;
                int extra = width - used - gap * (cnt - 1);
                // Satır yeterince doluysa kalan boşluk düğmelere paylaştırılır (eski penceredeki gibi iki yana yaslı)
                bool justify = extra > 0 && used * 10 >= width * 6;
                int x = left;
                for (int k = start; k < end; k++)
                {
                    int w = ws[k];
                    if (justify)
                    {
                        w += extra / cnt;
                        if (k == end - 1) w = left + width - x;
                    }
                    Control b = btns[k];
                    b.Text = notes[k];
                    b.Font = f;
                    b.SetBounds(x, top + rs[k] * pitch, w, h);
                    b.Visible = true;
                    x += w + gap;
                }
                start = end;
            }
            for (int k = n; k < count; k++) btns[k].Visible = false;
        }
        catch (Exception) { }
    }
}
