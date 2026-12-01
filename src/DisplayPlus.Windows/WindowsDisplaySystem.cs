using DisplayPlus.Core;
using DisplayPlus.Core.Models;
using DisplayPlus.Core.Planning;
using DisplayPlus.Windows.Displays;

namespace DisplayPlus.Windows;

/// <summary>The real displays. Calls run off the UI thread, one at a time.</summary>
public sealed class WindowsDisplaySystem : IDisplaySystem
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<DisplaySnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(DisplayReader.Read, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ApplyResult> ApplyAsync(ApplyPlan plan, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(() => DisplayWriter.Apply(plan), cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}
