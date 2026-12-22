using Microsoft.EntityFrameworkCore;
using Requiem.Data;
using Requiem.Models;

namespace Requiem.Services;

public class PlaylistService
{
    private readonly AppDbContext _db;

    public PlaylistService(AppDbContext db)
    {
        _db = db;
    }

    public List<Playlist> GetPlaylists()
    {
        return _db.Playlists.OrderBy(p => p.Id).ToList();
    }

    public Playlist CreatePlaylist(string name)
    {
        var playlist = new Playlist { Name = name };
        _db.Playlists.Add(playlist);
        _db.SaveChanges();
        return playlist;
    }

    public void RenamePlaylist(Playlist playlist, string name)
    {
        playlist.Name = name;
        _db.SaveChanges();
    }

    public void DeletePlaylist(Playlist playlist)
    {
        _db.Playlists.Remove(playlist);
        _db.SaveChanges();
    }

    public List<Track> GetTracks(Playlist playlist)
    {
        return _db.PlaylistTracks
            .Where(pt => pt.PlaylistId == playlist.Id)
            .OrderBy(pt => pt.Position)
            .Include(pt => pt.Track)
            .AsEnumerable()
            .Where(pt => pt.Track is not null)
            .Select(pt => pt.Track!)
            .ToList();
    }

    public Track GetOrAddTrack(string path, string title, string artist, string album, TimeSpan duration)
    {
        var existing = _db.Tracks.FirstOrDefault(t => t.Path == path);

        if (existing is not null)
        {
            if (existing.Duration == TimeSpan.Zero && duration > TimeSpan.Zero)
            {
                existing.Duration = duration;
                _db.SaveChanges();
            }

            return existing;
        }

        var track = new Track
        {
            Path = path,
            Title = title,
            Artist = artist,
            Album = album,
            Duration = duration
        };

        _db.Tracks.Add(track);
        _db.SaveChanges();
        return track;
    }

    public bool AddTrackToPlaylist(Playlist playlist, Track track)
    {
        if (_db.PlaylistTracks.Any(pt => pt.PlaylistId == playlist.Id && pt.TrackId == track.Id))
        {
            return false;
        }

        var position = _db.PlaylistTracks
            .Where(pt => pt.PlaylistId == playlist.Id)
            .Select(pt => (int?)pt.Position)
            .Max() ?? -1;

        _db.PlaylistTracks.Add(new PlaylistTrack
        {
            PlaylistId = playlist.Id,
            TrackId = track.Id,
            Position = position + 1
        });

        _db.SaveChanges();
        return true;
    }

    public void RemoveTrackFromPlaylist(Playlist playlist, Track track)
    {
        var items = _db.PlaylistTracks
            .Where(pt => pt.PlaylistId == playlist.Id && pt.TrackId == track.Id)
            .ToList();

        if (items.Count == 0)
        {
            return;
        }

        _db.PlaylistTracks.RemoveRange(items);
        _db.SaveChanges();
    }

    public void ClearPlaylist(Playlist playlist)
    {
        var items = _db.PlaylistTracks.Where(pt => pt.PlaylistId == playlist.Id).ToList();

        if (items.Count == 0)
        {
            return;
        }

        _db.PlaylistTracks.RemoveRange(items);
        _db.SaveChanges();
    }

    public void UpdatePositions(Playlist playlist, List<int> trackIds)
    {
        var items = _db.PlaylistTracks
            .Where(pt => pt.PlaylistId == playlist.Id)
            .ToList();

        for (var i = 0; i < trackIds.Count; i++)
        {
            var item = items.FirstOrDefault(pt => pt.TrackId == trackIds[i]);

            if (item is not null)
            {
                item.Position = i;
            }
        }

        _db.SaveChanges();
    }

    public int IncrementPlayCount(int trackId)
    {
        var track = _db.Tracks.Find(trackId);

        if (track is null)
        {
            return 0;
        }

        track.PlayCount++;
        _db.SaveChanges();
        return track.PlayCount;
    }

    public bool HasAnyTracks()
    {
        return _db.Tracks.Any();
    }
}
