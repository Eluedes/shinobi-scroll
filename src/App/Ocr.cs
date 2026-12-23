using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace NinBossTimer;

/// <summary>Leitura de texto feita pelo próprio Windows, no computador do jogador. Português e inglês usam o mesmo alfabeto.</summary>
sealed class Ocr
{
    readonly Func<BitmapSource, Task<string>>? read;

    public Ocr()
    {
        try { read = Reader.Create(); }
        catch (Exception) { read = null; } // Windows sem o componente de leitura
    }

    public bool Available => read is not null;
    public Task<string> Read(BitmapSource img) => read is null ? Task.FromResult("") : read(img);

    /// <summary>Separado para que a falta do componente vire um aviso, e não um erro ao abrir.</summary>
    static class Reader
    {
        public static Func<BitmapSource, Task<string>>? Create()
        {
            var engine = OcrEngine.TryCreateFromUserProfileLanguages()
                ?? OcrEngine.AvailableRecognizerLanguages.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault(e => e is not null);
            return engine is null ? null : img => Read(engine, img);
        }

        static async Task<string> Read(OcrEngine engine, BitmapSource img)
        {
            double k = Math.Max(1, Math.Min(4, 120.0 / img.PixelHeight)); // letras pequenas são lidas melhor ampliadas
            k = Math.Min(k, OcrEngine.MaxImageDimension / (double)Math.Max(img.PixelWidth, img.PixelHeight));
            var big = new FormatConvertedBitmap(new TransformedBitmap(img, new ScaleTransform(k, k)), PixelFormats.Bgra32, null, 0);
            var px = Native.ToPixels(big);
            using var soft = SoftwareBitmap.CreateCopyFromBuffer(px.Data.AsBuffer(), BitmapPixelFormat.Bgra8, px.Width, px.Height, BitmapAlphaMode.Ignore);
            var result = await engine.RecognizeAsync(soft);
            return string.Join("\n", result.Lines.Select(l => l.Text));
        }
    }
}
