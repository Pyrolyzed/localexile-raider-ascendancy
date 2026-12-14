// Raider Ascendancy: the ascendancy's illustration (the large picture the passive tree draws beside the Ranger's start,
// Art/2DArt/BaseClassIllustrations/RaiderAscendency.dds) as 3.24 painted it.
//
// 3.25 repainted it for the Warden: a lightning sword, sparks, flasks on the belt and a green flask glow. The 3.29
// client still holds one picture of the same painting from before that: the class select picture (ArchetypeSelect/Dex/
// Raider.dds, 468x668, cut out, with the class name of the Chinese client in its top left corner). It sits in the
// illustration at 5.49x, 266 pixels right and 66 up. So the illustration keeps its own full-size pixels except where the
// two differ (the sword, the lightning over the shield, the belt), which are painted from the class select picture,
// colour-matched to the illustration around them; what is left of the glow outside the cut-out (sparks, the green glow)
// is replaced by the background around it.
using LocalExile.Client.AssetPipeline.Dds;

static class Illustration
{
    public const string Path = "Art/2DArt/BaseClassIllustrations/RaiderAscendency.dds";
    public const string ClassSelect = "Art/Textures/Interface/2D/2DArt/UIImages/InGame/ArchetypeSelect/Dex/Raider.dds";

    // Where the class select picture sits in the illustration (found by normalised cross-correlation, checked by eye).
    const double Scale = 5.49;
    const int OffsetX = 266, OffsetY = -66;

    /// <summary>The 3.24 illustration, or null when the client's pictures are not the ones this was made for (the
    /// correlation of the unchanged parts is checked first).</summary>
    public static RgbaImage? Restore(RgbaImage stock, RgbaImage select, Action<string> log)
    {
        int w = select.Width, h = select.Height;
        if (w != 468 || h != 668 || stock.Width != 3000 || stock.Height != 2936)
        {
            log($"illustration: unexpected sizes ({stock.Width}x{stock.Height}, {w}x{h}); left as it is");
            return null;
        }

        // The illustration on the class select picture's grid (area average of each Scale x Scale block).
        var ill = new float[w * h * 3];
        var inside = new bool[w * h];
        for (int v = 0; v < h; v++)
            for (int u = 0; u < w; u++)
            {
                double x0 = OffsetX + u * Scale, y0 = OffsetY + v * Scale;
                int xa = (int)x0, ya = (int)y0, xb = (int)(x0 + Scale), yb = (int)(y0 + Scale);
                if (xa < 0 || ya < 0 || xb >= stock.Width || yb >= stock.Height) continue;
                inside[v * w + u] = true;
                double r = 0, g = 0, b = 0; int n = 0;
                for (int y = ya; y < yb; y++)
                    for (int x = xa; x < xb; x++)
                    {
                        int i = (y * stock.Width + x) * 4;
                        r += stock.Pixels[i]; g += stock.Pixels[i + 1]; b += stock.Pixels[i + 2]; n++;
                    }
                int k = (v * w + u) * 3;
                ill[k] = (float)(r / n); ill[k + 1] = (float)(g / n); ill[k + 2] = (float)(b / n);
            }
        static bool Label(int u, int v) => u < 190 && v < 150;
        var valid = new bool[w * h];
        for (int i = 0; i < w * h; i++) valid[i] = inside[i] && select.Pixels[i * 4 + 3] >= 250 && !Label(i % w, i / w);

        if (Correlation(ill, select, valid, w) is var ncc && ncc < 0.6)
        {
            log($"illustration: the class select picture does not line up (correlation {ncc:F2}); left as it is");
            return null;
        }

        // Colour match: a smooth per-channel offset from the class select picture to the illustration, measured where
        // the two agree (three rounds, each leaving out what still differs).
        var offset = new float[3][];
        var agree = (bool[])valid.Clone();
        for (int round = 0; round < 3; round++)
        {
            for (int c = 0; c < 3; c++)
            {
                var d = new float[w * h];
                for (int i = 0; i < w * h; i++) d[i] = ill[i * 3 + c] - select.Pixels[i * 4 + c];
                offset[c] = Blur(d, agree, w, h, 15);
            }
            for (int i = 0; i < w * h; i++)
            {
                float m = 0;
                for (int c = 0; c < 3; c++) m = Math.Max(m, Math.Abs(ill[i * 3 + c] - (select.Pixels[i * 4 + c] + offset[c][i])));
                agree[i] = valid[i] && m < 25;
            }
        }

        // Where they differ: both softened by a pixel, compared at the best of the nine one-pixel shifts (so the 5.49x
        // gap in sharpness does not light up every edge), eased in between 22 and 50, grown by 2 and softened.
        var a = new float[3][]; var s = new float[3][];
        for (int c = 0; c < 3; c++)
        {
            var ic = new float[w * h]; var sc = new float[w * h];
            for (int i = 0; i < w * h; i++) { ic[i] = ill[i * 3 + c]; sc[i] = select.Pixels[i * 4 + c] + offset[c][i]; }
            a[c] = Blur(ic, valid, w, h, 1); s[c] = Blur(sc, valid, w, h, 1);
        }
        var mask = new float[w * h];
        for (int i = 0; i < w * h; i++)
        {
            if (!valid[i]) continue;
            int u = i % w, v = i / w;
            float best = float.MaxValue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int uu = u + dx, vv = v + dy;
                    if (uu < 0 || vv < 0 || uu >= w || vv >= h || !valid[vv * w + uu]) continue;
                    int j = vv * w + uu;
                    float m = 0;
                    for (int c = 0; c < 3; c++) m = Math.Max(m, Math.Abs(a[c][i] - s[c][j]));
                    best = Math.Min(best, m);
                }
            if (best == float.MaxValue) continue;
            float t = Math.Clamp((best - 22) / 28f, 0, 1);
            mask[i] = t * t * (3 - 2 * t);
        }
        mask = Grow(mask, w, h, 2);
        var everywhere = new bool[w * h]; Array.Fill(everywhere, true);
        mask = Blur(mask, everywhere, w, h, 2);
        for (int i = 0; i < w * h; i++) if (select.Pixels[i * 4 + 3] < 128 || Label(i % w, i / w)) mask[i] = 0;

