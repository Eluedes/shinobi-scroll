using System.Windows;

namespace NinAuxiliar;

public partial class App : Application
{
    Mutex? only;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        only = new Mutex(true, "NinAuxiliar", out bool first);
        if (!first) { MessageBox.Show("O Nin Auxiliar já está aberto.", "Nin Auxiliar"); Shutdown(); return; }
        new MainWindow().Show();
    }
}
