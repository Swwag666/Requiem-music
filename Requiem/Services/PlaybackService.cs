using NAudio.Wave;

namespace Requiem.Services;

public class PlaybackService : IDisposable
{
    private WaveOutEvent? _output;
    private AudioFileReader? _reader;

    public event EventHandler<StoppedEventArgs>? PlaybackStopped;

    public bool IsPlaying => _output?.PlaybackState == PlaybackState.Playing;

    public TimeSpan Duration => _reader?.TotalTime ?? TimeSpan.Zero;

    public TimeSpan Position
    {
        get => _reader?.CurrentTime ?? TimeSpan.Zero;
        set
        {
            if (_reader is null || value < TimeSpan.Zero || value > _reader.TotalTime)
            {
                return;
            }

            _reader.CurrentTime = value;
        }
    }

    public float Volume
    {
        get => _output?.Volume ?? 1f;
        set
        {
            if (_output is not null)
            {
                _output.Volume = Math.Clamp(value, 0f, 1f);
            }
        }
    }

    public void Open(string path)
    {
        Close();

        _reader = new AudioFileReader(path);
        _output = new WaveOutEvent();
        _output.Init(_reader);
        _output.PlaybackStopped += OnPlaybackStopped;
    }

    public void Play()
    {
        _output?.Play();
    }

    public void Pause()
    {
        _output?.Pause();
    }

    public void Stop()
    {
        _output?.Stop();

        if (_reader is not null)
        {
            _reader.CurrentTime = TimeSpan.Zero;
        }
    }

    public void Close()
    {
        if (_output is not null)
        {
            _output.PlaybackStopped -= OnPlaybackStopped;
            _output.Dispose();
            _output = null;
        }

        _reader?.Dispose();
        _reader = null;
    }

    public void Dispose()
    {
        Close();
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        PlaybackStopped?.Invoke(this, e);
    }
}
