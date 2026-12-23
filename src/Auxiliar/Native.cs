using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace NinAuxiliar;

/// <summary>
/// Todas as chamadas diretas ao Windows ficam aqui, e todas são sobre a janela do próprio programa.
/// Ele não procura o jogo, não lê a tela, não abre outros processos e não envia teclas nem cliques.
/// </summary>
static class Native
{
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint h, int i, nint v);
    [DllImport("user32")] static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32")] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(nint h, int id);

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

    /// <summary>Pede ao Windows para avisar quando Ctrl+Shift+1 for apertado. O programa não vê nenhuma outra tecla.</summary>
    public static bool ListenShortcut(Window w, Action pressed)
    {
        const int Message = 0x0312;
        const uint Control = 2, Shift = 4, NoRepeat = 0x4000;
        nint h = Handle(w);
        HwndSource.FromHwnd(h)!.AddHook((nint _, int msg, nint id, nint _, ref bool handled) =>
        {
            if (msg == Message && id == 1) { handled = true; pressed(); }
            return IntPtr.Zero;
        });
        w.Closed += (_, _) => UnregisterHotKey(h, 1);
        return RegisterHotKey(h, 1, Control | Shift | NoRepeat, '1');
    }
}
