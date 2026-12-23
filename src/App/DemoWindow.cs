using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NinBossTimer;

/// <summary>Um jogo falso, com uma barra de HP grande e o nome do boss, para testar sem abrir o Nin Online.</summary>
sealed class DemoWindow : Window
{
    const double W = 900, H = 520;
    public static readonly Area BarArea = new(0.18, 0.04, 0.64, 0.15);
    readonly Border hp = new() { Background = new SolidColorBrush(Color.FromRgb(205, 32, 38)), Width = 540, Height = 22, HorizontalAlignment = HorizontalAlignment.Left };
    readonly StackPanel bar = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    DateTime start;

    public DemoWindow()
    {
        Title = "Simulação de luta";
        (Width, Height, ResizeMode, FontFamily) = (W + 16, H + 39, ResizeMode.CanMinimize, new FontFamily("Segoe UI"));
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var c = new Canvas { Width = W, Height = H, Background = new SolidColorBrush(Color.FromRgb(77, 107, 67)) };
        bar.Children.Add(new TextBlock { Text = "Gafuki", FontSize = 26, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
        bar.Children.Add(new Border { BorderBrush = Brushes.Black, BorderThickness = new(2), Background = new SolidColorBrush(Color.FromRgb(38, 22, 22)), Width = 544, Child = hp });
        Canvas.SetLeft(bar, 178);
        Canvas.SetTop(bar, 24);
        c.Children.Add(bar);
        Content = new Viewbox { Stretch = Stretch.Fill, Child = c };
        timer.Tick += (_, _) =>
        {
            double left = 1 - (DateTime.UtcNow - start).TotalSeconds / 8;
            hp.Width = Math.Max(0, 540 * left);
            if (left <= 0) { bar.Visibility = Visibility.Hidden; timer.Stop(); }
        };
        Closed += (_, _) => timer.Stop();
    }

    public void Fight() { start = DateTime.UtcNow; timer.Start(); }
}
