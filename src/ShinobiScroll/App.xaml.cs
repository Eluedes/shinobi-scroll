using System.Windows;
using System.Windows.Threading;
using Timer = System.Threading.Timer;
using ShinobiScroll.Core;

namespace ShinobiScroll;

public partial class App : Application
{
    Mutex? only;
    Timer? watch;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        only = new Mutex(true, "ShinobiScroll", out bool first);
        if (!first) { L.Use(null); MessageBox.Show(L.T("O programa já está aberto.", "The program is already open.", "El programa ya está abierto."), (string)FindResource("AppName")); Shutdown(); return; }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var main = new MainWindow();
        var wait = new WaitWindow();
        main.Closed += (_, _) => Shutdown();
        wait.Closed += (_, _) => Shutdown();
        MainWindow = main;

        // A janela só aparece com o jogo aberto. Se ele fechar, o programa volta a esperar.
        int missing = 0;
        void Apply(bool open)
        {
            missing = open ? 0 : missing + 1;
            if (main.InTray) return; // o usuário minimizou para a bandeja: não reabre nem troca as janelas sozinho
            if (missing == 0 && !main.IsVisible) { wait.Hide(); main.Show(); }
            // Três faltas seguidas, para uma troca rápida de janela do jogo não esconder tudo.
            else if (missing > 0 && !wait.IsVisible && (missing >= 3 || !main.IsVisible)) { main.Hide(); wait.Show(); }
        }
        // A procura roda fora da thread da janela: mesmo se o desenho da tela estiver ocupado, o aviso de fechado aparece.
        watch = new Timer(_ =>
        {
            try { bool open = Native.GameIsOpen(); Dispatcher.Invoke(() => Apply(open), DispatcherPriority.Send); }
            catch (Exception) { } // durante o fechamento, o Dispatcher recusa; não faz mal
        }, null, TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }
}
