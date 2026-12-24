using System.Windows;

namespace ShinobiScroll;

public partial class UpdateWindow : Window
{
    public UpdateWindow(string status)
    {
        InitializeComponent();
        Status.Text = status;
    }

    /// <summary>Troca o texto mostrado durante a atualização.</summary>
    public void Say(string status) => Status.Text = status;

    /// <summary>Estado final: para a barra e mostra a mensagem de concluído.</summary>
    public void Done(string status) { Status.Text = status; Bar.IsIndeterminate = false; Bar.Value = Bar.Maximum; }
}
