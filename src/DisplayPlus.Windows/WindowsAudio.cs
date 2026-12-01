using System.Runtime.InteropServices;
using DisplayPlus.Core;
using DisplayPlus.Core.Models;
using DisplayPlus.Windows.Interop;

namespace DisplayPlus.Windows;

/// <summary>Playback devices through Windows Core Audio.</summary>
public sealed class WindowsAudio : IAudioSystem
{
    public IReadOnlyList<AudioDevice> GetOutputs()
    {
        var list = new List<AudioDevice>();
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        try
        {
            string? defaultId = null;
            if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var defaultDevice) == 0)
            {
                defaultDevice.GetId(out defaultId);
                Marshal.ReleaseComObject(defaultDevice);
            }

            if (enumerator.EnumAudioEndpoints(EDataFlow.Render, CoreAudio.DEVICE_STATE_ACTIVE, out var collection) != 0)
            {
                return list;
            }

            try
            {
                collection.GetCount(out var count);
                for (uint i = 0; i < count; i++)
                {
                    if (collection.Item(i, out var device) != 0)
                    {
                        continue;
                    }

                    try
                    {
                        if (device.GetId(out var id) == 0)
                        {
                            list.Add(new AudioDevice(id, FriendlyName(device) ?? id, id == defaultId));
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(device);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(collection);
            }
        }
        catch (COMException)
        {
            // No audio service (some servers and VMs). Nothing to list.
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }

        return list.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public bool SetDefault(string deviceId)
    {
        try
        {
            var policy = (IPolicyConfig)new PolicyConfigComObject();
            try
            {
                var ok = true;
                foreach (var role in new[] { ERole.Console, ERole.Multimedia, ERole.Communications })
                {
                    ok &= policy.SetDefaultEndpoint(deviceId, role) == 0;
                }

                return ok;
            }
            finally
            {
                Marshal.ReleaseComObject(policy);
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            return false;
        }
    }

    private static string? FriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(CoreAudio.STGM_READ, out var store) != 0)
        {
            return null;
        }

        try
        {
            var key = CoreAudio.PKEY_Device_FriendlyName;
            if (store.GetValue(ref key, out var value) != 0)
            {
                return null;
            }

            try
            {
                return value.vt == PROPVARIANT.VT_LPWSTR ? Marshal.PtrToStringUni(value.pointer) : null;
            }
            finally
            {
                CoreAudio.PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }
}
