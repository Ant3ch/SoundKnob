using System.Runtime.InteropServices;

namespace SoundKnob;

/// <summary>Lit le volume de Windows, pour vérifier que le knob ne le touche pas quand il change de soundboard.</summary>
static class Volume
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator { int NotImpl(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device); }
    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(ref Guid id, int context, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        int A(); int B(); int C(); int D(); int E();
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        int F(); int G(); int H(); int I(); int J();
        [PreserveSig] int GetMute(out bool mute);
    }

    public static (int Level, bool Mute)? Read()
    {
        try
        {
            if (((IEnumerator)new Enumerator()).GetDefaultAudioEndpoint(0, 1, out var device) != 0) return null;
            var id = typeof(IVolume).GUID;
            if (device.Activate(ref id, 23, IntPtr.Zero, out var o) != 0) return null;
            var v = (IVolume)o;
            v.GetMasterVolumeLevelScalar(out var level);
            v.GetMute(out var mute);
            return ((int)Math.Round(level * 100), mute);
        }
        catch (COMException) { return null; }
    }
}
