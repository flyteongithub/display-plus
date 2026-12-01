using DisplayPlus.Core.Hotkeys;
using DisplayPlus.Core.Profiles;
using DisplayPlus.Windows;

namespace DisplayPlus.App.Services;

/// <summary>
/// Keeps the registered global hotkeys in step with the profiles. Remembers which ones Windows
/// refused, usually because another app already owns that shortcut.
/// </summary>
internal sealed class HotkeyService(IntPtr window)
{
    private const int CycleId = 1;
    private readonly Dictionary<int, Guid> _profileIds = [];
    private readonly HashSet<Guid> _failedProfiles = [];
    private AppSettings? _settings;
    private int _suspended;

    public event Action<Guid>? ProfileRequested;

    public event Action? CycleRequested;

    /// <summary>Raised after registering, so the UI can show which shortcuts are taken.</summary>
    public event Action? Changed;

    public bool CycleFailed { get; private set; }

    public bool Failed(Guid profileId) => _failedProfiles.Contains(profileId);

    public void Register(AppSettings settings)
    {
        _settings = settings;
        UnregisterAll();
        _failedProfiles.Clear();
        CycleFailed = false;

        if (_suspended == 0 && window != IntPtr.Zero)
        {
            if (settings.CycleHotkey is { IsValid: true } cycle)
            {
                CycleFailed = !GlobalHotkeys.Register(window, CycleId, cycle);
            }

            var id = CycleId + 1;
            foreach (var profile in settings.Profiles)
            {
                if (profile.Hotkey is not { IsValid: true } hotkey)
                {
                    continue;
                }

                if (GlobalHotkeys.Register(window, id, hotkey))
                {
                    _profileIds[id] = profile.Id;
                }
                else
                {
                    _failedProfiles.Add(profile.Id);
                }

                id++;
            }
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Lets go of every shortcut while someone is typing a new one, so pressing a combination
    /// that's already in use records it instead of firing it.
    /// </summary>
    public void Suspend()
    {
        _suspended++;
        UnregisterAll();
    }

    public void Resume()
    {
        _suspended = Math.Max(0, _suspended - 1);
        if (_suspended == 0 && _settings is not null)
        {
            Register(_settings);
        }
    }

    public void OnPressed(int id)
    {
        if (id == CycleId)
        {
            CycleRequested?.Invoke();
        }
        else if (_profileIds.TryGetValue(id, out var profileId))
        {
            ProfileRequested?.Invoke(profileId);
        }
    }

    public void UnregisterAll()
    {
        if (window == IntPtr.Zero)
        {
            return;
        }

        GlobalHotkeys.Unregister(window, CycleId);
        foreach (var id in _profileIds.Keys)
        {
            GlobalHotkeys.Unregister(window, id);
        }

        _profileIds.Clear();
    }

    public static string Describe(Hotkey? hotkey) => hotkey?.ToString().Replace("+", " + ") ?? "";
}
