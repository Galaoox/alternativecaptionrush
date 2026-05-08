using NAudio.CoreAudioApi;

namespace Captions.Audio.Devices;

public sealed class AudioDeviceService
{
    public IReadOnlyList<AudioOutputDevice> GetActiveOutputDevices()
    {
        using var enumerator = new MMDeviceEnumerator();

        string? defaultId = null;
        if (enumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
        {
            using var defaultDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            defaultId = defaultDevice.ID;
        }

        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);

        var result = new List<AudioOutputDevice>();
        foreach (var device in devices)
        {
            result.Add(new AudioOutputDevice(
                device.ID,
                device.FriendlyName,
                device.ID == defaultId));
            device.Dispose();
        }

        return result;
    }
}
