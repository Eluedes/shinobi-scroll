using System.Windows;
using ShinobiScroll.Core;

namespace ShinobiScroll;

public partial class WaitWindow : Window
{
    public WaitWindow()
    {
        InitializeComponent();
        Header.MouseLeftButtonDown += (_, _) => DragMove();
        CloseButton.Click += (_, _) => Application.Current.Shutdown();
        IsVisibleChanged += (_, _) => // o idioma pode ter mudado desde a última vez
        {
            Waiting.Text = L.T("Esperando o Nin Online abrir", "Waiting for Nin Online to open", "Esperando a que abra Nin Online");
            WaitingHint.Text = L.T("Abra o jogo e a janela aparece sozinha.", "Open the game and the window shows up by itself.", "Abre el juego y la ventana aparece sola.");
            CloseButton.ToolTip = L.T("Fechar", "Close", "Cerrar");
        };
    }
}
