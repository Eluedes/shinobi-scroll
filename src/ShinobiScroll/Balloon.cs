using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace ShinobiScroll;

/// <summary>
/// Balão discreto que aparece sobre o jogo quando um boss está perto de nascer e o programa está na bandeja.
/// Fica sempre no topo, não rouba o foco do jogo e, ao ser clicado, pede para reabrir o programa.
/// </summary>
sealed class Balloon : Window
{
    readonly Image pic = new() { Width = 46, Height = 46, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock name = new() { FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 170 };
    readonly TextBlock time = new() { FontWeight = FontWeights.Bold, FontSize = 26, Foreground = new SolidColorBrush(Color.FromRgb(0xF3, 0xC6, 0x5A)) };

    public event Action? Clicked;

    public Balloon()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Cursor = Cursors.Hand;
        Title = "Shinobi Scroll";
        RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);

        name.Effect = new DropShadowEffect { ShadowDepth = 1, BlurRadius = 3, Opacity = .9, Color = Colors.Black };
        time.Effect = new DropShadowEffect { ShadowDepth = 1, BlurRadius = 3, Opacity = .9, Color = Colors.Black };

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0), Children = { name, time } };
        var inner = new Border
        {
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x1A, 0x20, 0x16)),
            Padding = new Thickness(10, 7, 14, 7),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { pic, texts } },
        };
        Content = new Border
        {
            CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(Color.FromRgb(0x3B, 0x20, 0x08)), // mesma madeira da moldura
            Padding = new Thickness(3),
            Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 12, Opacity = .8, Color = Colors.Black },
            Child = inner,
        };

        MouseLeftButtonDown += (_, _) => Clicked?.Invoke();
        SourceInitialized += (_, _) => Native.CanTakeFocus(this, false); // não tira o teclado do jogo
    }

    public void SetBoss(string bossName) => name.Text = bossName;
    public void SetTime(string text) => time.Text = text;
    public void SetImage(BitmapImage? img)
    {
        pic.Source = img;
        pic.Visibility = img == null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Coloca o balão no alto, no centro da área de trabalho, por cima do jogo.</summary>
    public void Place()
    {
        var area = SystemParameters.WorkArea;
        double w = ActualWidth > 0 ? ActualWidth : Width;
        Left = area.Left + (area.Width - (double.IsNaN(w) ? 240 : w)) / 2;
        Top = area.Top + 24;
    }
}
