using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;
using NAudio.Wave;
using Requiem.Common;
using Requiem.Models;
using Requiem.Services;

namespace Requiem.ViewModels;

public class PlaylistViewModel : ObservableObject
{
    private static readonly string MusicFolder = Path.Combine(AppContext.BaseDirectory, "Music");

    private readonly PlaylistService _library;
    private readonly TagService _tags;
    private readonly SettingsService _settings;
    private readonly ICollectionView _tracksView;

    private Playlist? _selectedPlaylist;
    private Track? _selectedTrack;
    private string _searchText = string.Empty;

    public PlaylistViewModel(PlaylistService library, TagService tags, SettingsService settings)
    {
        _library = library;
        _tags = tags;
        _settings = settings;

        OpenCommand = new RelayCommand(Open);
        AddFolderCommand = new RelayCommand(AddFolder);
        RefreshCommand = new RelayCommand(LoadMusicFolder);
        MoveUpCommand = new RelayCommand(MoveUp, () => SelectedTrack is not null);
        MoveDownCommand = new RelayCommand(MoveDown, () => SelectedTrack is not null);
        RemoveTrackCommand = new RelayCommand(RemoveSelected, () => SelectedTrack is not null);
        ClearPlaylistCommand = new RelayCommand(ClearPlaylist, () => Tracks.Count > 0);

        _tracksView = CollectionViewSource.GetDefaultView(Tracks);
        _tracksView.Filter = FilterTrack;

        LoadPlaylists();
    }

    public event EventHandler? TracksReloaded;

    public event EventHandler<Track>? TrackRemoved;

    public ObservableCollection<Track> Tracks { get; } = new();

    public ObservableCollection<Playlist> Playlists { get; } = new();

    public ICollectionView TracksView => _tracksView;

    public RelayCommand OpenCommand { get; }

    public RelayCommand AddFolderCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand MoveUpCommand { get; }

    public RelayCommand MoveDownCommand { get; }

    public RelayCommand RemoveTrackCommand { get; }

