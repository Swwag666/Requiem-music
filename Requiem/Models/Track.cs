using System.ComponentModel.DataAnnotations.Schema;
using System.IO;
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
    private bool _isMissing;

    public int Id { get; set; }

    [NotMapped]
    public int Number
    {
        get => _number;
        set => Set(ref _number, value);
    }

    [NotMapped]
    public bool IsMissing
    {
        get => _isMissing;
        set => Set(ref _isMissing, value);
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

    [NotMapped]
    public string FileSizeText
    {
        get
        {
            try
            {
                var info = new FileInfo(Path);

                if (!info.Exists)
                {
                    return "файл не найден";
                }

                var size = info.Length;

                if (size < 1024)
                {
                    return $"{size} Б";
                }

                if (size < 1024 * 1024)
                {
                    return $"{size / 1024.0:0.0} КБ";
                }

                return $"{size / (1024.0 * 1024.0):0.0} МБ";
            }
            catch (Exception)
            {
                return "—";
            }
        }
    }
}
