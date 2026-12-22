using System.IO;
using System.Text.Json;

namespace Requiem.Services;

public class PlayerSettings
{
    public int LastPlaylistId { get; set; }
}

public class SettingsService
{
    private readonly string _path;

    public SettingsService(string path)
    {
        _path = path;
    }

    public PlayerSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new PlayerSettings();
            }

            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<PlayerSettings>(json) ?? new PlayerSettings();
        }
        catch (Exception)
        {
            return new PlayerSettings();
        }
    }

    public void Save(int lastPlaylistId)
    {
        try
        {
            var json = JsonSerializer.Serialize(new PlayerSettings { LastPlaylistId = lastPlaylistId });
            File.WriteAllText(_path, json);
        }
        catch (Exception)
        {
        }
    }
}
