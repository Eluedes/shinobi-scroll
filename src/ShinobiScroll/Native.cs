using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace ShinobiScroll;

/// <summary>
/// Todas as chamadas diretas ao Windows ficam aqui. Sobre o jogo, o programa só olha se existe uma janela aberta com o nome dele.
/// Ele não lê a tela, não abre o processo do jogo, não lê a memória dele e não envia teclas nem cliques.
/// </summary>
static class Native
{
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint h, int i, nint v);
    [DllImport("user32")] static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32")] static extern bool GetCursorPos(out POINTL p);
    [StructLayout(LayoutKind.Sequential)] struct POINTL { public int X, Y; }
    /// <summary>Posição do cursor na tela, em pixels do dispositivo. Usada só para arrastar o botão flutuante.</summary>
    public static Point CursorDevice() { GetCursorPos(out var p); return new Point(p.X, p.Y); }

    [DllImport("user32")] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(nint h, int id);

    delegate bool EachWindow(nint h, nint p);
    [DllImport("user32")] static extern bool EnumWindows(EachWindow f, nint p);
    [DllImport("user32")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] static extern bool IsIconic(nint h); // janela minimizada
    [DllImport("user32")] static extern nint GetForegroundWindow(); // janela em primeiro plano
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder s, int n);

    [DllImport("user32")] static extern bool GetWindowRect(nint h, out RECTL r);
    [StructLayout(LayoutKind.Sequential)] struct RECTL { public int Left, Top, Right, Bottom; }

    /// <summary>Acha a janela "Nin Online" aberta. Navegador, Discord, pasta e terminal com esse nome não contam.</summary>
    static nint GameWindow()
    {
        nint hit = 0;
        EnumWindows((h, _) =>
        {
            var text = new StringBuilder(64);
            if (!IsWindowVisible(h) || GetWindowText(h, text, 64) == 0 || !text.ToString().StartsWith("Nin Online", StringComparison.OrdinalIgnoreCase)) return true;
            var kind = new StringBuilder(64);
            GetClassName(h, kind, 64);
            string k = kind.ToString();
            if (k.StartsWith("Chrome_WidgetWin") || k is "MozillaWindowClass" or "CabinetWClass" or "ConsoleWindowClass" or "CASCADIA_HOSTING_WINDOW_CLASS" or "Notepad") return true;
            hit = h;
            return false;
        }, IntPtr.Zero);
        return hit;
    }

    /// <summary>Estado da janela do jogo: fechada (não existe), minimizada (existe mas recolhida) ou aberta (de fato na tela).</summary>
    public enum GameWin { Closed, Minimized, Open }

    public static GameWin GamePresence()
    {
        nint h = GameWindow();
        if (h == 0) return GameWin.Closed;
        return IsIconic(h) ? GameWin.Minimized : GameWin.Open;
    }

    public static bool GameIsOpen() => GamePresence() == GameWin.Open;

    /// <summary>Verdadeiro só quando a janela do jogo existe, não está minimizada e é a janela em primeiro plano (ativa). Usado para esconder o botão flutuante quando a pessoa sai do jogo sem minimizá-lo.</summary>
    public static bool GameForeground()
    {
        nint h = GameWindow();
        return h != 0 && !IsIconic(h) && GetForegroundWindow() == h;
    }

    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);

    /// <summary>Verdadeiro quando a janela em primeiro plano pertence ao PRÓPRIO programa (a pessoa está usando o menu, a busca etc.). Assim o menu não some enquanto ela mexe nele.</summary>
    public static bool OwnWindowForeground()
    {
        nint f = GetForegroundWindow();
        if (f == 0) return false;
        GetWindowThreadProcessId(f, out uint pid);
        return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    }

    /// <summary>Retângulo da janela do jogo (em pixels do dispositivo), ou null se não estiver aberta/minimizada. Usado para ancorar o botão flutuante.</summary>
    public static Rect? GameRect()
    {
        nint h = GameWindow();
        if (h == 0 || IsIconic(h) || !GetWindowRect(h, out var r)) return null;
        double w = r.Right - r.Left, hh = r.Bottom - r.Top;
        if (w <= 0 || hh <= 0) return null;
        return new Rect(r.Left, r.Top, w, hh);
    }

    static nint Handle(Window w) => new WindowInteropHelper(w).Handle;

    /// <summary>Sem foco, um clique em Matei não tira o teclado do jogo. A pesquisa liga o foco só enquanto a pessoa digita.</summary>
    public static void CanTakeFocus(Window w, bool yes)
    {
        const int ExStyle = -20;
        const long NoActivate = 0x08000000;
        long s = GetWindowLongPtr(Handle(w), ExStyle);
        SetWindowLongPtr(Handle(w), ExStyle, (nint)(yes ? s & ~NoActivate : s | NoActivate));
    }

    public static void KeepOnTop(Window w) => SetWindowPos(Handle(w), -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);

    /// <summary>
    /// Pede ao Windows para avisar quando o atalho escolhido for apertado. O programa não vê nenhuma outra tecla:
    /// só esta combinação, e só enquanto estiver registrada. ListenShortcut prepara o aviso uma vez; UseShortcut troca a combinação.
    /// </summary>
    public static void ListenShortcut(Window w, Action pressed)
    {
        const int Message = 0x0312;
        nint h = Handle(w);
        HwndSource.FromHwnd(h)!.AddHook((nint _, int msg, nint id, nint _, ref bool handled) =>
        {
            if (msg == Message && id == 1) { handled = true; pressed(); }
            return IntPtr.Zero;
        });
        w.Closed += (_, _) => UnregisterHotKey(h, 1);
    }

    /// <summary>Troca a combinação do atalho. Devolve false se outra combinação já estiver em uso por outro programa.</summary>
    public static bool UseShortcut(Window w, uint modifiers, uint key)
    {
        const uint NoRepeat = 0x4000;
        nint h = Handle(w);
        UnregisterHotKey(h, 1);
        return RegisterHotKey(h, 1, modifiers | NoRepeat, key);
    }

    /// <summary>Solta o atalho enquanto a pessoa escolhe uma combinação nova, para o atalho antigo não disparar no meio.</summary>
    public static void StopShortcut(Window w) => UnregisterHotKey(Handle(w), 1);
}
