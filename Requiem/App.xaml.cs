using System.Windows;
using Requiem.ViewModels;
using Requiem.Views;

namespace Requiem;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var player = new PlayerViewModel();
        var window = new MainWindow { DataContext = player };

        MainWindow = window;
        Exit += (_, _) => player.Dispose();
        window.Show();
    }
}
