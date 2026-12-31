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
        // Acabou de se atualizar: dá um tempo para a versão antiga terminar de fechar antes de assumir.
        if (!first && Array.IndexOf(e.Args, "--atualizado") >= 0)
            for (int i = 0; i < 25 && !first; i++) { only.Dispose(); Thread.Sleep(200); only = new Mutex(true, "ShinobiScroll", out first); }
        if (!first) { L.Use(null); MessageBox.Show(L.T("O programa já está aberto.", "The program is already open.", "El programa ya está abierto."), (string)FindResource("AppName")); Shutdown(); return; }
        Atualizar.LimparSobra(); // apaga a sobra .old de uma atualização anterior, se houver

        // Acabou de atualizar: um splash rápido de "Pronto!" para não dar a sensação de "fechou e abriu do nada".
        if (Array.IndexOf(e.Args, "--atualizado") >= 0)
        {
            L.Use(Settings.Load().Language);
            var done = new UpdateWindow("");
            done.Done(L.T("Pronto! Atualizado para a nova versão.", "Done! Updated to the new version.", "¡Listo! Actualizado a la nueva versión."));
            done.Show();
            var splash = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
            splash.Tick += (s, _) => { ((DispatcherTimer)s!).Stop(); try { done.Close(); } catch (Exception) { } };
            splash.Start();
        }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Tema.Aplicar(Resources); // tema sazonal (ex.: Natal) antes de montar a janela; sem tema, visual padrão
        var main = new MainWindow();
        var wait = new WaitWindow();
        main.Closed += (_, _) => Shutdown();
        wait.Closed += (_, _) => Shutdown();
        MainWindow = main;

        // O programa só aparece com a janela do jogo DE FATO aberta. Minimizado = some tudo (só volta quando o jogo reaparece);
        // fechado = mostra a janelinha de espera, para a pessoa saber que o programa está rodando.
        int missing = 0;
        // "ativo" = o jogo está em primeiro plano OU a pessoa está no próprio programa (mexendo no menu/busca).
        // O programa só aparece quando o jogo está DE FATO na tela; some quando a pessoa sai para outra janela, mesmo sem minimizar.
        void Apply(Native.GameWin g, bool active)
        {
            if (main.InTray) { main.SyncPip(active); return; } // botão flutuante: só aparece quando o jogo está na frente
            if (g == Native.GameWin.Open && active)
            {
                missing = 0;
                if (!main.IsVisible) { wait.Hide(); main.Show(); }
            }
            else if (g == Native.GameWin.Closed)
            {
                // Fechado: a janela sumiu. Espera três faltas (troca rápida não esconde tudo) e mostra a janelinha de espera.
                missing++;
                if (missing >= 3 || !main.IsVisible) { main.Hide(); if (!wait.IsVisible) wait.Show(); }
            }
            else // Minimizado, ou aberto mas em segundo plano (alt-tab/outra janela): some TUDO na hora, sem janelinha de espera.
            {
                missing = 0;
                main.Hide();
                wait.Hide();
            }
        }
        // A procura roda fora da thread da janela: mesmo se o desenho da tela estiver ocupado, o aviso de fechado aparece.
        watch = new Timer(_ =>
        {
            try { var g = Native.GamePresence(); bool active = Native.GameForeground() || Native.OwnWindowForeground(); Dispatcher.Invoke(() => Apply(g, active), DispatcherPriority.Send); }
            catch (Exception) { } // durante o fechamento, o Dispatcher recusa; não faz mal
        }, null, TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }
}