    public RelayCommand ClearPlaylistCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value))
            {
                TracksView.Refresh();
            }
        }
    }

    public Playlist? SelectedPlaylist
    {
        get => _selectedPlaylist;
        set
        {
            if (Set(ref _selectedPlaylist, value))
            {
                LoadTracks();

                if (value is not null)
                {
                    _settings.Save(value.Id);
                }
            }
        }
    }

    public Track? SelectedTrack
    {
        get => _selectedTrack;
        set
        {
            if (Set(ref _selectedTrack, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public void CreatePlaylist(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var playlist = _library.CreatePlaylist(name.Trim());
        Playlists.Add(playlist);
        SelectedPlaylist = playlist;
    }

    public void RenameSelectedPlaylist(string name)
    {
        if (SelectedPlaylist is null || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        _library.RenamePlaylist(SelectedPlaylist, name.Trim());
    }

    public void DeleteSelectedPlaylist()
    {
        if (SelectedPlaylist is null)
        {
            return;
        }

        var playlist = SelectedPlaylist;
        _library.DeletePlaylist(playlist);
        Playlists.Remove(playlist);

        if (Playlists.Count == 0)
        {
            Playlists.Add(_library.CreatePlaylist("Мой плейлист"));
        }

        SelectedPlaylist = Playlists[0];
    }

    private void LoadPlaylists()
    {
        var playlists = _library.GetPlaylists();
        var firstRun = playlists.Count == 0;

        if (firstRun)
        {
            playlists.Add(_library.CreatePlaylist("Мой плейлист"));
        }

        foreach (var playlist in playlists)
        {
            Playlists.Add(playlist);
        }

        var lastId = _settings.Load().LastPlaylistId;
        var selected = Playlists.FirstOrDefault(p => p.Id == lastId) ?? Playlists[0];
        SelectedPlaylist = selected;

        if (firstRun)
        {
            LoadMusicFolder();
        }
    }

    private void LoadTracks()
    {
        Tracks.Clear();
        SelectedTrack = null;

        if (SelectedPlaylist is null)
        {
            TracksReloaded?.Invoke(this, EventArgs.Empty);
            return;
        }

        var tracks = _library.GetTracks(SelectedPlaylist);
        var missing = new List<Track>();

        foreach (var track in tracks)
        {
            track.Number = Tracks.Count + 1;
            track.IsMissing = !File.Exists(track.Path);
            Tracks.Add(track);

            if (track.IsMissing)
            {
                missing.Add(track);
            }
        }

        if (missing.Count > 0)
        {
            var answer = MessageBox.Show(
                $"Не найдено файлов: {missing.Count}.\nУдалить отсутствующие треки из списка?",
                "Requiem",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (answer == MessageBoxResult.Yes)
            {
                foreach (var track in missing)
                {
                    _library.RemoveTrackFromPlaylist(SelectedPlaylist, track);
                    Tracks.Remove(track);
                }

                Renumber();
                SavePositions();
            }
        }

        TracksReloaded?.Invoke(this, EventArgs.Empty);
    }

    private void Open()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Добавить аудиофайлы",
            Filter = "Аудиофайлы (*.mp3;*.wav)|*.mp3;*.wav",
            Multiselect = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        foreach (var file in dialog.FileNames)
        {
            CopyToMusicFolder(file);
        }

        LoadMusicFolder();
    }

    private void AddFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Добавить папку"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var files = Directory
                .GetFiles(dialog.FolderName, "*.*", SearchOption.AllDirectories)
                .Where(IsAudioFile);

            foreach (var file in files)
            {
                CopyToMusicFolder(file);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось прочитать папку.\n{ex.Message}",
                "Requiem",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        LoadMusicFolder();
    }

    private void CopyToMusicFolder(string source)
    {
        try
        {
            Directory.CreateDirectory(MusicFolder);

            var target = Path.Combine(MusicFolder, Path.GetFileName(source));

            if (string.Equals(Path.GetFullPath(source), target, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (File.Exists(target))
            {
                return;
            }

            File.Copy(source, target);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось добавить файл «{Path.GetFileName(source)}».\n{ex.Message}",
                "Requiem",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void LoadMusicFolder()
    {
        if (SelectedPlaylist is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(MusicFolder);
        }
        catch (Exception)
        {
            return;
        }

        string[] files;

        try
        {
            files = Directory
                .GetFiles(MusicFolder, "*.*", SearchOption.AllDirectories)
                .Where(IsAudioFile)
                .OrderBy(f => Path.GetFileName(f), StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось прочитать папку Music.\n{ex.Message}",
                "Requiem",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var added = false;

        foreach (var file in files)
        {
            if (Tracks.Any(t => string.Equals(t.Path, file, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var tags = _tags.ReadTags(file);
            var title = string.IsNullOrEmpty(tags.Title) ? Path.GetFileNameWithoutExtension(file) : tags.Title;
            var track = _library.GetOrAddTrack(file, title, tags.Artist, tags.Album, ReadDuration(file));

            if (!_library.AddTrackToPlaylist(SelectedPlaylist, track))
            {
                continue;
            }

            track.Number = Tracks.Count + 1;
            track.IsMissing = false;
            Tracks.Add(track);
            added = true;
        }

        if (added)
        {
            Renumber();
        }
    }

    private static bool IsAudioFile(string path)
    {
        var extension = Path.GetExtension(path);

        return extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".wav", StringComparison.OrdinalIgnoreCase);
    }

    private static TimeSpan ReadDuration(string path)
    {
        try
        {
            using var reader = new AudioFileReader(path);
            return reader.TotalTime;
        }
        catch (Exception)
        {
            return TimeSpan.Zero;
        }
    }

    private void MoveUp()
    {
        if (SelectedTrack is null)
        {
            return;
        }

        var index = Tracks.IndexOf(SelectedTrack);

        if (index <= 0)
        {
            return;
        }

        Tracks.Move(index, index - 1);
        Renumber();
        SavePositions();
    }

    private void MoveDown()
    {
        if (SelectedTrack is null)
        {
            return;
        }

        var index = Tracks.IndexOf(SelectedTrack);

        if (index < 0 || index >= Tracks.Count - 1)
        {
            return;
        }

        Tracks.Move(index, index + 1);
        Renumber();
        SavePositions();
    }

    private void RemoveSelected()
    {
        if (SelectedTrack is null || SelectedPlaylist is null)
        {
            return;
        }

        var track = SelectedTrack;

        _library.RemoveTrackFromPlaylist(SelectedPlaylist, track);
        Tracks.Remove(track);
        SelectedTrack = null;
        Renumber();
        SavePositions();
        TrackRemoved?.Invoke(this, track);
    }

    private void ClearPlaylist()
    {
        if (SelectedPlaylist is null || Tracks.Count == 0)
        {
            return;
        }

        var answer = MessageBox.Show(
            "Очистить список воспроизведения?",
            "Requiem",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        _library.ClearPlaylist(SelectedPlaylist);
        Tracks.Clear();
        SelectedTrack = null;
        TracksReloaded?.Invoke(this, EventArgs.Empty);
    }

    private void SavePositions()
    {
        if (SelectedPlaylist is null)
        {
            return;
        }

        _library.UpdatePositions(SelectedPlaylist, Tracks.Select(t => t.Id).ToList());
    }

    private bool FilterTrack(object item)
    {
        if (item is not Track track)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        var text = SearchText.Trim();

        return track.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase)
            || track.Artist.Contains(text, StringComparison.CurrentCultureIgnoreCase);
    }

    private void Renumber()
    {
        for (var i = 0; i < Tracks.Count; i++)
        {
            Tracks[i].Number = i + 1;
        }
    }
}
