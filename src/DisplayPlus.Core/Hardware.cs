using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;

namespace DisplayPlus.Core;

/// <summary>Reads and changes displays. The real one lives in DisplayPlus.Windows.</summary>
public interface IDisplaySystem
{
    Task<DisplaySnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);

    Task<ApplyResult> ApplyAsync(ApplyPlan plan, CancellationToken cancellationToken = default);
}

/// <summary>Sound outputs.</summary>
public interface IAudioSystem
{
    IReadOnlyList<AudioDevice> GetOutputs();

    /// <summary>Makes a device the default for everything (media, calls and system sounds).</summary>
    bool SetDefault(string deviceId);
}

/// <summary>A monitor's own settings, read over DDC/CI.</summary>
/// <param name="Brightness">Current and maximum, or null if not supported.</param>
/// <param name="Contrast">Current and maximum, or null if not supported.</param>
/// <param name="Input">The input the monitor is showing, or null if it won't say.</param>
/// <param name="Inputs">Inputs it says it has.</param>
public sealed record MonitorControls(
    VcpValue? Brightness,
    VcpValue? Contrast,
    int? Input,
    IReadOnlyList<int> Inputs);

public readonly record struct VcpValue(uint Current, uint Maximum);

/// <summary>Brightness, contrast and input switching over DDC/CI.</summary>
public interface IMonitorControl
{
    /// <summary>Null when the monitor doesn't answer DDC/CI (most TVs and many laptops).</summary>
    Task<MonitorControls?> ReadAsync(DisplayInfo display, CancellationToken cancellationToken = default);

    Task<bool> SetAsync(DisplayInfo display, byte code, uint value, CancellationToken cancellationToken = default);
}
