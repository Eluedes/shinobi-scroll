using System.Windows;
using System.Windows.Threading;
using ShinobiScroll.Core;

namespace ShinobiScroll;

public partial class App : Application
{
    Mutex? only;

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
        void Check()
        {
            missing = Native.GameIsOpen() ? 0 : missing + 1;
            if (missing == 0 && !main.IsVisible) { wait.Hide(); main.Show(); }
            // Três faltas seguidas, para uma troca rápida de janela do jogo não esconder tudo.
            else if (missing > 0 && !wait.IsVisible && (missing >= 3 || !main.IsVisible)) { main.Hide(); wait.Show(); }
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) => Check();
        timer.Start();
        Check();
    }
}
