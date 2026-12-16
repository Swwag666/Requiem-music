namespace Requiem.Services;

public class TagService
{
    public TrackTags ReadTags(string path)
    {
        try
        {
            using var file = TagLib.File.Create(path);
            var tag = file.Tag;

            return new TrackTags
            {
                Title = Clean(tag.Title),
                Artist = Clean(tag.FirstPerformer),
                Album = Clean(tag.Album)
            };
        }
        catch (Exception)
        {
            return new TrackTags();
        }
    }

    private static string Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }
}
