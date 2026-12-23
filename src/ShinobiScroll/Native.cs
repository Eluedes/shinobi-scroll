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
    [DllImport("user32")] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(nint h, int id);

    delegate bool EachWindow(nint h, nint p);
    [DllImport("user32")] static extern bool EnumWindows(EachWindow f, nint p);
    [DllImport("user32")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, StringBuilder s, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder s, int n);

    /// <summary>Procura "Nin Online" no título das janelas abertas. Navegador, Discord, pasta e terminal com esse nome não contam.</summary>
    public static bool GameIsOpen()
    {
        bool found = false;
        EnumWindows((h, _) =>
        {
            var text = new StringBuilder(64);
            if (!IsWindowVisible(h) || GetWindowText(h, text, 64) == 0 || !text.ToString().StartsWith("Nin Online", StringComparison.OrdinalIgnoreCase)) return true;
            var kind = new StringBuilder(64);
            GetClassName(h, kind, 64);
            string k = kind.ToString();
            found = !(k.StartsWith("Chrome_WidgetWin") || k is "MozillaWindowClass" or "CabinetWClass" or "ConsoleWindowClass" or "CASCADIA_HOSTING_WINDOW_CLASS" or "Notepad");
            return !found;
        }, IntPtr.Zero);
        return found;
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
