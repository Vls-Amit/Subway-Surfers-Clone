using UnityEngine;

/// <summary>
/// Zero-asset, WebGL-safe procedural arcade sound manager.
/// Generates crisp SFX (coin, jump, roll, dodge, power-up, stumble, crash)
/// plus a light upbeat runner background groove, with a mute toggle.
/// </summary>
public class SoundManager : MonoBehaviour
{
    private const int SampleRate = 22050;

    private static SoundManager instance;
    private static bool muted;

    private AudioSource sfxSource;
    private AudioSource musicSource;

    private AudioClip coinClip;
    private AudioClip jumpClip;
    private AudioClip rollClip;
    private AudioClip dodgeClip;
    private AudioClip powerupClip;
    private AudioClip stumbleClip;
    private AudioClip crashClip;
    private AudioClip musicClip;

    private float lastCoinTime = -10f;
    private int coinStreak;

    public static bool IsMuted => muted;

    private void Awake()
    {
        instance = this;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = 0.65f;

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 0.16f;
    }

    private void Start()
    {
        coinClip = CreateCoinClip();
        jumpClip = CreateJumpClip();
        rollClip = CreateRollClip();
        dodgeClip = CreateDodgeClip();
        powerupClip = CreatePowerupClip();
        stumbleClip = CreateStumbleClip();
        crashClip = CreateCrashClip();
        musicClip = CreateMusicLoop();

        musicSource.clip = musicClip;
        musicSource.mute = muted;
        sfxSource.mute = muted;
        musicSource.Play();
    }

    public static void ToggleMute()
    {
        muted = !muted;
        if (instance != null)
        {
            if (instance.sfxSource != null) instance.sfxSource.mute = muted;
            if (instance.musicSource != null) instance.musicSource.mute = muted;
        }
    }

    public static void PlayCoin()
    {
        if (instance == null || muted || instance.coinClip == null) return;
        float now = Time.time;
        if (now - instance.lastCoinTime < 0.7f)
            instance.coinStreak = Mathf.Min(instance.coinStreak + 1, 8);
        else
            instance.coinStreak = 0;
        instance.lastCoinTime = now;

        instance.sfxSource.pitch = 1f + instance.coinStreak * 0.045f;
        instance.sfxSource.PlayOneShot(instance.coinClip, 0.55f);
        instance.sfxSource.pitch = 1f;
    }

    public static void PlayJump() => PlayOne(instance != null ? instance.jumpClip : null, 0.5f);
    public static void PlayRoll() => PlayOne(instance != null ? instance.rollClip : null, 0.45f);
    public static void PlayDodge() => PlayOne(instance != null ? instance.dodgeClip : null, 0.35f);
    public static void PlayPowerup() => PlayOne(instance != null ? instance.powerupClip : null, 0.72f);
    public static void PlayStumble() => PlayOne(instance != null ? instance.stumbleClip : null, 0.6f);
    public static void PlayCrash() => PlayOne(instance != null ? instance.crashClip : null, 0.8f);

    private static void PlayOne(AudioClip clip, float vol)
    {
        if (instance == null || muted || clip == null) return;
        instance.sfxSource.pitch = 1f;
        instance.sfxSource.PlayOneShot(clip, vol);
    }

    private static AudioClip MakeClip(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateCoinClip()
    {
        int len = (int)(SampleRate * 0.16f);
        float[] d = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)SampleRate;
            float freq = t < 0.065f ? 987.77f : 1318.51f; // B5 -> E6
            float env = Mathf.Exp(-t * 18f);
            d[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.6f;
        }
        return MakeClip("CoinSFX", d);
    }

