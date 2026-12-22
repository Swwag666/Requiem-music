using Microsoft.EntityFrameworkCore;
using Requiem.Data;
using Requiem.Models;

namespace Requiem.Services;

public class HistoryService
{
    private readonly AppDbContext _db;

    public HistoryService(AppDbContext db)
    {
        _db = db;
    }

    public List<PlayEvent> GetEvents()
    {
        return _db.PlayEvents
            .Include(e => e.Track)
            .OrderByDescending(e => e.PlayedAt)
            .ToList();
    }

    public void AddEvent(Track track)
    {
        _db.PlayEvents.Add(new PlayEvent
        {
            TrackId = track.Id,
            Track = track,
            PlayedAt = DateTime.Now
        });

        _db.SaveChanges();
    }

    public void Clear()
    {
        var events = _db.PlayEvents.ToList();
        _db.PlayEvents.RemoveRange(events);
        _db.SaveChanges();
    }
}
