using System.Windows;

namespace NinAuxiliar;

public partial class WaitWindow : Window
{
    public WaitWindow()
    {
        InitializeComponent();
        Header.MouseLeftButtonDown += (_, _) => DragMove();
        CloseButton.Click += (_, _) => Application.Current.Shutdown();
    }
}
