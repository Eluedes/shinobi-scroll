using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace ShinobiScroll;

/// <summary>
/// Botãozinho flutuante que aparece quando o programa é minimizado (em vez de ir para a bandeja).
/// Fica sempre no topo, semitransparente e discreto; acende ao passar o mouse. Pode ser arrastado
/// para qualquer canto e lembra onde foi deixado. Um clique reabre o programa; não rouba o foco do jogo.
/// </summary>
sealed class FloatingPip : Window
{
    const double Apagado = 0.5; // opacidade quando o mouse não está em cima
    const double Lado = 42;     // tamanho do botão

    public event Action? Clicked;
    public event Action<double, double>? Moved; // avisa a nova posição ao soltar

    bool pressing, moved;
    Point startCursor;             // cursor (em DIP) quando apertou
    double startLeft, startTop;

    public FloatingPip()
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
        Opacity = Apagado;
        Title = "Shinobi Scroll";
        ToolTip = "Shinobi Scroll";

        var pic = new Image { Width = 24, Height = 24, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
        try
        {
            using var s = Application.GetResourceStream(new Uri("icone.ico", UriKind.Relative))?.Stream;
            if (s != null)
            {
                var img = new BitmapImage();
                img.BeginInit();
                img.StreamSource = s;
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.EndInit();
                pic.Source = img;
            }
        }
        catch (Exception) { }

        Content = new Border
        {
            Width = Lado,
            Height = Lado,
            CornerRadius = new CornerRadius(Lado / 2),
            Background = new SolidColorBrush(Color.FromRgb(0x3B, 0x20, 0x08)),  // madeira da moldura
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xC9, 0xA2, 0x27)), // dourado
            BorderThickness = new Thickness(2),
            Effect = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 10, Opacity = .8, Color = Colors.Black },
            Child = pic,
        };

        MouseEnter += (_, _) => { if (!pressing) Opacity = 1; };
        MouseLeave += (_, _) => { if (!pressing) Opacity = Apagado; };
        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += OnUp;
        SourceInitialized += (_, _) => Native.CanTakeFocus(this, false); // não tira o teclado do jogo
    }

    // Arraste manual (sem DragMove, que no caminho de clique rápido às vezes engole o clique):
    // aperta e segura => move a janela; apertar e soltar sem mover => clique (reabrir).
    void OnDown(object sender, MouseButtonEventArgs e)
    {
        startCursor = CursorDip();
        startLeft = Left; startTop = Top;
        pressing = true; moved = false;
        CaptureMouse();
    }

    void OnMove(object sender, MouseEventArgs e)
    {
        if (!pressing) return;
        var c = CursorDip();
        double dx = c.X - startCursor.X, dy = c.Y - startCursor.Y;
        if (!moved && Math.Abs(dx) + Math.Abs(dy) > 4) moved = true;
        if (moved) { Left = startLeft + dx; Top = startTop + dy; }
    }

    void OnUp(object sender, MouseButtonEventArgs e)
    {
        if (!pressing) return;
        pressing = false;
        ReleaseMouseCapture();
        if (moved) { var (ox, oy) = OffsetFromGame(); Moved?.Invoke(ox, oy); }
        else Clicked?.Invoke();
        if (!IsMouseOver) Opacity = Apagado;
    }

    // Cursor na tela convertido para as unidades da janela (DIP), para acertar em telas com escala.
    Point CursorDip()
    {
        var dev = Native.CursorDevice();
        var src = PresentationSource.FromVisual(this);
        return src?.CompositionTarget != null ? src.CompositionTarget.TransformFromDevice.Transform(dev) : dev;
    }

    /// <summary>
    /// Posiciona o botão ANCORADO na janela do Nin Online (quem não joga em tela cheia tem a janela num pedaço da tela).
    /// offX/offY é o deslocamento, salvo, a partir do canto superior-esquerdo do jogo; NaN usa o canto inferior-direito do jogo.
    /// Sem o jogo aberto, cai no canto inferior-direito da área de trabalho.
    /// </summary>
    public void Place(double offX, double offY)
    {
        var g = GameRectDip();
        if (g is { } r && r.Width > Lado && r.Height > Lado)
        {
            if (double.IsNaN(offX) || double.IsNaN(offY)) { offX = r.Width - Lado - 12; offY = r.Height - Lado - 12; }
            Left = Math.Max(r.Left, Math.Min(r.Left + offX, r.Right - Lado)); // mantém dentro da janela do jogo
            Top = Math.Max(r.Top, Math.Min(r.Top + offY, r.Bottom - Lado));
        }
        else
        {
            // Sem o jogo aberto: canto inferior-direito da área de trabalho (ou da tela, se a área vier vazia).
            var area = SystemParameters.WorkArea;
            double right = area.Width > Lado ? area.Right : SystemParameters.PrimaryScreenWidth;
            double bottom = area.Height > Lado ? area.Bottom : SystemParameters.PrimaryScreenHeight;
            Left = right - Lado - 16;
            Top = bottom - Lado - 16;
        }
    }

    // Deslocamento atual do botão a partir do canto da janela do jogo (para lembrar a posição relativa ao jogo).
    (double x, double y) OffsetFromGame()
    {
        var g = GameRectDip();
        return g is { } r ? (Left - r.Left, Top - r.Top) : (double.NaN, double.NaN);
    }

    // Retângulo da janela do jogo convertido para as unidades da janela (DIP).
    Rect? GameRectDip()
    {
        if (Native.GameRect() is not { } r) return null;
        var src = PresentationSource.FromVisual(this);
        if (src?.CompositionTarget == null) return r;
        var m = src.CompositionTarget.TransformFromDevice;
        var tl = m.Transform(new Point(r.Left, r.Top));
        var br = m.Transform(new Point(r.Right, r.Bottom));
        var dip = new Rect(tl, br);
        return dip.Width > 1 && dip.Height > 1 ? dip : r; // se a conversão vier degenerada, usa os pixels crus (DPI 100%)
    }
}
