using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace NinBossTimer;

/// <summary>Leitura de texto feita pelo próprio Windows, no computador do jogador. Português e inglês usam o mesmo alfabeto.</summary>
sealed class Ocr
{
    readonly OcrEngine? engine;

    public Ocr()
    {
        try
        {
            engine = OcrEngine.TryCreateFromUserProfileLanguages()
                ?? OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault(e => e is not null);
        }
        catch (Exception) { engine = null; } // Windows sem o componente de leitura
    }

    public bool Available => engine is not null;

    public async Task<string> Read(BitmapSource img)
    {
        if (engine is null) return "";
        double k = Math.Clamp(120.0 / img.PixelHeight, 1, 4); // letras pequenas são lidas melhor ampliadas
        k = Math.Min(k, OcrEngine.MaxImageDimension / (double)Math.Max(img.PixelWidth, img.PixelHeight));
        var big = new FormatConvertedBitmap(new TransformedBitmap(img, new ScaleTransform(k, k)), PixelFormats.Bgra32, null, 0);
        var px = Native.ToPixels(big);
        using var soft = SoftwareBitmap.CreateCopyFromBuffer(px.Data.AsBuffer(), BitmapPixelFormat.Bgra8, px.Width, px.Height, BitmapAlphaMode.Ignore);
        var result = await engine.RecognizeAsync(soft);
        return string.Join('\n', result.Lines.Select(l => l.Text));
    }
}
