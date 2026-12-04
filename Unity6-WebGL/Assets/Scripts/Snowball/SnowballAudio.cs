using UnityEngine;

public enum SnowSfx { Throw, Lob, Splat, Kill, Crumble, Hurt, Bell, Click, Pop }

/// Procedural sound: every SFX and a short looping music bed is synthesised into AudioClips at start-up.
/// Nothing is loaded from disk. Mute sets AudioListener.volume, pause uses AudioListener.pause.
public static class SnowballAudio
{
    const int SR = 22050;
    static AudioSource sfx, music;
    static AudioClip[] clips;
    public static bool Muted { get; private set; }

    public static void Init(Transform root)
    {
        if (sfx) return;
        var go = new GameObject("Audio");
        go.transform.SetParent(root, false);
        sfx = go.AddComponent<AudioSource>();
        sfx.spatialBlend = 0; sfx.playOnAwake = false;
        var m = new GameObject("Music");
        m.transform.SetParent(root, false);
        music = m.AddComponent<AudioSource>();
        music.spatialBlend = 0; music.loop = true; music.volume = .32f; music.playOnAwake = false;

        clips = new AudioClip[9];
        clips[(int)SnowSfx.Throw] = Make("throw", .22f, a => { Noise(a, 0, .2f, .5f, 14, .35f); Tone(a, 0, .16f, 420, 170, .18f, .004f, 16); });
        clips[(int)SnowSfx.Lob] = Make("lob", .2f, a => { Noise(a, 0, .16f, .35f, 18, .25f); Tone(a, 0, .14f, 260, 150, .10f, .004f, 18); });
        clips[(int)SnowSfx.Splat] = Make("splat", .2f, a => { Noise(a, 0, .14f, .6f, 26, .22f); Tone(a, 0, .14f, 190, 90, .5f, .002f, 22); });
        clips[(int)SnowSfx.Kill] = Make("kill", .5f, a => { Tone(a, 0, .38f, 620, 1300, .32f, .01f, 7); Noise(a, 0, .22f, .35f, 15, .6f); Tone(a, .12f, .3f, 980, 1560, .14f, .01f, 9); });
        clips[(int)SnowSfx.Crumble] = Make("crumble", .7f, a => { Noise(a, 0, .6f, .7f, 5, .14f); Tone(a, 0, .4f, 120, 55, .5f, .005f, 6); });
        clips[(int)SnowSfx.Hurt] = Make("hurt", .35f, a => { Tone(a, 0, .32f, 330, 130, .45f, .005f, 7); Noise(a, 0, .1f, .25f, 30, .4f); });
        clips[(int)SnowSfx.Bell] = Make("bell", 1.4f, a =>
        {
            float[] f = { 784, 988, 1175, 1568 };
            for (int i = 0; i < f.Length; i++) Tone(a, i * .13f, .9f, f[i], f[i], .22f, .003f, 4.5f);
        });
        clips[(int)SnowSfx.Click] = Make("click", .08f, a => Tone(a, 0, .06f, 1000, 1000, .2f, .002f, 40));
        clips[(int)SnowSfx.Pop] = Make("pop", .2f, a => Tone(a, 0, .16f, 300, 620, .22f, .003f, 14));

        music.clip = MakeMusic();
    }

    public static void Play(SnowSfx s, float volume = 1f)
    {
        if (sfx && clips != null) sfx.PlayOneShot(clips[(int)s], volume);
    }

    public static void StartMusic()
    {
        if (music && music.clip && !music.isPlaying) music.Play();
    }

    public static void SetPaused(bool paused) { AudioListener.pause = paused; }

    public static void ToggleMute()
    {
        Muted = !Muted;
        AudioListener.volume = Muted ? 0 : 1;
    }

    // ---------- synthesis helpers (run once at start-up) ----------

    static AudioClip Make(string name, float seconds, System.Action<float[]> fill)
    {
        var a = new float[Mathf.CeilToInt(seconds * SR)];
        fill(a);
        return ToClip(name, a);
    }

    static AudioClip ToClip(string name, float[] a)
    {
        for (int i = 0; i < a.Length; i++) a[i] = Mathf.Clamp(a[i], -1f, 1f);
        var c = AudioClip.Create(name, a.Length, 1, SR, false);
        c.SetData(a, 0);
        return c;
    }

    /// Sine with a frequency glide, linear attack and exponential decay.
    static void Tone(float[] a, float start, float dur, float f0, float f1, float amp, float attack, float decay)
    {
        int s0 = Mathf.RoundToInt(start * SR), n = Mathf.RoundToInt(dur * SR);
        float ph = 0;
        for (int i = 0; i < n; i++)
        {
            int k = s0 + i;
            if (k < 0 || k >= a.Length) break;
            float t = i / (float)SR;
            ph += 2f * Mathf.PI * Mathf.Lerp(f0, f1, t / dur) / SR;
            float env = Mathf.Min(1f, t / attack) * Mathf.Exp(-decay * t);
            a[k] += Mathf.Sin(ph) * amp * env;
        }
    }

    /// Filtered noise (one-pole low-pass, smooth 0..1 where lower is duller) with decay.
    static void Noise(float[] a, float start, float dur, float amp, float decay, float smooth)
    {
        int s0 = Mathf.RoundToInt(start * SR), n = Mathf.RoundToInt(dur * SR);
        float y = 0;
        for (int i = 0; i < n; i++)
        {
            int k = s0 + i;
            if (k < 0 || k >= a.Length) break;
            float t = i / (float)SR;
            y += smooth * ((Random.value * 2f - 1f) - y);
            a[k] += y * amp * Mathf.Exp(-decay * t) * Mathf.Min(1f, t / .005f);
        }
    }

    /// Four-bar loop (I - V - vi - IV in C at 100 BPM): soft sine pads, a bass note and an eighth-note arpeggio.
    static AudioClip MakeMusic()
    {
        const float bar = 2.4f;
        float[][] chords =
        {
            new[] { 261.63f, 329.63f, 392f },   // C
            new[] { 196f, 246.94f, 293.66f },   // G
            new[] { 220f, 261.63f, 329.63f },   // Am
            new[] { 174.61f, 220f, 261.63f },   // F
        };
        float[] bass = { 130.81f, 98f, 110f, 87.31f };
        var a = new float[Mathf.CeilToInt(bar * 4 * SR)];
        for (int b = 0; b < 4; b++)
        {
            float s = b * bar;
            foreach (var f in chords[b]) Tone(a, s, bar, f, f, .035f, .35f, .9f);
            Tone(a, s, .9f, bass[b], bass[b], .16f, .01f, 3f);
            Tone(a, s + 1.2f, .9f, bass[b], bass[b], .12f, .01f, 3f);
            for (int e = 0; e < 8; e++)
            {
                float f = chords[b][e % 3] * (e >= 4 ? 2f : 1f);
                Tone(a, s + e * .3f, .5f, f, f, .07f, .004f, 5.5f);
            }
        }
        return ToClip("music", a);
    }
}