        // Paint at full size.
        var result = (byte[])stock.Pixels.Clone();
        double painted = 0;
        for (int y = 0; y < stock.Height; y++)
            for (int x = 0; x < stock.Width; x++)
            {
                double fu = (x - OffsetX) / Scale - 0.5, fv = (y - OffsetY) / Scale - 0.5;
                if (fu < 0 || fv < 0 || fu >= w - 1 || fv >= h - 1) continue;
                int u0 = (int)fu, v0 = (int)fv;
                float tx = (float)(fu - u0), ty = (float)(fv - v0);
                float Sample(Func<int, float> at) =>
                    (at(v0 * w + u0) * (1 - tx) + at(v0 * w + u0 + 1) * tx) * (1 - ty) + (at((v0 + 1) * w + u0) * (1 - tx) + at((v0 + 1) * w + u0 + 1) * tx) * ty;
                float m = Sample(i => mask[i]);
                if (m <= 0.001f) continue;
                painted += m;
                int o = (y * stock.Width + x) * 4;
                for (int c = 0; c < 3; c++)
                {
                    int cc = c;
                    float value = Sample(i => select.Pixels[i * 4 + cc] + offset[cc][i]);
                    result[o + c] = (byte)Math.Clamp(Math.Round(result[o + c] * (1 - m) + value * m), 0, 255);
                }
            }
        int cleaned = RemoveGlow(result, stock.Width, stock.Height, w, h);
        log($"illustration: {painted / (stock.Width * stock.Height):P1} painted from the class select picture, {cleaned} glow pixels cleared");
        return new RgbaImage(stock.Width, stock.Height, result);
    }

    /// <summary>Normalised cross-correlation of the two pictures' brightness over the pixels they share.</summary>
    static double Correlation(float[] ill, RgbaImage select, bool[] valid, int w)
    {
        double sa = 0, sb = 0, saa = 0, sbb = 0, sab = 0; int n = 0;
        for (int i = 0; i < valid.Length; i++)
        {
            if (!valid[i] || (i / w) > select.Height * 3 / 4) continue;
            double p = 0.299 * ill[i * 3] + 0.587 * ill[i * 3 + 1] + 0.114 * ill[i * 3 + 2];
            double q = 0.299 * select.Pixels[i * 4] + 0.587 * select.Pixels[i * 4 + 1] + 0.114 * select.Pixels[i * 4 + 2];
            sa += p; sb += q; saa += p * p; sbb += q * q; sab += p * q; n++;
        }
        if (n == 0) return 0;
        double cov = sab - sa * sb / n, va = saa - sa * sa / n, vb = sbb - sb * sb / n;
        return cov / Math.Sqrt(va * vb + 1e-9);
    }

    /// <summary>Clears the coloured glow (blue lightning, green flask glow, yellow sparks) left in the figure's box: each
    /// such pixel takes the colour of the background around it (a normalised blur, at a quarter size, of the pixels that
    /// are not glow). Returns how many pixels changed.</summary>
    static int RemoveGlow(byte[] img, int width, int height, int selectWidth, int selectHeight)
    {
        float Glow(int i)
        {
            int r = img[i], g = img[i + 1], b = img[i + 2];
            float blue = Math.Max(0, b - Math.Max(r, g) - 12) / 40f;
            float green = Math.Max(0, g - Math.Max(r, b) - 25) / 40f;
            float yellow = g > 110 && r > 110 && b < g - 60 ? (g - b - 60) / 40f : 0;
            return Math.Clamp(Math.Max(blue, Math.Max(green, yellow)), 0, 1);
        }
        int left = Math.Max(0, (int)(OffsetX - 40 * Scale)), top = Math.Max(0, (int)(OffsetY - 40 * Scale));
        int right = Math.Min(width, (int)(OffsetX + (selectWidth + 40) * Scale)), bottom = Math.Min(height, (int)(OffsetY + (selectHeight + 40) * Scale));

        const int q = 4;
        int qw = width / q, qh = height / q;
        var glow = new float[qw * qh];
        var colour = new float[3][];
        for (int c = 0; c < 3; c++) colour[c] = new float[qw * qh];
        for (int y = 0; y < qh; y++)
            for (int x = 0; x < qw; x++)
            {
                float most = 0;
                for (int dy = 0; dy < q; dy++)
                    for (int dx = 0; dx < q; dx++)
                    {
                        int i = ((y * q + dy) * width + x * q + dx) * 4;
                        most = Math.Max(most, Glow(i));
                        for (int c = 0; c < 3; c++) colour[c][y * qw + x] += img[i + c] / (float)(q * q);
                    }
                glow[y * qw + x] = most;
            }
        var plain = new bool[qw * qh];
        for (int i = 0; i < plain.Length; i++) plain[i] = glow[i] < 0.05f;
        var background = new float[3][];
        for (int c = 0; c < 3; c++)
        {
            background[c] = Blur(colour[c], plain, qw, qh, 8);
            for (int i = 0; i < plain.Length; i++) if (background[c][i] == 0 && !plain[i]) background[c][i] = colour[c][i];
        }
        var all = new bool[qw * qh]; Array.Fill(all, true);
        var soft = Blur(glow, all, qw, qh, 1);

        int changed = 0;
        for (int y = top; y < bottom; y++)
            for (int x = left; x < right; x++)
            {
                int qi = Math.Min(y / q, qh - 1) * qw + Math.Min(x / q, qw - 1);
                int i = (y * width + x) * 4;
                float m = Math.Clamp(Math.Max(Glow(i), soft[qi] * 1.5f), 0, 1);
                if (m <= 0.02f) continue;
                for (int c = 0; c < 3; c++) img[i + c] = (byte)Math.Round(img[i + c] * (1 - m) + background[c][qi] * m);
                changed++;
            }
        return changed;
    }

    static float[] Grow(float[] a, int w, int h, int r)
    {
        var result = new float[a.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float m = 0;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && yy >= 0 && xx < w && yy < h) m = Math.Max(m, a[yy * w + xx]);
                    }
                result[y * w + x] = m;
            }
        return result;
    }

    /// <summary>A box blur of radius <paramref name="r"/> over the pixels <paramref name="use"/> marks, normalised by how
    /// many of them each box holds (0 where it holds less than half a pixel).</summary>
    static float[] Blur(float[] values, bool[] use, int w, int h, int r)
    {
        var num = new float[w * h]; var den = new float[w * h];
        for (int i = 0; i < w * h; i++) if (use[i]) { num[i] = values[i]; den[i] = 1; }
        float[] Box(float[] a)
        {
            var t = new float[w * h]; var o = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                float sum = 0;
                for (int x = -r; x < w + r; x++)
                {
                    if (x + r < w && x + r >= 0) sum += a[y * w + x + r];
                    if (x - r - 1 >= 0 && x - r - 1 < w) sum -= a[y * w + x - r - 1];
                    if (x >= 0 && x < w) t[y * w + x] = sum;
                }
            }
            for (int x = 0; x < w; x++)
            {
                float sum = 0;
                for (int y = -r; y < h + r; y++)
                {
                    if (y + r < h && y + r >= 0) sum += t[(y + r) * w + x];
                    if (y - r - 1 >= 0 && y - r - 1 < h) sum -= t[(y - r - 1) * w + x];
                    if (y >= 0 && y < h) o[y * w + x] = sum;
                }
            }
            return o;
        }
        var bn = Box(num); var bd = Box(den);
        var result = new float[w * h];
        for (int i = 0; i < w * h; i++) result[i] = bd[i] > 0.5f ? bn[i] / bd[i] : 0;
        return result;
    }
}
