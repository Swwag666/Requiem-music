using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Requiem.Models;
using Requiem.ViewModels;

namespace Requiem.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void TracksGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not PlayerViewModel player)
        {
            return;
        }

        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);

        if (row?.Item is Track track)
        {
            player.Play(track);
        }
    }

    private void PositionSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PlayerViewModel player)
        {
            player.IsSeeking = true;
        }
    }

    private void PositionSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PlayerViewModel player)
        {
            player.IsSeeking = false;
            player.Seek(PositionSlider.Value);
        }
    }

    private void CreatePlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PlayerViewModel player)
        {
            return;
        }

        var dialog = new PlaylistNameWindow("Новый плейлист", "Плейлист " + (player.Playlist.Playlists.Count + 1))
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            player.Playlist.CreatePlaylist(dialog.PlaylistName);
        }
    }

    private void RenamePlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PlayerViewModel player || player.Playlist.SelectedPlaylist is null)
        {
            return;
        }

        var dialog = new PlaylistNameWindow("Переименовать плейлист", player.Playlist.SelectedPlaylist.Name)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            player.Playlist.RenameSelectedPlaylist(dialog.PlaylistName);
        }
    }

    private void DeletePlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PlayerViewModel player || player.Playlist.SelectedPlaylist is null)
        {
            return;
        }

        var answer = MessageBox.Show(
            $"Удалить плейлист «{player.Playlist.SelectedPlaylist.Name}»?",
            "Requiem",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer == MessageBoxResult.Yes)
        {
            player.Playlist.DeleteSelectedPlaylist();
        }
    }

    private void Properties_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PlayerViewModel player || player.Playlist.SelectedTrack is null)
        {
            MessageBox.Show("Выберите трек в списке.", "Requiem", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var window = new TrackPropertiesWindow
        {
            DataContext = player.Playlist.SelectedTrack,
            Owner = this
        };

        window.ShowDialog();
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not PlayerViewModel player)
        {
            return;
        }

        var window = new HistoryWindow
        {
            DataContext = new HistoryViewModel(player.History),
            Owner = this
        };

        window.ShowDialog();
    }

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null)
        {
            if (child is T result)
            {
                return result;
            }

            child = VisualTreeHelper.GetParent(child);
        }

        return null;
    }
}
