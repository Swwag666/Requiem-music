namespace Requiem.Models;

public class PlayEvent
{
    public int Id { get; set; }

    public int TrackId { get; set; }

    public Track? Track { get; set; }

    public DateTime PlayedAt { get; set; }
}
