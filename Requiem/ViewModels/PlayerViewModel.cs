using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;
using Requiem.Common;
using Requiem.Models;
using Requiem.Services;

namespace Requiem.ViewModels;

public class PlayerViewModel : ObservableObject, IDisposable
{
    private static readonly string MusicFolder = Path.Combine(AppContext.BaseDirectory, "Music");

    private readonly PlaybackService _playback = new();
    private readonly TagService _tags = new();
    private readonly PlaylistService _library;
    private readonly HistoryService _history;
    private readonly SettingsService _settings;
    private readonly ICollectionView _tracksView;
    private readonly DispatcherTimer _timer;

    private Track? _currentTrack;
    private Playlist? _selectedPlaylist;
    private Track? _selectedTrack;
    private double _position;
    private double _duration;
    private double _volume = 80;
    private bool _isMuted;
    private bool _isPlaying;
    private bool _stopRequested;
    private RepeatMode _repeatMode = RepeatMode.None;
    private bool _isShuffle;
    private string _searchText = string.Empty;
    private readonly Random _random = new();

    public PlayerViewModel(PlaylistService library, HistoryService history, SettingsService settings)
    {
        _library = library;
        _history = history;
        _settings = settings;

        OpenCommand = new RelayCommand(Open);
        AddFolderCommand = new RelayCommand(AddFolder);
        PlayPauseCommand = new RelayCommand(PlayPause);
        StopCommand = new RelayCommand(Stop);
        MuteCommand = new RelayCommand(ToggleMute);
        NextCommand = new RelayCommand(() => PlayNext(), () => Tracks.Count > 0);
        PreviousCommand = new RelayCommand(PlayPrevious, () => Tracks.Count > 0);
        RepeatCommand = new RelayCommand(CycleRepeat);
        ShuffleCommand = new RelayCommand(ToggleShuffle);
        RefreshCommand = new RelayCommand(LoadMusicFolder);
        MoveUpCommand = new RelayCommand(MoveUp, () => SelectedTrack is not null);
        MoveDownCommand = new RelayCommand(MoveDown, () => SelectedTrack is not null);
        RemoveTrackCommand = new RelayCommand(RemoveSelected, () => SelectedTrack is not null);
        ClearPlaylistCommand = new RelayCommand(ClearPlaylist, () => Tracks.Count > 0);

        _playback.PlaybackStopped += OnPlaybackStopped;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += OnTimerTick;
        _timer.Start();

        _tracksView = CollectionViewSource.GetDefaultView(Tracks);
        _tracksView.Filter = FilterTrack;

        LoadPlaylists();
    }

    public ObservableCollection<Track> Tracks { get; } = new();

    public ObservableCollection<Playlist> Playlists { get; } = new();

    public ICollectionView TracksView => _tracksView;

    public HistoryService History => _history;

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

    public RelayCommand OpenCommand { get; }

    public RelayCommand AddFolderCommand { get; }

    public RelayCommand PlayPauseCommand { get; }

    public RelayCommand StopCommand { get; }

    public RelayCommand MuteCommand { get; }

    public RelayCommand NextCommand { get; }

    public RelayCommand PreviousCommand { get; }

    public RelayCommand RepeatCommand { get; }

    public RelayCommand ShuffleCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand MoveUpCommand { get; }

    public RelayCommand MoveDownCommand { get; }

    public RelayCommand RemoveTrackCommand { get; }

    public RelayCommand ClearPlaylistCommand { get; }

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

    public bool IsShuffle
    {
        get => _isShuffle;
        private set
        {
            if (Set(ref _isShuffle, value))
            {
                OnPropertyChanged(nameof(ShuffleText));
            }
        }
    }

    public string ShuffleText => IsShuffle ? "Shuffle: вкл" : "Shuffle: выкл";

    public RepeatMode RepeatMode
    {
        get => _repeatMode;
        private set
        {
            if (Set(ref _repeatMode, value))
            {
                OnPropertyChanged(nameof(RepeatText));
            }
        }
    }

    public string RepeatText => RepeatMode switch
    {
        RepeatMode.All => "Повтор: все",
        RepeatMode.One => "Повтор: трек",
        _ => "Повтор: выкл"
    };

    public Track? CurrentTrack
    {
        get => _currentTrack;
        private set => Set(ref _currentTrack, value);
    }

    public double Position
    {
        get => _position;
        set
        {
            if (Set(ref _position, value))
            {
                OnPropertyChanged(nameof(TimeText));

                if (IsSeeking && CurrentTrack is not null)
                {
                    _playback.Position = TimeSpan.FromSeconds(value);
                }
            }
        }
    }

    public bool IsSeeking { get; set; }

    public double Duration
    {
        get => _duration;
        private set
        {
            if (Set(ref _duration, value))
            {
                OnPropertyChanged(nameof(TimeText));
            }
        }
    }

    public double Volume
    {
        get => _volume;
        set
        {
            if (!Set(ref _volume, value))
            {
                return;
            }

            if (IsMuted && value > 0)
            {
                SetMuted(false);
            }

            if (!IsMuted)
            {
                _playback.Volume = (float)(value / 100);
            }
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        private set
        {
            if (Set(ref _isMuted, value))
            {
                OnPropertyChanged(nameof(MuteText));
            }
        }
    }

    public bool IsPlaying
    {
        get => _isPlaying;
        private set
        {
            if (Set(ref _isPlaying, value))
            {
                OnPropertyChanged(nameof(PlayPauseText));
            }
        }
    }

    public string PlayPauseText => IsPlaying ? "Пауза" : "Играть";

    public string MuteText => IsMuted ? "Звук" : "Тихо";

    public string TimeText => $"{FormatTime(Position)} / {FormatTime(Duration)}";

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _playback.PlaybackStopped -= OnPlaybackStopped;
        _playback.Dispose();
    }

