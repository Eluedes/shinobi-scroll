using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NinBossTimer.Core;

namespace NinBossTimer;

public sealed record GameWindow(nint Handle, string Title, string Class) { public override string ToString() => Title; }

/// <summary>
/// Todas as chamadas ao Windows ficam aqui. O programa só lista janelas e copia pixels da tela.
/// Não abre o processo do jogo, não lê a memória dele, não envia teclas ou cliques e não usa a rede.
/// </summary>
static class Native
{
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct Point2 { public int X, Y; }
    delegate bool EnumProc(nint h, nint p);

    [DllImport("user32")] static extern bool EnumWindows(EnumProc f, nint p);
    [DllImport("user32")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] static extern bool IsWindow(nint h);
    [DllImport("user32")] static extern bool IsIconic(nint h);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder s, int n);
    [DllImport("user32")] static extern bool GetClientRect(nint h, out Rect r);
    [DllImport("user32")] static extern bool ClientToScreen(nint h, ref Point2 p);
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] static extern nint GetDC(nint h);
    [DllImport("user32")] static extern int ReleaseDC(nint h, nint dc);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint h, int i, nint v);
    [DllImport("user32")] static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("gdi32")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32")] static extern nint CreateCompatibleBitmap(nint dc, int w, int h);
    [DllImport("gdi32")] static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32")] static extern bool DeleteObject(nint o);
    [DllImport("gdi32")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32")] static extern bool BitBlt(nint d, int x, int y, int w, int h, nint s, int sx, int sy, uint op);

    public static List<GameWindow> Windows()
    {
        var list = new List<GameWindow>();
        EnumWindows((h, _) =>
        {
            var sb = new StringBuilder(256);
            if (IsWindowVisible(h) && GetWindowText(h, sb, 256) > 0 && !sb.ToString().StartsWith("Nin Boss Timer"))
            {
                var cls = new StringBuilder(256);
                GetClassName(h, cls, 256);
                list.Add(new(h, sb.ToString(), cls.ToString()));
            }
            return true;
        }, 0);
        return list;
    }

    /// <summary>
    /// Acha o jogo pelo título da janela. Navegadores, Discord e pastas abertas também podem ter "Nin Online" no título e ficam de fora.
    /// </summary>
    public static GameWindow? FindGame(IEnumerable<GameWindow> windows, string chosenTitle) =>
        windows.FirstOrDefault(w => chosenTitle != "" && w.Title == chosenTitle)
        ?? windows.Where(w => !(w.Class.StartsWith("Chrome_WidgetWin") || w.Class is "MozillaWindowClass" or "CabinetWClass" or "ConsoleWindowClass" or "CASCADIA_HOSTING_WINDOW_CLASS" or "Notepad"))
            .Where(w => NameMatcher.Normalize(w.Title).StartsWith(NameMatcher.Normalize("Nin Online")))
            .OrderBy(w => w.Title.Length).FirstOrDefault();

    public static bool Exists(nint h) => IsWindow(h);
    public static bool InFront(nint h) => GetForegroundWindow() == h && !IsIconic(h);
    public static void BringToFront(nint h) => SetForegroundWindow(h);

    /// <summary>Área útil da janela, em pixels da tela.</summary>
    public static Int32Rect? ClientArea(nint h)
    {
        var p = new Point2();
        if (!GetClientRect(h, out var r) || r.R < 50 || r.B < 50 || !ClientToScreen(h, ref p)) return null;
        return new(p.X, p.Y, r.R, r.B);
    }

    public static BitmapSource? Capture(Int32Rect a)
    {
        nint screen = GetDC(0), dc = CreateCompatibleDC(screen), bmp = CreateCompatibleBitmap(screen, a.Width, a.Height), old = SelectObject(dc, bmp);
        try
        {
            if (!BitBlt(dc, 0, 0, a.Width, a.Height, screen, a.X, a.Y, 0x00CC0020)) return null;
            SelectObject(dc, old);
            var src = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            var fixedAlpha = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0);
            fixedAlpha.Freeze();
            return fixedAlpha;
        }
        finally { DeleteObject(bmp); DeleteDC(dc); ReleaseDC(0, screen); }
    }

    public static Pixels ToPixels(BitmapSource b)
    {
        var d = new byte[b.PixelWidth * b.PixelHeight * 4];
        b.CopyPixels(d, b.PixelWidth * 4, 0);
        return new(d, b.PixelWidth, b.PixelHeight);
    }

    /// <summary>Pop-up que não rouba o foco. Travado, os cliques passam direto para o jogo.</summary>
    public static void OverlayStyle(Window w, bool clickThrough)
    {
        const int ExStyle = -20;
        const long Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
        nint h = new WindowInteropHelper(w).Handle;
        long s = GetWindowLongPtr(h, ExStyle) | ToolWindow | NoActivate;
        SetWindowLongPtr(h, ExStyle, (nint)(clickThrough ? s | Transparent : s & ~Transparent));
    }

    public static void KeepOnTop(Window w) => SetWindowPos(new WindowInteropHelper(w).Handle, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    public static void Place(Window w, Int32Rect a) => SetWindowPos(new WindowInteropHelper(w).Handle, -1, a.X, a.Y, a.Width, a.Height, 0);
}
