using System.IO;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Requiem.Data;
using Requiem.Services;
using Requiem.ViewModels;
using Requiem.Views;

namespace Requiem;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var baseDirectory = AppContext.BaseDirectory;
        var dbPath = Path.Combine(baseDirectory, "requiem.db");
        var db = OpenDatabase(dbPath);

        var library = new PlaylistService(db);
        var history = new HistoryService(db);
        var settings = new SettingsService(Path.Combine(baseDirectory, "settings.json"));
        var playlist = new PlaylistViewModel(library, new TagService(), settings);
        var player = new PlayerViewModel(playlist, library, history);

        var window = new MainWindow { DataContext = player };

        MainWindow = window;
        Exit += (_, _) =>
        {
            player.Dispose();
            db.Dispose();
        };

        window.Show();
    }

    private static AppDbContext OpenDatabase(string path)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={path};Foreign Keys=True")
            .Options;

        var context = new AppDbContext(options);

        try
        {
            context.Database.EnsureCreated();
        }
        catch (Exception)
        {
            context.Dispose();

            try
            {
                File.Delete(path);
            }
            catch (Exception)
            {
            }

            context = new AppDbContext(options);
            context.Database.EnsureCreated();

            MessageBox.Show(
                "Файл базы данных повреждён. Создана новая пустая база.",
                "Requiem",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        return context;
    }
}
