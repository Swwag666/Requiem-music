using System.IO;
using System.Windows;
using System.Windows.Threading;
using NAudio.Wave;
using Requiem.Common;
using Requiem.Models;
using Requiem.Services;

namespace Requiem.ViewModels;

public class PlayerViewModel : ObservableObject, IDisposable
{
    private readonly PlaybackService _playback = new();
    private readonly PlaylistService _library;
    private readonly HistoryService _history;
    private readonly DispatcherTimer _timer;

    private Track? _currentTrack;
    private double _position;
    private double _duration;
    private double _volume = 80;
    private bool _isMuted;
    private bool _isPlaying;
    private bool _stopRequested;
    private RepeatMode _repeatMode = RepeatMode.None;
    private bool _isShuffle;
    private readonly Random _random = new();

    public PlayerViewModel(PlaylistViewModel playlist, PlaylistService library, HistoryService history)
    {
        Playlist = playlist;
        _library = library;
        _history = history;

        PlayPauseCommand = new RelayCommand(PlayPause);
        StopCommand = new RelayCommand(Stop);
        MuteCommand = new RelayCommand(ToggleMute);
        NextCommand = new RelayCommand(() => PlayNext(), () => Playlist.Tracks.Count > 0);
        PreviousCommand = new RelayCommand(PlayPrevious, () => Playlist.Tracks.Count > 0);
        RepeatCommand = new RelayCommand(CycleRepeat);
        ShuffleCommand = new RelayCommand(ToggleShuffle);

        _playback.PlaybackStopped += OnPlaybackStopped;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += OnTimerTick;
        _timer.Start();

        Playlist.TracksReloaded += OnTracksReloaded;
        Playlist.TrackRemoved += OnTrackRemoved;
    }

    public PlaylistViewModel Playlist { get; }

    public HistoryService History => _history;

    public RelayCommand PlayPauseCommand { get; }

    public RelayCommand StopCommand { get; }

    public RelayCommand MuteCommand { get; }

    public RelayCommand NextCommand { get; }

    public RelayCommand PreviousCommand { get; }

    public RelayCommand RepeatCommand { get; }

    public RelayCommand ShuffleCommand { get; }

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
        Playlist.TracksReloaded -= OnTracksReloaded;
        Playlist.TrackRemoved -= OnTrackRemoved;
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

            var index = Playlist.Tracks.IndexOf(track);

            if (attempts < Playlist.Tracks.Count && index >= 0 && index + 1 < Playlist.Tracks.Count)
            {
                PlayTrack(Playlist.Tracks[index + 1], attempts + 1);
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
        var tracks = Playlist.Tracks;

        if (tracks.Count == 0)
        {
            return false;
        }

        var index = CurrentTrack is null ? -1 : tracks.IndexOf(CurrentTrack);

        if (index < 0)
        {
            PlayTrack(tracks[0]);
            return true;
        }

        if (IsShuffle && tracks.Count > 1)
        {
            var random = index;

            while (random == index)
            {
                random = _random.Next(tracks.Count);
            }

            PlayTrack(tracks[random]);
            return true;
        }

        var next = index + 1;

        if (next >= tracks.Count)
        {
            if (RepeatMode != RepeatMode.All)
            {
                return false;
            }

            next = 0;
        }

        PlayTrack(tracks[next]);
        return true;
    }

    private void PlayPrevious()
    {
        var tracks = Playlist.Tracks;

        if (tracks.Count == 0)
        {
            return;
        }

        var index = CurrentTrack is null ? -1 : tracks.IndexOf(CurrentTrack);

        if (index <= 0)
        {
            if (RepeatMode == RepeatMode.All && tracks.Count > 0)
            {
                PlayTrack(tracks[^1]);
            }

            return;
        }

        PlayTrack(tracks[index - 1]);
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

    private void ResetPlayback()
    {
        _stopRequested = true;
        _playback.Stop();
        IsPlaying = false;
        CurrentTrack = null;
        Position = 0;
        Duration = 0;
    }

    private void OnTracksReloaded(object? sender, EventArgs e)
    {
        ResetPlayback();
    }

    private void OnTrackRemoved(object? sender, Track track)
    {
        if (ReferenceEquals(CurrentTrack, track))
        {
            ResetPlayback();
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
