using System;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace CatEarScratches;

// The purring sound. purr.wav is inside the DLL and loops without a seam.
internal static class Purr
{
    private const int HeaderSize = 44;      // a WAV file starts with this many bytes of description
    private const int SampleRate = 44100;

    private static AudioSource _source;

    public static float Level { get; private set; }     // 0 is silence, 1 is full volume

    public static void Step(bool on, float dt)
    {
        Level = Mathf.MoveTowards(Level, on ? 1f : 0f, dt * 1.3f);
        if (Level <= 0f)
        {
            Stop();
            return;
        }
        if (_source == null) _source = Create();
        _source.volume = Level * Plugin.PurrVolume.Value * OptionsStatic.SfxVolume;
        if (!_source.isPlaying) _source.Play();
    }

    public static void Stop()
    {
        Level = 0f;
        if (_source != null && _source.isPlaying) _source.Stop();
    }

    private static AudioSource Create()
    {
        using var stream = typeof(Purr).Assembly.GetManifestResourceStream("purr.wav");
        using var reader = new BinaryReader(stream);
        byte[] bytes = reader.ReadBytes((int)stream.Length);

        // 16-bit samples to the -1..1 numbers Unity uses.
        var samples = new Il2CppStructArray<float>((bytes.Length - HeaderSize) / 2);
        for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(bytes, HeaderSize + i * 2) / 32768f;

        var clip = AudioClip.Create("CatEarPurr", samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);

        var holder = new GameObject("CatEarPurr");
        UnityEngine.Object.DontDestroyOnLoad(holder);
        var source = holder.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        return source;
    }
}
