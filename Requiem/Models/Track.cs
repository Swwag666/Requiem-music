using System.ComponentModel.DataAnnotations.Schema;
using Requiem.Common;

namespace Requiem.Models;

public class Track : ObservableObject
{
    private string _path = string.Empty;
    private string _title = string.Empty;
    private string _artist = string.Empty;
    private string _album = string.Empty;
    private TimeSpan _duration;
    private int _playCount;
    private int _number;

    public int Id { get; set; }

    [NotMapped]
    public int Number
    {
        get => _number;
        set => Set(ref _number, value);
    }

    public string Path
    {
        get => _path;
        set => Set(ref _path, value);
    }

    public string Title
    {
        get => _title;
        set => Set(ref _title, value);
    }

    public string Artist
    {
        get => _artist;
        set => Set(ref _artist, value);
    }

    public string Album
    {
        get => _album;
        set => Set(ref _album, value);
    }

    public TimeSpan Duration
    {
        get => _duration;
        set
        {
            if (Set(ref _duration, value))
            {
                OnPropertyChanged(nameof(DurationText));
            }
        }
    }

    public int PlayCount
    {
        get => _playCount;
        set => Set(ref _playCount, value);
    }

    public string DurationText
    {
        get
        {
            var minutes = (int)Duration.TotalMinutes;
            return $"{minutes}:{Duration.Seconds:00}";
        }
    }
}
