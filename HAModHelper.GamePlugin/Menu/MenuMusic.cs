using UnityEngine;
using Bundle = UniverseLib.AssetBundle;
using HAModHelper.GamePlugin.Core;

namespace HAModHelper.GamePlugin.Menu.Systems;

internal static class MenuMusic
{
    static Bundle? bundle;
    static AudioSource? intro, loop;
    static float volume;
    static readonly HashSet<AudioSource> muted = new();

    internal static void SilenceGame()
    {
        var audio = AudioControl.Instance;
        if (audio == null) return;
        Mute(audio.source_background_music);
        Mute(audio.source_custom_music);

        static void Mute(AudioSource? source)
        {
            if (source == null || source.mute) return;
            muted.Add(source);
            source.mute = true;
        }
    }

    internal static void RestoreGame()
    {
        foreach (var source in muted)
        {
            if (source == null) continue;
            source.Stop();
            source.mute = false;
        }
        muted.Clear();
        if (AudioControl.Instance != null) AudioControl.Instance.music = "";
    }

    internal static void Apply(GameObject root)
    {
        if (!MenuSettings.Current.Music)
        {
            if (intro != null) intro.Stop();
            if (loop != null) loop.Stop();
            return;
        }
        try
        {
            var path = Path.Combine(BepInEx.Paths.ConfigPath, "hamh.music");
            if (!File.Exists(path)) return;
            if (bundle == null) bundle = Bundle.LoadFromFile(path);
            if (bundle == null) return;
            var lead = bundle.LoadAsset<AudioClip>("assets/intro.wav");
            var body = bundle.LoadAsset<AudioClip>("assets/loop.wav");
            if (lead == null || body == null) return;
            if (intro == null) intro = root.AddComponent<AudioSource>();
            if (loop == null) loop = root.AddComponent<AudioSource>();
            intro.clip = lead;
            loop.clip = body;
            loop.loop = true;
            volume = .65f * PlayerPrefs.GetInt("volume_BGmusic") / 6f;
            Fade(1);
            intro.Play();
            loop.PlayDelayed(lead.length);
            HAMHMod.Logger.LogInfo($"[ModMenu] Playing {lead.length:F3}s intro + {body.length:F3}s loop at {volume:F2}");
        }
        catch (Exception e) { HAMHMod.Logger.LogWarning($"[ModMenu] Music: {e}"); }
    }

    internal static void Fade(float gain)
    {
        if (intro != null) intro.volume = volume * gain;
        if (loop != null) loop.volume = volume * gain;
    }

}
