using UnityEngine;

namespace Cafard
{
    /// <summary>Fond sonore : ambiance de nuit, fondue vers la musique de poursuite quand un humain vous cherche.</summary>
    public class MusicPlayer : MonoBehaviour
    {
        AudioSource _calm, _tense;
        float _tension, _target;

        public static MusicPlayer Create(AudioClip calm, AudioClip tense)
        {
            var player = new GameObject("Musique").AddComponent<MusicPlayer>();
            player._calm = player.Source(calm);
            player._tense = player.Source(tense);
            return player;
        }

        AudioSource Source(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            if (clip != null) source.Play();
            return source;
        }

        /// <param name="tension">0 = calme, 1 = poursuite.</param>
        public void SetTension(float tension) => _target = Mathf.Clamp01(tension);

        void Update()
        {
            float speed = _target > _tension ? 1.2f : 0.35f;
            _tension = Mathf.MoveTowards(_tension, _target, speed * Time.unscaledDeltaTime);
            float volume = GameSettings.Master * GameSettings.Music;
            _calm.volume = volume * 0.7f * (1f - _tension * 0.8f);
            _tense.volume = volume * 0.8f * _tension;
        }
    }
}