    private static AudioClip CreateJumpClip()
    {
        int len = (int)(SampleRate * 0.2f);
        float[] d = new float[len];
        float phase = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)len;
            float freq = Mathf.Lerp(260f, 640f, t);
            phase += 2f * Mathf.PI * freq / SampleRate;
            float env = Mathf.Sin(t * Mathf.PI) * 0.5f;
            d[i] = Mathf.Sin(phase) * env;
        }
        return MakeClip("JumpSFX", d);
    }

    private static AudioClip CreateRollClip()
    {
        int len = (int)(SampleRate * 0.22f);
        float[] d = new float[len];
        float phase = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)len;
            float freq = Mathf.Lerp(320f, 110f, t);
            phase += 2f * Mathf.PI * freq / SampleRate;
            float env = (1f - t) * 0.5f;
            float noise = (Random.value * 2f - 1f) * 0.12f;
            d[i] = (Mathf.Sin(phase) * 0.7f + noise) * env;
        }
        return MakeClip("RollSFX", d);
    }

    private static AudioClip CreateDodgeClip()
    {
        int len = (int)(SampleRate * 0.08f);
        float[] d = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)len;
            float env = (1f - t) * 0.35f;
            float noise = (Random.value * 2f - 1f) * 0.35f;
            d[i] = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(480f, 290f, t) * (i / (float)SampleRate)) + noise) * env;
        }
        return MakeClip("DodgeSFX", d);
    }

    private static AudioClip CreatePowerupClip()
    {
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f }; // C5 E5 G5 C6
        int noteLen = (int)(SampleRate * 0.085f);
        float[] d = new float[noteLen * notes.Length];
        for (int n = 0; n < notes.Length; n++)
        {
            for (int i = 0; i < noteLen; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 10f) * 0.55f;
                d[n * noteLen + i] = Mathf.Sin(2f * Mathf.PI * notes[n] * t) * env;
            }
        }
        return MakeClip("PowerupSFX", d);
    }

    private static AudioClip CreateStumbleClip()
    {
        int len = (int)(SampleRate * 0.2f);
        float[] d = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)len;
            float s = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 65f, t) * (i / (float)SampleRate));
            float n = (Random.value * 2f - 1f) * 0.3f;
            d[i] = (s + n) * (1f - t) * 0.65f;
        }
        return MakeClip("StumbleSFX", d);
    }

    private static AudioClip CreateCrashClip()
    {
        int len = (int)(SampleRate * 0.45f);
        float[] d = new float[len];
        float phase = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)len;
            float freq = Mathf.Lerp(180f, 48f, t);
            phase += 2f * Mathf.PI * freq / SampleRate;
            float tone = Mathf.Sign(Mathf.Sin(phase)) * 0.35f; // retro saw/square punch
            float noise = (Random.value * 2f - 1f) * 0.45f * Mathf.Exp(-t * 5f);
            d[i] = (tone + noise) * (1f - t) * 0.6f;
        }
        return MakeClip("CrashSFX", d);
    }

    private static AudioClip CreateMusicLoop()
    {
        // Upbeat 4-bar synth runner groove @ 128 BPM
        float bpm = 128f;
        float beat = 60f / bpm;
        float total = beat * 8f; // 2 bars looped smoothly
        int len = (int)(SampleRate * total);
        float[] d = new float[len];

        float[] bassNotes = { 130.81f, 130.81f, 164.81f, 164.81f, 196.00f, 196.00f, 174.61f, 146.83f };
        float[] arpNotes = { 523.25f, 659.25f, 783.99f, 659.25f, 587.33f, 739.99f, 880.00f, 739.99f };

        for (int i = 0; i < len; i++)
        {
            float time = i / (float)SampleRate;
            int step = Mathf.FloorToInt(time / beat) % bassNotes.Length;
            float localT = time % beat;

            // Warm punchy bass
            float bEnv = Mathf.Exp(-localT * 6f);
            float bass = Mathf.Sin(2f * Mathf.PI * bassNotes[step] * time) * bEnv * 0.35f;

            // Light soft pluck arp on 8th notes
            int sub = Mathf.FloorToInt(time / (beat * 0.5f)) % arpNotes.Length;
            float subT = time % (beat * 0.5f);
            float aEnv = Mathf.Exp(-subT * 10f);
            float arp = Mathf.Sin(2f * Mathf.PI * arpNotes[sub] * time) * aEnv * 0.14f;

            // Soft kick on every beat
            float kEnv = Mathf.Exp(-localT * 28f);
            float kick = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 45f, Mathf.Clamp01(localT * 12f)) * localT) * kEnv * 0.28f;

            d[i] = Mathf.Clamp(bass + arp + kick, -0.9f, 0.9f);
        }
        return MakeClip("RunnerLoopBGM", d);
    }
}
