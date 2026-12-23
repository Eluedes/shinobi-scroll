using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NinBossTimer;
using NinBossTimer.Core;
using Xunit;

/// <summary>Confere a leitura de nomes com o leitor de texto real do Windows. Só roda no Windows.</summary>
public class OcrTests
{
    static readonly Boss[] Bosses = [new() { Name = "Gafuki" }, new() { Name = "Rat Kage" }, new() { Name = "Dark Monkey King", OtherNames = "Rei Macaco Negro" }];

    [Theory]
    [InlineData("Gafuki", "Gafuki")]
    [InlineData("Rat Kage", "Rat Kage")]
    [InlineData("Dark Monkey King", "Dark Monkey King")]
    [InlineData("Rei Macaco Negro", "Dark Monkey King")]
    public async Task ReadsBossName(string onScreen, string expected)
    {
        var ocr = new Ocr();
        Assert.True(ocr.Available, "Windows sem idioma de OCR instalado");
        string text = await ocr.Read(Draw(onScreen));
        Assert.Equal(expected, NameMatcher.Find(text, Bosses)?.Name);
    }

    static BitmapSource Draw(string name)
    {
        BitmapSource? result = null;
        var t = new Thread(() =>
        {
            var v = new DrawingVisual();
            using (var d = v.RenderOpen())
            {
                d.DrawRectangle(new SolidColorBrush(Color.FromRgb(77, 107, 67)), null, new Rect(0, 0, 580, 80));
                var text = new FormattedText(name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 26, Brushes.White, 1);
                d.DrawText(text, new Point(290 - text.Width / 2, 4));
                d.DrawRectangle(Brushes.Firebrick, new Pen(Brushes.Black, 2), new Rect(20, 46, 540, 22));
            }
            var b = new RenderTargetBitmap(580, 80, 96, 96, PixelFormats.Pbgra32);
            b.Render(v);
            b.Freeze();
            result = b;
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        return result!;
    }
}
