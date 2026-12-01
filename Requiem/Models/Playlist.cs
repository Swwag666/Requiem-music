using Requiem.Common;

namespace Requiem.Models;

public class Playlist : ObservableObject
{
    private string _name = string.Empty;

    public int Id { get; set; }

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    public List<PlaylistTrack> Tracks { get; set; } = new();
}
