namespace NinBossTimer.Core;

/// <summary>Imagem em BGRA, 4 bytes por pixel, sem preenchimento entre linhas.</summary>
public sealed record Pixels(byte[] Data, int Width, int Height)
{
    public (int R, int G, int B) At(int x, int y)
    {
        int i = (y * Width + x) * 4;
        return (Data[i + 2], Data[i + 1], Data[i]);
    }
}

/// <summary>Onde está a barra dentro da área marcada (frações de 0 a 1) e qual é a cor dela.</summary>
public sealed record BarSpec(double X, double Y, double W, double H, int R, int G, int B)
{
    public BarSpec() : this(0, 0, 0, 0, 0, 0, 0) { } // para ler do arquivo de configuração
}

public static class BarReader
{
    const int Tolerance = 48;

    /// <summary>Encontra a barra de HP cheia na área marcada: o maior trecho horizontal de cor viva e uniforme.</summary>
    public static BarSpec? Calibrate(Pixels img)
    {
        int bestLen = 0, bestX = 0, bestY = 0;
        (int R, int G, int B) bestColor = default;
        int gap = Math.Max(3, img.Width / 25);

        for (int y = 0; y < img.Height; y++)
            for (int x = 0; x < img.Width;)
            {
                var c = img.At(x, y);
                if (!Vivid(c)) { x++; continue; }
                int last = x;
                for (int k = x + 1; k < img.Width && k - last <= gap; k++)
                    if (Near(img.At(k, y), c, Tolerance)) last = k;
                int len = last - x + 1;
                if (len > bestLen) (bestLen, bestX, bestY, bestColor) = (len, x, y, c);
                x = last + 1;
            }

        if (bestLen < Math.Max(20, img.Width * 0.25)) return null;

        bool RowMatches(int y)
        {
            int n = 0;
            for (int x = bestX; x < bestX + bestLen; x++) if (Near(img.At(x, y), bestColor, Tolerance)) n++;
            return n >= bestLen * 0.5;
        }
        int top = bestY, bottom = bestY;
        while (top > 0 && RowMatches(top - 1)) top--;
        while (bottom < img.Height - 1 && RowMatches(bottom + 1)) bottom++;

        double w = img.Width, h = img.Height;
        return new BarSpec(bestX / w, top / h, bestLen / w, (bottom - top + 1) / h, bestColor.R, bestColor.G, bestColor.B);
    }

    /// <summary>Quanto da barra está preenchido, de 0 a 1. Zero também significa que a barra não está na tela.</summary>
    public static double Fill(Pixels img, BarSpec bar)
    {
        int x0 = (int)Math.Round(bar.X * img.Width), y0 = (int)Math.Round(bar.Y * img.Height);
        int w = Math.Min(img.Width - x0, (int)Math.Round(bar.W * img.Width));
        int h = Math.Min(img.Height - y0, Math.Max(1, (int)Math.Round(bar.H * img.Height)));
        if (w < 1 || h < 1) return 0;

        var color = (bar.R, bar.G, bar.B);
        var on = new bool[w];
        for (int x = 0; x < w; x++)
        {
            int n = 0;
            for (int y = 0; y < h; y++) if (Near(img.At(x0 + x, y0 + y), color, Tolerance)) n++;
            on[x] = n * 2 >= h;
        }

        // Letras sobre a barra (nome, "8500/8500") abrem falhas pequenas. Elas contam como preenchidas.
        int gap = Math.Max(3, w / 25), filled = 0, prev = -1;
        for (int x = 0; x < w; x++)
        {
            if (!on[x]) continue;
            filled += prev >= 0 && x - prev <= gap ? x - prev : 1;
            prev = x;
        }
        return filled / (double)w;
    }

    static bool Near((int R, int G, int B) a, (int R, int G, int B) b, int t) =>
        Math.Abs(a.R - b.R) <= t && Math.Abs(a.G - b.G) <= t && Math.Abs(a.B - b.B) <= t;

    static bool Vivid((int R, int G, int B) c)
    {
        int max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
        return max >= 90 && max - min >= 70;
    }
}
