using System.Windows;
using Requiem.Views;

namespace Requiem;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        new MainWindow().Show();
    }
}
