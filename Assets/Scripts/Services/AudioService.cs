using UnityEngine;

namespace AnimalHomes
{
    /// <summary>Scene object with two AudioSources. Sound and Music are separate toggles.</summary>
    public class AudioService : MonoBehaviour
    {
        public static AudioService I;
        public GameArt art;
        public AudioSource sfx, musicSource;

        void Awake()
        {
            I = this;
            ApplySettings();
        }

        public void ApplySettings()
        {
            var d = SaveService.Data;
            if (musicSource)
            {
                musicSource.mute = !d.music;
                if (d.music && !musicSource.isPlaying && musicSource.clip) musicSource.Play();
            }
            if (sfx) sfx.mute = !d.sound;
        }

        public void Play(AudioClip clip, float pitch = 1f, float volume = 1f)
        {
            if (!clip || !sfx || !SaveService.Data.sound) return;
            sfx.pitch = pitch;
            sfx.PlayOneShot(clip, volume);
        }

        /// <summary>Switches the calm loop to this world's music (one loop per world).</summary>
        public void PlayMusic(AudioClip clip)
        {
            if (!musicSource || !clip || musicSource.clip == clip) return;
            musicSource.clip = clip;
            musicSource.loop = true;
            if (SaveService.Data.music) musicSource.Play();
        }
    }
}
