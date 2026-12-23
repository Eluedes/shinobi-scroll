using System.Globalization;
using System.Windows;
using System.Windows.Markup;

namespace NinBossTimer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Números no formato do Windows da pessoa: em português, 7,5 minutos se escreve com vírgula.
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));
        var w = new MainWindow();
        MainWindow = w;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        w.Show();
        if (e.Args.Contains("--simular")) w.StartDemo();
    }
}
