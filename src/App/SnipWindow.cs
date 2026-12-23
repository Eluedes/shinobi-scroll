using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace NinBossTimer;

/// <summary>Mostra uma foto parada do jogo para a pessoa marcar um retângulo.</summary>
sealed class SnipWindow : Window
{
    readonly Rectangle box = new() { Stroke = Brushes.Yellow, StrokeThickness = 2, Fill = new SolidColorBrush(Color.FromArgb(30, 255, 255, 0)), Visibility = Visibility.Hidden };
    readonly Canvas canvas = new() { Background = Brushes.Transparent };
    Point? from;
    public Area? Selected { get; private set; }

    public SnipWindow(BitmapSource shot, Int32Rect screen, string hint)
    {
        Title = "Nin Boss Timer marcar";
        (WindowStyle, ResizeMode, Topmost, ShowInTaskbar, Cursor) = (WindowStyle.None, ResizeMode.NoResize, true, false, Cursors.Cross);
        var g = new Grid();
        g.Children.Add(new Image { Source = shot, Stretch = Stretch.Fill });
        canvas.Children.Add(box);
        g.Children.Add(canvas);
        g.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(220, 15, 15, 16)), Padding = new(14, 8, 14, 8), Margin = new(0, 0, 0, 24), CornerRadius = new(6), IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Child = new TextBlock { Text = hint, Foreground = Brushes.White, FontSize = 16 }
        });
        Content = g;
        SourceInitialized += (_, _) => Native.Place(this, screen);
        Loaded += (_, _) => { Native.Place(this, screen); Activate(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) DialogResult = false; };
        canvas.MouseLeftButtonDown += (_, e) => { from = e.GetPosition(canvas); canvas.CaptureMouse(); };
        canvas.MouseMove += (_, e) => { if (from is { } a) Draw(new Rect(a, e.GetPosition(canvas))); };
        canvas.MouseLeftButtonUp += (_, e) =>
        {
            if (from is not { } a) return;
            from = null;
            canvas.ReleaseMouseCapture();
            var r = Rect.Intersect(new Rect(a, e.GetPosition(canvas)), new Rect(canvas.RenderSize));
            if (r.IsEmpty || r.Width < 10 || r.Height < 6) return;
            Selected = new(r.X / canvas.ActualWidth, r.Y / canvas.ActualHeight, r.Width / canvas.ActualWidth, r.Height / canvas.ActualHeight);
            DialogResult = true;
        };
    }

    void Draw(Rect r)
    {
        box.Visibility = Visibility.Visible;
        Canvas.SetLeft(box, r.X);
        Canvas.SetTop(box, r.Y);
        (box.Width, box.Height) = (r.Width, r.Height);
    }
}
