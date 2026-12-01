namespace DisplayPlus.Core.Models;

/// <summary>A sound output Windows can play through right now.</summary>
public sealed record AudioDevice(string Id, string Name, bool IsDefault);

/// <summary>The sound output a profile switches to. The name is the fallback when the ID changes.</summary>
public sealed record AudioTarget(string Id, string Name)
{
    public bool Matches(AudioDevice device) =>
        string.Equals(device.Id, Id, StringComparison.OrdinalIgnoreCase);

    public bool MatchesByName(AudioDevice device) =>
        string.Equals(device.Name, Name, StringComparison.OrdinalIgnoreCase);

    public AudioDevice? FindIn(IEnumerable<AudioDevice> devices)
    {
        var list = devices as IReadOnlyCollection<AudioDevice> ?? devices.ToList();
        return list.FirstOrDefault(Matches) ?? list.FirstOrDefault(MatchesByName);
    }
}
