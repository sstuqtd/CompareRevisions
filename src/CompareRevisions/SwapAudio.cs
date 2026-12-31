using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CompareRevisions;

internal static class SwapAudio
{
    private static int _playing;
    private const int HeaderSize=44;

    // The embedded clip is mono PCM16 at 48 kHz. Volume is applied only to this buffer.
    internal static byte[] Clip(int volume)
    {
        using var stream=typeof(SwapAudio).Assembly.GetManifestResourceStream("swap.wav")!;
        var data=new byte[stream.Length];
        stream.ReadExactly(data);
        volume=Math.Clamp(volume,0,100);
        for (int i=HeaderSize;i<data.Length;i+=2)
        {
            var bytes=data.AsSpan(i,2);
            short sample=BinaryPrimitives.ReadInt16LittleEndian(bytes);
            BinaryPrimitives.WriteInt16LittleEndian(bytes,(short)(sample*volume/100));
        }
        return data;
    }

    internal static Task<bool> PlayAsync(int volume)
    {
        if (volume<=0 || Interlocked.Exchange(ref _playing,1)!=0) return Task.FromResult(true);
        return Task.Run(()=>
        {
            try
            {
                var wave=Clip(volume);
                if (OperatingSystem.IsWindows()) return PlaySound(wave,IntPtr.Zero,0x0004|0x0002);
                if (OperatingSystem.IsLinux()) return PlayPulse(wave);
                if (OperatingSystem.IsMacOS()) return PlayMac(wave);
                return false;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception
                or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            { return false; }
            finally { Interlocked.Exchange(ref _playing,0); }
        });
    }

    [DllImport("winmm.dll",EntryPoint="PlaySoundW")]
    private static extern bool PlaySound(byte[] sound,IntPtr module,uint flags);

    private static bool PlayMac(byte[] wave)
    {
        string file=Path.Combine(Path.GetTempPath(),$"CompareRevisions-{Guid.NewGuid():N}.wav");
        try
        {
            File.WriteAllBytes(file,wave);
            using var p=Process.Start(new ProcessStartInfo("/usr/bin/afplay") { UseShellExecute=false,
                CreateNoWindow=true,ArgumentList={file} });
            if (p==null) return false;
            if (p.WaitForExit(5000)) return p.ExitCode==0;
            p.Kill();
            return false;
        }
        finally { File.Delete(file); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SampleSpec { public int Format; public uint Rate; public byte Channels; }
    private const string Pulse="libpulse-simple.so.0";
    [DllImport(Pulse)]
    private static extern IntPtr pa_simple_new(IntPtr server,string app,int direction,IntPtr device,string stream,
        ref SampleSpec spec,IntPtr channelMap,IntPtr buffer,IntPtr error);
    [DllImport(Pulse)]
    private static extern int pa_simple_write(IntPtr stream,byte[] samples,nuint count,IntPtr error);
    [DllImport(Pulse)]
    private static extern int pa_simple_drain(IntPtr stream,IntPtr error);
    [DllImport(Pulse)]
    private static extern void pa_simple_free(IntPtr stream);

    private static bool PlayPulse(byte[] wave)
    {
        var spec=new SampleSpec { Format=3, Rate=48000, Channels=1 };
        IntPtr stream=pa_simple_new(IntPtr.Zero,"CompareRevisions",1,IntPtr.Zero,"Swap",ref spec,
            IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
        if (stream==IntPtr.Zero) return false;
        try
        {
            return pa_simple_write(stream,wave[HeaderSize..],(nuint)(wave.Length-HeaderSize),IntPtr.Zero)==0
                && pa_simple_drain(stream,IntPtr.Zero)==0;
        }
        finally { pa_simple_free(stream); }
    }
}
