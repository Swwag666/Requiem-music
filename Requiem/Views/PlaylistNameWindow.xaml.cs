using System.Windows;

namespace Requiem.Views;

public partial class PlaylistNameWindow : Window
{
    public PlaylistNameWindow(string title, string initialName)
    {
        InitializeComponent();
        Title = title;
        PromptText.Text = title;
        NameBox.Text = initialName;
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    public string PlaylistName => NameBox.Text.Trim();

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            MessageBox.Show("Введите название плейлиста.", "Requiem", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }
}
