using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using NinBossTimer.Core;

namespace NinBossTimer;

/// <summary>O pop-up sobre o jogo: imagem do boss, nome e quanto falta para renascer.</summary>
public partial class OverlayWindow : Window
{
    readonly Dictionary<string, ImageSource?> images = [];
    readonly SolidColorBrush back = new(Color.FromArgb(140, 15, 15, 16));
    bool movable;

    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => Native.OverlayStyle(this, true);
        MouseLeftButtonDown += (_, _) => { if (movable) DragMove(); };
    }

    public void SetOpacity(double v) => back.Color = Color.FromArgb((byte)(v * 255), 15, 15, 16);
    public void SetMovable(bool v) { movable = v; if (IsLoaded) Native.OverlayStyle(this, !v); }
    public void ForgetImages() => images.Clear();

    public static string Describe(RespawnTimer t, DateTime now) =>
        t.Left(now) is not { } left ? "morto há " + Clock(now - t.DiedAt) : left <= TimeSpan.Zero ? "já pode ter renascido" : "renasce em " + Clock(left);

    static string Clock(TimeSpan t) { int s = Math.Max(0, (int)Math.Ceiling(t.TotalSeconds)); return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}"; }

    public void Show(List<RespawnTimer> timers, DateTime now)
    {
        Cards.Children.Clear();
        if (timers.Count == 0 && movable) Cards.Children.Add(Card("Exemplo", "Arraste para posicionar", "00:00", "", 0, false));
        foreach (var t in timers.Take(5))
        {
            var left = t.Left(now);
            string label = left is null ? "Morto há (sem tempo de respawn)" : left <= TimeSpan.Zero ? "Já pode ter renascido" : "Renasce em";
            double progress = left is { } l && t.Minutes is > 0 and { } m ? 1 - Math.Max(0, Math.Min(1, l.TotalMinutes / m)) : 0;
            Cards.Children.Add(Card(t.Boss, t.Shown == "" ? t.Boss : t.Shown, Clock(left is null ? now - t.DiedAt : left.Value), label, progress, left <= TimeSpan.Zero));
        }
        if (timers.Count > 0 && IsLoaded) Native.KeepOnTop(this);
    }

    ImageSource? Portrait(string boss)
    {
        if (images.TryGetValue(boss, out var img)) return img;
        try
        {
            using var f = File.OpenRead(Settings.ImagePath(boss));
            img = BitmapFrame.Create(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
        catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException) { }
        return images[boss] = img;
    }

    Border Card(string boss, string name, string clock, string label, double progress, bool back)
    {
        Effect Shadow() => new DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Color = Colors.Black };
        TextBlock Text(string s, double size, FontWeight w) => new() { Text = s, FontSize = size, FontWeight = w, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, Effect = Shadow() };
        var accent = new SolidColorBrush(back ? Color.FromRgb(143, 199, 160) : Color.FromRgb(226, 85, 61));

        UIElement face = Portrait(boss) is { } img
            ? new Image { Source = img, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            : new TextBlock { Text = name.Substring(0, 1).ToUpper(), FontSize = 30, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var frame = new Border { Width = 64, Height = 64, Background = new SolidColorBrush(Color.FromArgb(90, 226, 85, 61)), ClipToBounds = true, Child = face, Margin = new(0, 0, 12, 0) };

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = 190 };
        info.Children.Add(Text(name, 15, FontWeights.SemiBold));
        if (label != "") info.Children.Add(Text(label, 12, FontWeights.Normal));
        if (!back) info.Children.Add(Text(clock, 26, FontWeights.Bold));
        info.Children.Add(new Border { Height = 3, Margin = new(0, 4, 0, 0), Background = accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 190 * progress });

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(frame);
        row.Children.Add(info);
        return new Border { Background = this.back, CornerRadius = new(8), Padding = new(10), Margin = new(0, 0, 0, 6), Child = row };
    }
}
