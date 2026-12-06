using UnityEngine;

// Вся графика генерируется кодом: спрайты рисуются в Texture2D.
// Никаких внешних ассетов — проект собирается "из коробки".
public static class GameArt
{
    public const float PPU = 100f;

    static Color C(int r, int g, int b, float a = 1f) { return new Color(r / 255f, g / 255f, b / 255f, a); }

    public sealed class Painter
    {
        public readonly int W, H;
        public readonly Color32[] px;

        public Painter(int w, int h) { W = w; H = h; px = new Color32[w * h]; }

        public void Blend(int x, int y, Color c)
        {
            if (c.a <= 0f || x < 0 || y < 0 || x >= W || y >= H) return;
            int i = y * W + x;
            Color32 d = px[i];
            float da = d.a / 255f;
            float a = c.a + da * (1f - c.a);
            if (a <= 0.0001f) { px[i] = new Color32(0, 0, 0, 0); return; }
            float r = (c.r * c.a + (d.r / 255f) * da * (1f - c.a)) / a;
            float g = (c.g * c.a + (d.g / 255f) * da * (1f - c.a)) / a;
            float b = (c.b * c.a + (d.b / 255f) * da * (1f - c.a)) / a;
            px[i] = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(b) * 255f), (byte)(Mathf.Clamp01(a) * 255f));
        }

        public void Clear(Color c)
        {
            Color32 cc = c;
            for (int i = 0; i < px.Length; i++) px[i] = cc;
        }

        public void Rect(float x, float y, float w, float h, Color c)
        {
            int x0 = Mathf.FloorToInt(x), x1 = Mathf.CeilToInt(x + w);
            int y0 = Mathf.FloorToInt(y), y1 = Mathf.CeilToInt(y + h);
            for (int py = y0; py < y1; py++)
                for (int pxx = x0; pxx < x1; pxx++)
                {
                    float cov = Mathf.Clamp01(Mathf.Min(pxx + 1, x + w) - Mathf.Max(pxx, x)) *
                                Mathf.Clamp01(Mathf.Min(py + 1, y + h) - Mathf.Max(py, y));
                    if (cov > 0f) Blend(pxx, py, new Color(c.r, c.g, c.b, c.a * cov));
                }
        }

        public void RectGrad(float x, float y, float w, float h, Color top, Color bottom)
        {
            int y0 = Mathf.FloorToInt(y), y1 = Mathf.CeilToInt(y + h);
            for (int py = y0; py < y1; py++)
            {
                float t = Mathf.Clamp01((py + 0.5f - y) / h);
                Color c = Color.Lerp(bottom, top, t);
                Rect(x, py, w, 1f, c);
            }
        }

        public void RoundRect(float x, float y, float w, float h, float r, Color c)
        {
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f);
            int x0 = Mathf.FloorToInt(x), x1 = Mathf.CeilToInt(x + w);
            int y0 = Mathf.FloorToInt(y), y1 = Mathf.CeilToInt(y + h);
            for (int py = y0; py < y1; py++)
                for (int pxx = x0; pxx < x1; pxx++)
                {
                    float dx = Mathf.Abs(pxx + 0.5f - (x + w * 0.5f)) - (w * 0.5f - r);
                    float dy = Mathf.Abs(py + 0.5f - (y + h * 0.5f)) - (h * 0.5f - r);
                    float outside = Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0) - r;
                    float cov = Mathf.Clamp01(0.5f - outside);
                    if (cov > 0f) Blend(pxx, py, new Color(c.r, c.g, c.b, c.a * cov));
                }
        }

        public void Circle(float cx, float cy, float r, Color c)
        {
            int x0 = Mathf.FloorToInt(cx - r - 1), x1 = Mathf.CeilToInt(cx + r + 1);
            int y0 = Mathf.FloorToInt(cy - r - 1), y1 = Mathf.CeilToInt(cy + r + 1);
            for (int py = y0; py < y1; py++)
                for (int pxx = x0; pxx < x1; pxx++)
                {
                    float d = Mathf.Sqrt((pxx + 0.5f - cx) * (pxx + 0.5f - cx) + (py + 0.5f - cy) * (py + 0.5f - cy));
                    float cov = Mathf.Clamp01(r - d + 0.5f);
                    if (cov > 0f) Blend(pxx, py, new Color(c.r, c.g, c.b, c.a * cov));
                }
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color c)
        {
            int x0 = Mathf.FloorToInt(cx - rx - 1), x1 = Mathf.CeilToInt(cx + rx + 1);
            int y0 = Mathf.FloorToInt(cy - ry - 1), y1 = Mathf.CeilToInt(cy + ry + 1);
            for (int py = y0; py < y1; py++)
                for (int pxx = x0; pxx < x1; pxx++)
                {
                    float nx = (pxx + 0.5f - cx) / rx, ny = (py + 0.5f - cy) / ry;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float cov = Mathf.Clamp01((1f - d) * Mathf.Min(rx, ry) + 0.5f);
                    if (cov > 0f) Blend(pxx, py, new Color(c.r, c.g, c.b, c.a * cov));
                }
        }

        public void Line(float x1, float y1, float x2, float y2, float width, Color c)
        {
            float half = width * 0.5f;
            int x0 = Mathf.FloorToInt(Mathf.Min(x1, x2) - half - 1), x1i = Mathf.CeilToInt(Mathf.Max(x1, x2) + half + 1);
            int y0 = Mathf.FloorToInt(Mathf.Min(y1, y2) - half - 1), y1i = Mathf.CeilToInt(Mathf.Max(y1, y2) + half + 1);
            float dx = x2 - x1, dy = y2 - y1;
            float len2 = dx * dx + dy * dy;
            for (int py = y0; py < y1i; py++)
                for (int pxx = x0; pxx < x1i; pxx++)
                {
                    float t = len2 > 0 ? Mathf.Clamp01(((pxx + 0.5f - x1) * dx + (py + 0.5f - y1) * dy) / len2) : 0f;
                    float qx = x1 + dx * t, qy = y1 + dy * t;
                    float d = Mathf.Sqrt((pxx + 0.5f - qx) * (pxx + 0.5f - qx) + (py + 0.5f - qy) * (py + 0.5f - qy));
                    float cov = Mathf.Clamp01(half - d + 0.5f);
                    if (cov > 0f) Blend(pxx, py, new Color(c.r, c.g, c.b, c.a * cov));
                }
        }

        public void Polygon(Vector2[] pts, Color c)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in pts) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            int x0 = Mathf.FloorToInt(minX), x1 = Mathf.CeilToInt(maxX), y0 = Mathf.FloorToInt(minY), y1 = Mathf.CeilToInt(maxY);
            for (int py = y0; py < y1; py++)
                for (int pxx = x0; pxx < x1; pxx++)
                {
                    float x = pxx + 0.5f, y = py + 0.5f;
                    bool inside = false;
                    for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                    {
                        if (((pts[i].y > y) != (pts[j].y > y)) &&
                            (x < (pts[j].x - pts[i].x) * (y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x))
                            inside = !inside;
                    }
                    if (inside) Blend(pxx, py, c);
                }
        }

        // Семисегментные цифры для бортового номера.
        public void Digit(float x, float y, float w, float h, int d, Color c)
        {
            bool[] s = new bool[7];
            int[][] map = {
                new[]{1,1,1,1,1,1,0}, new[]{0,1,1,0,0,0,0}, new[]{1,1,0,1,1,0,1},
                new[]{1,1,1,1,0,0,1}, new[]{0,1,1,0,0,1,1}, new[]{1,0,1,1,0,1,1},
                new[]{1,0,1,1,1,1,1}, new[]{1,1,1,0,0,0,0}, new[]{1,1,1,1,1,1,1},
                new[]{1,1,1,1,0,1,1}
            };
            if (d < 0 || d > 9) return;
            for (int i = 0; i < 7; i++) s[i] = map[d][i] == 1;
            float t = Mathf.Max(2f, h * 0.12f);
            if (s[0]) Rect(x + t, y + h - t, w - 2 * t, t, c);
            if (s[1]) Rect(x + w - t, y + h * 0.5f, t, h * 0.5f - t * 0.5f, c);
            if (s[2]) Rect(x + w - t, y, t, h * 0.5f - t * 0.5f, c);
            if (s[3]) Rect(x + t, y, w - 2 * t, t, c);
            if (s[4]) Rect(x, y, t, h * 0.5f - t * 0.5f, c);
            if (s[5]) Rect(x, y + h * 0.5f, t, h * 0.5f - t * 0.5f, c);
            if (s[6]) Rect(x + t, y + h * 0.5f - t * 0.5f, w - 2 * t, t, c);
        }

        public void Digits(float x, float y, float w, float h, string str, Color c)
        {
            float gap = w * 0.3f;
            for (int i = 0; i < str.Length; i++)
            {
                if (str[i] >= '0' && str[i] <= '9')
                    Digit(x + i * (w + gap), y, w, h, str[i] - '0', c);
            }
        }

        public Sprite ToSprite(float ppu = PPU, Vector4 border = default(Vector4))
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
            sprite.name = "art";
            return sprite;
        }
    }

    static Sprite Sp(Painter p, float ppu = PPU)
    {
        return p.ToSprite(ppu);
    }

    // ---------- фоны ----------

    public static Sprite Sky()
    {
        var p = new Painter(576, 320);
        Color[] stops = {
            C(10,17,34), C(27,42,73), C(63,74,110), C(140,98,112),
            C(217,141,98), C(240,180,124)
        };
        float[] at = { 0f, 0.36f, 0.60f, 0.76f, 0.90f, 1f };
        for (int y = 0; y < 320; y++)
        {
            float t = 1f - (y + 0.5f) / 320f;
            Color c = stops[0];
            for (int i = 0; i < stops.Length - 1; i++)
                if (t >= at[i]) c = Color.Lerp(stops[i], stops[i + 1], Mathf.Clamp01((t - at[i]) / (at[i + 1] - at[i])));
            p.Rect(0, y, 576, 1, c);
        }
        float sx = 576 * 0.79f, sy = 320 * 0.42f;
        for (int i = 0; i < 60; i++)
        {
            float r = 140f * (1f - i / 60f);
            p.Circle(sx, sy, r, C(255, 196, 130, 0.012f));
        }
        p.Circle(sx, sy, 26, C(255, 230, 178, 0.95f));
        // мягкие вечерние облака
        var rnd = new System.Random(7);
        for (int i = 0; i < 5; i++)
        {
            float cx = 40 + (float)rnd.NextDouble() * 496;
            float cy = 250 - (float)rnd.NextDouble() * 120;
            for (int k = 0; k < 4; k++)
                p.Ellipse(cx + (k - 1.5f) * 34, cy + Mathf.Sin(k) * 6, 44, 12, C(24, 32, 54, 0.5f));
        }
        return Sp(p, 32f);
    }

    public static Sprite City(int seed, bool near)
    {
        var p = new Painter(1152, 288);
        var rnd = new System.Random(seed);
        Color body = near ? C(24, 31, 52) : C(40, 50, 78);
        Color win = C(255, 196, 110);
        int x = 0;
        while (x < 1152)
        {
            int bw = 56 + rnd.Next(90);
            if (x + bw > 1152) bw = 1152 - x;
            int bh = 50 + rnd.Next(near ? 190 : 150);
            p.Rect(x, 0, bw, bh, body);
            if (rnd.NextDouble() < 0.3) p.Rect(x + bw * 0.2f, bh, bw * 0.18f, 8, body);
            if (rnd.NextDouble() < 0.35) p.Line(x + bw * 0.5f, bh, x + bw * 0.5f, bh + 22, 2, body);
            int cols = Mathf.Max(1, (bw - 12) / 16);
            int rows = Mathf.Max(1, (bh - 20) / 17);
            for (int r = 0; r < rows; r++)
                for (int cc = 0; cc < cols; cc++)
                {
                    if (rnd.NextDouble() < 0.34)
                    {
                        float a = 0.25f + (float)rnd.NextDouble() * 0.65f;
                        p.Rect(x + 8 + cc * 16, 10 + r * 17, 6, 7, new Color(win.r, win.g, win.b, a));
                    }
                }
            x += bw + 3 + rnd.Next(8);
        }
        if (near)
        {
            int cx = 300 + rnd.Next(600);
            p.Rect(cx, 0, 46, 74, body);
            p.Rect(cx + 10, 74, 26, 18, body);
            p.Circle(cx + 23, 96, 16, C(120, 96, 52));
            p.Circle(cx + 23, 96, 12, C(196, 158, 84));
            p.Rect(cx + 21, 108, 3, 20, C(196, 158, 84));
            p.Rect(cx + 14, 116, 17, 3, C(196, 158, 84));
        }
        return Sp(p, 64f);
    }

    public static Sprite Trees(int seed)
    {
        var p = new Painter(1152, 256);
        var rnd = new System.Random(seed);
        Color trunk = C(222, 216, 198);
        Color dark = C(40, 38, 40);
        Color[] leaf = { C(201, 162, 74), C(216, 176, 90), C(168, 132, 60), C(150, 120, 58) };
        for (int i = 0; i < 15; i++)
        {
            float x = 20 + (float)rnd.NextDouble() * 1110;
            float h = 110 + (float)rnd.NextDouble() * 120;
            p.Line(x, 0, x + (float)(rnd.NextDouble() * 16 - 8), h, 3 + (float)rnd.NextDouble() * 3, trunk);
            for (int d = 0; d < 6; d++)
            {
                float ty = 20 + (float)rnd.NextDouble() * (h - 40);
                p.Rect(x - 2, ty, 5, 2.4f, dark);
            }
            for (int b = 0; b < 3; b++)
            {
                float by = h * (0.55f + (float)rnd.NextDouble() * 0.35f);
                float dir = rnd.NextDouble() < 0.5 ? -1 : 1;
                p.Line(x, by, x + dir * (14 + (float)rnd.NextDouble() * 26), by + 14 + (float)rnd.NextDouble() * 20, 2, trunk);
            }
            if (rnd.NextDouble() < 0.82)
            {
                for (int l = 0; l < 12; l++)
                {
                    float lx = x + (float)(rnd.NextDouble() * 76 - 38);
                    float ly = h - 30 + (float)(rnd.NextDouble() * 52 - 18);
                    float r = 5 + (float)rnd.NextDouble() * 10;
                    p.Circle(lx, ly, r, new Color(leaf[rnd.Next(leaf.Length)].r, leaf[rnd.Next(leaf.Length)].g, leaf[rnd.Next(leaf.Length)].b, 0.75f));
                }
            }
        }
        return Sp(p, 64f);
    }

    public static Sprite Road()
    {
        var p = new Painter(1152, 205);
        Color top = C(39, 40, 47), bottom = C(22, 23, 28);
        for (int y = 0; y < 205; y++)
            p.Rect(0, y, 1152, 1, Color.Lerp(bottom, top, y / 205f));
        var rnd = new System.Random(21);
        for (int i = 0; i < 520; i++)
            p.Circle((float)rnd.NextDouble() * 1152, (float)rnd.NextDouble() * 205, 0.6f + (float)rnd.NextDouble() * 1.4f, C(255, 255, 255, 0.035f));
        for (int i = 0; i < 12; i++)
        {
            float x = (float)rnd.NextDouble() * 1152, y = (float)rnd.NextDouble() * 190;
            p.Line(x, y, x + 20 + (float)rnd.NextDouble() * 50, y + (float)rnd.NextDouble() * 6 - 3, 1.2f, C(0, 0, 0, 0.25f));
        }
        // снег у кромки
        for (int i = 0; i < 110; i++)
        {
            float x = (float)rnd.NextDouble() * 1152;
            p.Ellipse(x, 198 + (float)rnd.NextDouble() * 6, 10 + (float)rnd.NextDouble() * 22, 2.5f + (float)rnd.NextDouble() * 2f, C(226, 235, 246, 0.28f));
        }
        for (int i = 0; i < 26; i++)
            p.Ellipse((float)rnd.NextDouble() * 1152, 4 + (float)rnd.NextDouble() * 8, 8 + (float)rnd.NextDouble() * 18, 1.6f, C(226, 235, 246, 0.12f));
        // разметка
        Color dash = C(236, 226, 196, 0.5f);
        for (int x = 0; x < 1152; x += 96) p.Rect(x, 34, 58, 4, dash);
        Color far = C(236, 226, 196, 0.18f);
        for (int x = 0; x < 1152; x += 96) p.Rect(x + 20, 174, 34, 2.4f, far);
        return Sp(p, 64f);
    }

    // ---------- маршрутка ----------

    public static Sprite VanBody(string routeNumber = "353", Color? stripe = null)
    {
        var p = new Painter(340, 150);
        Color stripeColor = stripe.HasValue ? stripe.Value : C(126, 43, 58);
        var body = new Vector2[] {
            new Vector2(8,30), new Vector2(6,110), new Vector2(8,126), new Vector2(18,142),
            new Vector2(32,146), new Vector2(235,146), new Vector2(258,138), new Vector2(296,112),
            new Vector2(318,104), new Vector2(328,84), new Vector2(332,48), new Vector2(330,30)
        };
        // тень
        p.Ellipse(170, 22, 162, 12, C(0, 0, 0, 0.25f));
        // корпус
        p.Polygon(body, C(232, 230, 222));
        // верхняя подсветка
        for (int y = 100; y < 146; y++)
            p.Rect(10, y, 322, 1, C(255, 255, 255, 0.12f));
        for (int y = 30; y < 70; y++)
            p.Rect(8, y, 322, 1, C(80, 82, 88, 0.12f));
        // окна
        Color glTop = C(32, 52, 74), glBot = C(9, 18, 28);
        float[] wx = { 20, 92, 164 };
        for (int i = 0; i < 3; i++)
        {
            p.RoundRect(wx[i], 82, 64, 44, 6, C(16, 26, 38));
            for (int y = 0; y < 40; y++)
                p.Rect(wx[i] + 3, 84 + y, 58, 1, Color.Lerp(glBot, glTop, y / 40f));
            p.Polygon(new Vector2[] {
                new Vector2(wx[i] + 10, 126), new Vector2(wx[i] + 22, 126),
                new Vector2(wx[i] + 44, 82), new Vector2(wx[i] + 32, 82)
            }, C(255, 255, 255, 0.07f));
        }
        // дверь
        p.Line(232, 32, 232, 144, 2, C(120, 120, 118, 0.55f));
        p.RoundRect(236, 82, 16, 30, 3, C(12, 22, 34));
        // лобовое
        p.Polygon(new Vector2[] {
            new Vector2(250, 142), new Vector2(292, 116), new Vector2(298, 100), new Vector2(254, 94)
        }, C(20, 36, 52));
        p.Line(254, 94, 298, 100, 2, C(120, 150, 170, 0.25f));
        // полоса
        p.Rect(8, 46, 322, 26, stripeColor);
        p.Rect(8, 70, 322, 2, C(246, 193, 91, 0.9f));
        p.Rect(8, 46, 322, 1.5f, C(246, 193, 91, 0.7f));
        Color routeInk = C(255, 210, 122);
        p.Digits(24, 51, 10, 16, routeNumber, routeInk);
        // Буква «П» в номере 342П: у процедурного шрифта только цифры.
        if (routeNumber.Length > 0 && routeNumber[routeNumber.Length - 1] == 'П')
        {
            float px = 24f + (routeNumber.Length - 1) * 13f;
            p.Rect(px, 51f, 3f, 16f, routeInk);
            p.Rect(px + 7f, 51f, 3f, 16f, routeInk);
            p.Rect(px, 64f, 10f, 3f, routeInk);
        }
        // фары
        p.Circle(322, 60, 5, C(255, 226, 160));
        p.Circle(322, 60, 9, C(255, 200, 120, 0.25f));
        p.Rect(8, 58, 4, 9, C(190, 52, 52));
        // зеркало
        p.Line(252, 138, 244, 148, 2, C(40, 42, 46));
        p.Rect(238, 146, 8, 4, C(40, 42, 46));
        // снег на крыше
        p.Line(36, 147, 228, 147, 3, C(236, 243, 250, 0.9f));
        // грязь
        var rnd = new System.Random(3);
        for (int i = 0; i < 26; i++)
            p.Circle(20 + (float)rnd.NextDouble() * 300, 30 + (float)rnd.NextDouble() * 10, 1 + (float)rnd.NextDouble() * 2, C(90, 78, 62, 0.18f));
        // крыша: маршрутный щит
        p.RoundRect(282, 146, 44, 2, 1, C(30, 32, 36));
        return Sp(p, 100f);
    }

    public static Sprite Wheel()
    {
        var p = new Painter(64, 64);
        p.Circle(32, 32, 30, C(18, 19, 23));
        p.Circle(32, 32, 22, C(36, 38, 45));
        p.Circle(32, 32, 13, C(96, 99, 108));
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.PI * 2f / 5f;
            p.Line(32 + Mathf.Cos(a) * 5, 32 + Mathf.Sin(a) * 5, 32 + Mathf.Cos(a) * 17, 32 + Mathf.Sin(a) * 17, 3, C(150, 154, 164));
        }
        p.Circle(32, 32, 4, C(190, 194, 202));
        return Sp(p, 100f);
    }

    public static Sprite Person(int variant)
    {
        var p = new Painter(48, 96);
        Color[] coat = { C(126, 84, 70), C(74, 95, 122), C(106, 85, 112), C(92, 107, 79), C(138, 107, 61) };
        Color c = coat[variant % coat.Length];
        Color skin = C(217, 176, 150);
        Color dark = C(38, 44, 58);
        // ноги
        p.Rect(17, 2, 6, 22, dark);
        p.Rect(25, 2, 6, 22, dark);
        p.Rect(15, 1, 10, 4, C(24, 26, 32));
        p.Rect(24, 1, 10, 4, C(24, 26, 32));
        // пальто
        p.RoundRect(10, 20, 28, 44, 9, c);
        p.Rect(10, 40, 28, 3, C(0, 0, 0, 0.18f));
        // руки
        p.RoundRect(6, 26, 7, 30, 3.5f, c);
        p.RoundRect(35, 26, 7, 30, 3.5f, c);
        // голова
        p.Circle(24, 72, 10, skin);
        p.Rect(24, 72, 0.1f, 0.1f, skin);
        // шапка
        p.Ellipse(24, 80, 11, 6, dark);
        p.Rect(13, 78, 22, 3, C(58, 66, 84));
        // шарф
        p.RoundRect(16, 60, 16, 6, 3, C(170, 62, 70));
        // сумка
        if (variant % 2 == 0)
        {
            p.Rect(34, 26, 9, 12, C(196, 160, 84));
            p.Line(38, 38, 40, 52, 1.5f, C(90, 74, 46));
        }
        return Sp(p, 100f);
    }

    public static Sprite Shelter()
    {
        var p = new Painter(240, 190);
        // стекло
        p.Rect(40, 8, 160, 130, C(140, 175, 210, 0.12f));
        for (int i = 0; i < 5; i++) p.Line(40 + i * 40, 8, 40 + i * 40, 138, 1, C(210, 228, 246, 0.12f));
        // стойки
        p.Rect(34, 6, 6, 148, C(64, 70, 82));
        p.Rect(206, 6, 6, 148, C(64, 70, 82));
        // лавка
        p.Rect(70, 36, 100, 6, C(104, 74, 46));
        p.Rect(74, 42, 5, 14, C(70, 52, 34));
        p.Rect(161, 42, 5, 14, C(70, 52, 34));
        // крыша
        p.Rect(22, 152, 196, 12, C(38, 44, 56));
        p.Rect(22, 162, 196, 5, C(214, 226, 240, 0.55f));
        // лампа
        p.Circle(120, 143, 6, C(255, 208, 130, 0.9f));
        for (int i = 0; i < 12; i++) p.Circle(120, 143, 14 + i * 3, C(255, 190, 110, 0.02f));
        // снег у основания
        p.Ellipse(120, 3, 112, 5, C(226, 235, 246, 0.35f));
        return Sp(p, 100f);
    }

    public static Sprite StopSign()
    {
        var p = new Painter(56, 80);
        p.Rect(26, 2, 5, 58, C(70, 76, 88));
        p.RoundRect(5, 38, 46, 40, 7, C(236, 232, 220));
        p.RoundRect(9, 42, 38, 32, 5, C(159, 50, 62));
        // автобус
        p.RoundRect(15, 50, 26, 16, 3, C(244, 240, 230));
        p.Rect(18, 53, 8, 6, C(46, 70, 100));
        p.Rect(28, 53, 8, 6, C(46, 70, 100));
        p.Circle(20, 67, 2.4f, C(28, 30, 36));
        p.Circle(36, 67, 2.4f, C(28, 30, 36));
        return Sp(p, 100f);
    }

    public static Sprite SpeedBump()
    {
        var p = new Painter(140, 22);
        p.Ellipse(70, 3, 68, 4, C(0, 0, 0, 0.35f));
        var shape = new Vector2[] { new Vector2(6, 4), new Vector2(134, 4), new Vector2(124, 18), new Vector2(16, 18) };
        p.Polygon(shape, C(232, 180, 62));
        for (int i = 0; i < 8; i += 2)
            p.Polygon(new Vector2[] { new Vector2(10 + i * 15.5f, 4), new Vector2(24 + i * 15.5f, 4), new Vector2(24 + i * 15.5f - 8, 18), new Vector2(10 + i * 15.5f - 8, 18) }, C(30, 32, 38));
        return Sp(p, 100f);
    }

    public static Sprite CameraPole()
    {
        var p = new Painter(90, 220);
        p.Rect(40, 2, 6, 186, C(64, 70, 82));
        p.Rect(46, 182, 34, 5, C(64, 70, 82));
        p.RoundRect(56, 166, 30, 18, 3, C(34, 38, 46));
        p.Circle(66, 175, 4, C(30, 34, 42));
        p.Circle(75, 175, 5, C(220, 70, 70, 0.6f));
        // знак 60
        p.Circle(43, 120, 17, C(240, 238, 230));
        p.Circle(43, 120, 15, C(159, 50, 62));
        p.Digits(33, 113, 5, 13, "60", C(255, 255, 255));
        p.Rect(40, 2, 6, 6, C(226, 235, 246, 0.4f));
        return Sp(p, 100f);
    }

    public static Sprite Arrow()
    {
        var p = new Painter(56, 56);
        for (int i = 0; i < 14; i++)
            p.Circle(28, 24, 22 + i * 1.2f, C(246, 193, 91, 0.018f));
        p.Polygon(new Vector2[] { new Vector2(8, 34), new Vector2(48, 34), new Vector2(28, 12) }, C(246, 193, 91));
        p.Polygon(new Vector2[] { new Vector2(14, 32), new Vector2(42, 32), new Vector2(28, 18) }, C(255, 226, 160));
        return Sp(p, 100f);
    }

    public static Sprite Glow()
    {
        var p = new Painter(128, 128);
        for (int i = 0; i < 30; i++)
        {
            float r = 62f * (1f - i / 30f);
            p.Circle(64, 64, r, C(255, 214, 150, 0.02f));
        }
        return Sp(p, 100f);
    }

    public static Sprite SnowFlake()
    {
        var p = new Painter(10, 10);
        p.Circle(5, 5, 3.4f, C(255, 255, 255, 0.9f));
        return Sp(p, 100f);
    }

    public static Sprite Cloud()
    {
        var p = new Painter(256, 96);
        p.Ellipse(70, 52, 60, 20, C(28, 36, 60, 0.5f));
        p.Ellipse(130, 60, 70, 24, C(28, 36, 60, 0.5f));
        p.Ellipse(190, 48, 54, 18, C(28, 36, 60, 0.45f));
        p.Ellipse(130, 74, 90, 10, C(255, 175, 120, 0.08f));
        return Sp(p, 100f);
    }

    public static Sprite RoundedPanel()
    {
        var p = new Painter(64, 64);
        p.RoundRect(0, 0, 64, 64, 16, Color.white);
        return p.ToSprite(100f, new Vector4(20, 20, 20, 20));
    }

    public static Sprite White()
    {
        var p = new Painter(4, 4);
        p.Clear(Color.white);
        return Sp(p, 100f);
    }

    public static Sprite Check()
    {
        var p = new Painter(32, 32);
        p.Line(7, 16, 14, 8, 4, C(120, 200, 140));
        p.Line(14, 8, 26, 24, 4, C(120, 200, 140));
        return Sp(p, 100f);
    }
}
