using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;
using Requiem.Common;
using Requiem.Models;
using Requiem.Services;

namespace Requiem.ViewModels;

public class PlayerViewModel : ObservableObject, IDisposable
{
    private readonly PlaybackService _playback = new();
    private readonly DispatcherTimer _timer;

    private Track? _currentTrack;
    private double _position;
    private double _duration;
    private double _volume = 80;
    private bool _isMuted;
    private bool _isPlaying;

    public PlayerViewModel()
    {
        OpenCommand = new RelayCommand(Open);
        PlayPauseCommand = new RelayCommand(PlayPause);
        StopCommand = new RelayCommand(Stop);
        MuteCommand = new RelayCommand(ToggleMute);

        _playback.PlaybackStopped += OnPlaybackStopped;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += OnTimerTick;
        _timer.Start();
    }

    public ObservableCollection<Track> Tracks { get; } = new();

    public RelayCommand OpenCommand { get; }

    public RelayCommand PlayPauseCommand { get; }

    public RelayCommand StopCommand { get; }

    public RelayCommand MuteCommand { get; }

    public Track? CurrentTrack
    {
        get => _currentTrack;
        private set => Set(ref _currentTrack, value);
    }

    public double Position
    {
        get => _position;
        private set
        {
            if (Set(ref _position, value))
            {
                OnPropertyChanged(nameof(TimeText));
            }
        }
    }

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

    private void Open()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Открыть аудиофайл",
            Filter = "Аудиофайлы (*.mp3;*.wav)|*.mp3;*.wav",
            Multiselect = false
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var track = Tracks.FirstOrDefault(t => string.Equals(t.Path, dialog.FileName, StringComparison.OrdinalIgnoreCase));

        if (track is null)
        {
            track = new Track
            {
                Path = dialog.FileName,
                Title = Path.GetFileNameWithoutExtension(dialog.FileName)
            };

            Tracks.Add(track);
            Renumber();
        }

        PlayTrack(track);
    }

    private void PlayTrack(Track track)
    {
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
        track.PlayCount++;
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

        _playback.Stop();
        IsPlaying = false;
        Position = 0;
    }

    private void ToggleMute()
    {
        SetMuted(!IsMuted);
    }

    private void SetMuted(bool muted)
    {
        IsMuted = muted;
        _playback.Volume = muted ? 0f : (float)(Volume / 100);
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
        if (CurrentTrack is null)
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
            if (_playback.IsPlaying)
            {
                return;
            }

            IsPlaying = false;
            Position = 0;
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
