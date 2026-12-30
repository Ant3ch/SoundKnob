using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace SoundKnob;

/// <summary>
/// Lit le volume de Windows, pour vérifier que le knob ne le touche pas quand il change de soundboard.
/// Passe par la même bibliothèque que le lecteur : deux descriptions différentes du même objet Windows se gênent.
/// </summary>
static class Volume
{
    public static (int Level, bool Mute)? Read()
    {
        try
        {
            using var all = new MMDeviceEnumerator();
            if (!all.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) return null;
            using var device = all.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var v = device.AudioEndpointVolume;
            return ((int)Math.Round(v.MasterVolumeLevelScalar * 100), v.Mute);
        }
        catch (COMException) { return null; }
    }
}
