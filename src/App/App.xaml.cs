using System.Windows;

namespace NinBossTimer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var w = new MainWindow();
        MainWindow = w;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        w.Show();
        if (e.Args.Contains("--simular")) w.StartDemo();
    }
}