    public void Play(Track track)
    {
        PlayTrack(track);
    }

    public void Seek(double seconds)
    {
        _playback.Position = TimeSpan.FromSeconds(seconds);
        Position = seconds;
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
        ResetPlayback();
        Tracks.Clear();
        SelectedTrack = null;

        if (SelectedPlaylist is null)
        {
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
    }

    private void ResetPlayback()
    {
        _stopRequested = true;
        _playback.Stop();
        IsPlaying = false;
        CurrentTrack = null;
        Position = 0;
        Duration = 0;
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

        var files = Directory
            .GetFiles(MusicFolder, "*.*", SearchOption.AllDirectories)
            .Where(IsAudioFile)
            .OrderBy(f => Path.GetFileName(f), StringComparer.CurrentCultureIgnoreCase);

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

    private void PlayTrack(Track track, int attempts = 0)
    {
        _stopRequested = false;

        try
        {
            _playback.Open(track.Path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось открыть файл «{Path.GetFileName(track.Path)}».\n{ex.Message}",
                "Requiem",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            var index = Tracks.IndexOf(track);

            if (attempts < Tracks.Count && index >= 0 && index + 1 < Tracks.Count)
            {
                PlayTrack(Tracks[index + 1], attempts + 1);
            }
            else
            {
                IsPlaying = false;
                CurrentTrack = null;
                Position = 0;
                Duration = 0;
            }

            return;
        }

        if (track.Duration == TimeSpan.Zero)
        {
            track.Duration = _playback.Duration;
        }

        CurrentTrack = track;
        Duration = _playback.Duration.TotalSeconds;
        Position = 0;
        _playback.Volume = IsMuted ? 0f : (float)(Volume / 100);
        _playback.Play();
        IsPlaying = true;
        track.PlayCount = _library.IncrementPlayCount(track.Id);
        _history.AddEvent(track);
    }

    private bool PlayNext()
    {
        if (Tracks.Count == 0)
        {
            return false;
        }

        var index = CurrentTrack is null ? -1 : Tracks.IndexOf(CurrentTrack);

        if (index < 0)
        {
            PlayTrack(Tracks[0]);
            return true;
        }

        if (IsShuffle && Tracks.Count > 1)
        {
            var random = index;

            while (random == index)
            {
                random = _random.Next(Tracks.Count);
            }

            PlayTrack(Tracks[random]);
            return true;
        }

        var next = index + 1;

        if (next >= Tracks.Count)
        {
            if (RepeatMode != RepeatMode.All)
            {
                return false;
            }

            next = 0;
        }

        PlayTrack(Tracks[next]);
        return true;
    }

    private void PlayPrevious()
    {
        if (Tracks.Count == 0)
        {
            return;
        }

        var index = CurrentTrack is null ? -1 : Tracks.IndexOf(CurrentTrack);

        if (index <= 0)
        {
            if (RepeatMode == RepeatMode.All && Tracks.Count > 0)
            {
                PlayTrack(Tracks[^1]);
            }

            return;
        }

        PlayTrack(Tracks[index - 1]);
    }

    private void PlayPause()
    {
        if (CurrentTrack is null)
        {
            return;
        }

        if (IsPlaying)
        {
            _playback.Pause();
            IsPlaying = false;
        }
        else
        {
            if (_playback.Duration > TimeSpan.Zero && _playback.Position >= _playback.Duration - TimeSpan.FromMilliseconds(200))
            {
                _playback.Position = TimeSpan.Zero;
            }

            _playback.Play();
            IsPlaying = true;
        }
    }

    private void Stop()
    {
        if (CurrentTrack is null)
        {
            return;
        }

        _stopRequested = true;
        _playback.Stop();
        IsPlaying = false;
        Position = 0;
    }

    private void ToggleMute()
    {
        SetMuted(!IsMuted);
    }

    private void ToggleShuffle()
    {
        IsShuffle = !IsShuffle;
    }

    private void CycleRepeat()
    {
        RepeatMode = RepeatMode switch
        {
            RepeatMode.None => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.None
        };
    }

    private void SetMuted(bool muted)
    {
        IsMuted = muted;
        _playback.Volume = muted ? 0f : (float)(Volume / 100);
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
        var wasCurrent = ReferenceEquals(CurrentTrack, track);

        _library.RemoveTrackFromPlaylist(SelectedPlaylist, track);
        Tracks.Remove(track);
        SelectedTrack = null;

        if (wasCurrent)
        {
            ResetPlayback();
        }

        Renumber();
        SavePositions();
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
        ResetPlayback();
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

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (CurrentTrack is null || IsSeeking)
        {
            return;
        }

        Position = _playback.Position.TotalSeconds;
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;

        if (dispatcher is null)
        {
            return;
        }

        dispatcher.BeginInvoke(new Action(() =>
        {
            var stoppedByUser = _stopRequested;
            _stopRequested = false;

            if (_playback.IsPlaying)
            {
                return;
            }

            IsPlaying = false;

            if (e.Exception is not null)
            {
                MessageBox.Show(
                    $"Ошибка воспроизведения: {e.Exception.Message}",
                    "Requiem",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            if (stoppedByUser || CurrentTrack is null)
            {
                Position = 0;
                return;
            }

            if (RepeatMode == RepeatMode.One)
            {
                PlayTrack(CurrentTrack);
                return;
            }

            if (!PlayNext())
            {
                Position = 0;
            }
        }));
    }

    private static string FormatTime(double seconds)
    {
        if (double.IsNaN(seconds) || seconds <= 0)
        {
            return "0:00";
        }

        var total = (int)seconds;
        return $"{total / 60}:{total % 60:00}";
    }
}
